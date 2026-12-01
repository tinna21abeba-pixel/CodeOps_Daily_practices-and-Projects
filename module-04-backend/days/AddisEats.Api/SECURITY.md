# AddisEats API Security Review

## Exercise 1: Six Threat-Model Questions (Baseline Assessment)

### 1. Can an unauthenticated caller assign themselves a privileged role or escalate privileges?
- **Affected endpoints:** `POST /api/v1/auth/register`, `POST /api/v1/restaurants/{id}/menu`, `GET /api/v1/restaurants/dashboard`, `GET /api/v1/orders`, `GET /api/v1/orders/{id}`, `PATCH /api/v1/orders/{id}/status`, `GET /api/v1/orders/admin`
- **Status before changes:** Vulnerable on `POST /api/v1/auth/register`; already fine on the protected endpoints.
- **Finding:** `RegisterRequest` accepts an optional `role` field (`Customer`, `Restaurant`, or `Courier`). Any anonymous caller can register with `"role": "Restaurant"` and gain access to `POST /api/v1/restaurants/{id}/menu`, or register as `"Courier"` and call `PATCH /api/v1/orders/{id}/status`. `Admin` is blocked by `UserRoles.SelfRegistrable`, and all protected endpoints check JWT roles or policies (`OrderRead`, `VerifiedRestaurant`).
- **Planned fix:** Remove `Role` from `RegisterRequest` and hardcode `UserRoles.Customer` for public registration.

### 2. Can a caller overwrite server-owned fields (price, ownership, or status) through request bodies?
- **Affected endpoints:** `POST /api/v1/orders`, `PATCH /api/v1/orders/{id}/status`, `POST /api/v1/restaurants/{id}/menu`, `POST /api/v1/auth/login`, `POST /api/v1/auth/refresh`, `POST /api/v1/auth/logout`
- **Status before changes:** Already fine.
- **Finding:** `CreateOrderRequest` does not define `totalEtb`, `totalAmount`, `customerId`, or `status`. `OrderService.Place` computes `TotalAmount` on the server from menu item prices, restaurant delivery fee, and optional tip, while `OrdersController.Create` sets `CustomerId` from the JWT `sub` claim. Sending `"totalEtb": 1` or `"customerId": 999` in the body has no effect. `UpdateOrderStatusRequest` only accepts `Status`, and `CreateMenuItemRequest` only accepts `Name`, `Category`, and `Price`.

### 3. Can an untrusted website make cross-origin requests or exploit missing browser security headers?
- **Affected endpoints:** All endpoints (`GET`, `POST`, `PATCH`)
- **Status before changes:** Vulnerable.
- **Finding:** `Program.cs` configures CORS with `AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()`, allowing any website to issue cross-origin browser requests. Responses also omit `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, and `Content-Security-Policy`, and Kestrel emits the `Server: Kestrel` header.
- **Planned fix:** Replace `AllowAnyOrigin()` with a configured list of allowed origins (`Cors:AllowedOrigins`), add security-headers middleware, and disable Kestrel's `AddServerHeader` option.

### 4. Can a caller send oversized payloads, unbounded arrays, or huge page sizes to exhaust memory or CPU?
- **Affected endpoints:** `POST /api/v1/orders`, `GET /api/v1/restaurants`, `POST /api/v1/restaurants/{id}/menu`, `POST /api/v1/auth/*`
- **Status before changes:** Partially fine, partially vulnerable.
- **Finding:** `RestaurantQuery.Limit` is already clamped between `1` and `50`, and `RestaurantService.Search` enforces `page < 1 ? 1 : page`. However, there is no global request body size cap (Kestrel defaults to ~30 MB), and collection properties (`CreateOrderRequest.Items` and `RestaurantQuery.Areas`) have no `[MaxLength]` limit.
- **Planned fix:** Cap Kestrel `MaxRequestBodySize` at 2 MB (`2 * 1024 * 1024` bytes), add `[MaxLength]` to every collection in every DTO, and clamp `RestaurantQuery.Page` in its setter as well as `Limit`.

### 5. Are secrets or signing keys stored in committed configuration files?
- **Affected endpoints:** `POST /api/v1/auth/login`, `POST /api/v1/auth/refresh`, and all JWT-authenticated endpoints
- **Status before changes:** Vulnerable.
- **Finding:** The symmetric signing key `Jwt:Key` is hardcoded in plain text inside `appsettings.json`, which is tracked by git. Anyone with repository read access can forge valid JWTs for any role or user ID.
- **Planned fix:** Remove `Jwt:Key` from `appsettings.json` and store it in .NET User Secrets (`dotnet user-secrets`).

### 6. Can an attacker brute-force authentication or flood order creation without throttling?
- **Affected endpoints:** `POST /api/v1/auth/login`, `POST /api/v1/auth/register`, `POST /api/v1/auth/refresh`, `POST /api/v1/orders`, `PATCH /api/v1/orders/{id}/status`
- **Status before changes:** Vulnerable.
- **Finding:** None of the endpoints have rate limiting. An attacker can run unlimited password-guessing attempts against `/api/v1/auth/login`, spam registrations on `/api/v1/auth/register`, or flood order creation on `/api/v1/orders`.
- **Planned fix:** Add ASP.NET Core rate limiting middleware with strict fixed-window limits on auth and order endpoints, returning `429 Too Many Requests` with a `Retry-After` header.

---

## Exercise 2: Registration Role Escalation Test and Fix

### Before Fix
Request:
```http
POST /api/v1/auth/register
Content-Type: application/json

{
  "name": "Fake Restaurant",
  "mobileNumber": "+251977777777",
  "password": "Password123!",
  "role": "Restaurant"
}
```
Response:
```http
HTTP/1.1 201 Created
```
```json
{"id":6,"name":"Fake Restaurant","mobileNumber":"+251977777777","role":"Restaurant","createdAtUtc":"2026-11-29T01:15:42.7625958Z"}
```

### Fix
- Removed `Role` from `RegisterRequest` in `Models/AuthDtos.cs`.
- Hardcoded `UserRoles.Customer` inside `AuthService.Register` in `Services/AuthService.cs`.

### After Fix
Sending the same payload with `"role": "Restaurant"` returns:
```http
HTTP/1.1 201 Created
```
```json
{"id":6,"name":"Fake Restaurant","mobileNumber":"+251977777777","role":"Customer","createdAtUtc":"2026-11-29T01:30:53.8948094Z"}
```
The unknown `"role"` field is ignored and the created account receives the `Customer` role.

---

## Exercise 3: Order Creation with `totalEtb` and `customerId` in Body

Request (logged in as Customer 1, `sub = 1`):
```http
POST /api/v1/orders
Authorization: Bearer <Customer1-JWT>
Content-Type: application/json

{
  "restaurantId": 1,
  "customerId": 999,
  "customerName": "Abebe Kebede",
  "customerPhone": "+251911111111",
  "deliveryAddress": "Cameroon St, Bole",
  "isDelivery": true,
  "totalEtb": 1,
  "items": [{"menuItemId": 101, "quantity": 1}]
}
```
Response:
```http
HTTP/1.1 201 Created
```
```json
{"id":3,"restaurantId":1,"customerId":1,"customerName":"Abebe Kebede","customerPhone":"+251911111111","deliveryAddress":"Cameroon St, Bole","isDelivery":true,"items":[{"menuItemId":101,"menuItemName":"Doro Wat","unitPrice":450.0,"quantity":1}],"deliveryFee":80.0,"totalAmount":530.0,"status":"Pending","createdAt":"2026-11-29T01:15:43.2463781Z"}
```
- **`totalEtb` (`1`)**: Ignored because `CreateOrderRequest` has no `totalEtb` property; `OrderService.Place` sets `totalAmount` to `530.0` (`450.0` menu price + `80.0` delivery fee).
- **`customerId` (`999`)**: Ignored because `CreateOrderRequest` has no `customerId` property; `OrdersController.Create` sets `customerId` to `1` from the authenticated JWT `sub` claim.

---

## Exercise 4: Named CORS Origins from Configuration

- Added `Cors:AllowedOrigins` (`["http://localhost:3000", "http://localhost:5173"]`) in `appsettings.json`.
- Replaced `AllowAnyOrigin()` in `Program.cs` with `policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()`.
- Verified CORS preflight (`OPTIONS /api/v1/restaurants`):
  - `Origin: http://localhost:3000` -> `204 No Content`, `Access-Control-Allow-Origin: http://localhost:3000`
  - `Origin: http://localhost:5173` -> `204 No Content`, `Access-Control-Allow-Origin: http://localhost:5173`
  - `Origin: https://evil.example` -> `204 No Content`, `Access-Control-Allow-Origin` omitted

---

## Exercise 5: Security Headers & Removal of `Server` Header

- Added `Middleware/SecurityHeadersMiddleware.cs` registered first in `Program.cs`.
- Disabled the Kestrel `Server` header with `options.AddServerHeader = false`.
- Verified response headers on `GET /api/v1/restaurants`:
  - `X-Content-Type-Options: nosniff`
  - `X-Frame-Options: DENY`
  - `Referrer-Policy: no-referrer`
  - `Content-Security-Policy: default-src 'self'; frame-ancestors 'none'`
  - `Server` header absent.

---

## Exercise 6: Request Body Cap, DTO `MaxLength`, and Page Clamping

- Capped Kestrel `MaxRequestBodySize` to `2 * 1024 * 1024` bytes (2 MB) in `Program.cs` and handled `BadHttpRequestException` in `Middleware/ExceptionMiddleware.cs` so oversized requests return `413 Payload Too Large` instead of `500`.
- Added `[MaxLength(50)]` to `CreateOrderRequest.Items` in `Models/Order.cs` and `[MaxLength(10)]` to `RestaurantQuery.Areas` in `Models/RestaurantQuery.cs`.
- Clamped `RestaurantQuery.Page` (`1..1000`) and `RestaurantQuery.Limit` (`1..50`).

### 10 MB Body Response
```http
HTTP/1.1 413 Payload Too Large
Connection: close
Content-Type: application/problem+json
X-Content-Type-Options: nosniff
X-Frame-Options: DENY
Referrer-Policy: no-referrer
Content-Security-Policy: default-src 'self'; frame-ancestors 'none'
X-Correlation-Id: ec807848e4c64019a9199d7e2c8f6287

{"type":"https://addiseats.et/errors/payload-too-large","title":"PAYLOAD_TOO_LARGE","status":413,"detail":"Request body too large. The max request body size is 2097152 bytes.","instance":"/api/v1/orders"}
```

### Collection & Pagination Validation
- `POST /api/v1/orders` with 51 items -> `400 Bad Request` (`"Order cannot contain more than 50 items."`).
- `GET /api/v1/restaurants?areas=Area0...Area11` (12 areas) -> `400 Bad Request` (`"At most 10 areas can be specified."`).
- `GET /api/v1/restaurants?page=-5&limit=500` -> `200 OK` (clamped to page 1, limit 50).

---

## Exercise 7: JWT Signing Key in User Secrets

- Removed `Jwt:Key` from `appsettings.json`.
- Initialized user secrets on `AddisEats.Api.csproj` (`UserSecretsId: 7c2c313c-1f43-4380-9da4-cc38917711a9`) and stored `Jwt:Key` via `dotnet user-secrets set`.
- Confirmed the API starts and signs/validates JWT tokens with no key in `appsettings.json`.

---

## Exercise 8: Rate Limiting on Auth and Order Endpoints

- Configured ASP.NET Core fixed-window rate limiters in `Program.cs`:
  - `"auth"` (`AuthController`, 5 requests/minute per IP)
  - `"orders"` (`OrdersController`, 10 requests/minute per authenticated user `sub` or IP)
  - `OnRejected` sets `429 Too Many Requests`, `Retry-After` header, and a `ProblemDetails` JSON body.

### Exceeding `"auth"` Limit (6th call within 1 minute)
```http
HTTP/1.1 429 Too Many Requests
Retry-After: 60
Content-Type: application/problem+json

{"type":"https://addiseats.et/errors/rate-limit-exceeded","title":"RATE_LIMIT_EXCEEDED","status":429,"detail":"Too many requests. Please retry after 60 seconds."}
```

### Exceeding `"orders"` Limit (11th call within 1 minute)
```http
HTTP/1.1 429 Too Many Requests
Retry-After: 60
Content-Type: application/problem+json

{"type":"https://addiseats.et/errors/rate-limit-exceeded","title":"RATE_LIMIT_EXCEEDED","status":429,"detail":"Too many requests. Please retry after 60 seconds."}
```
