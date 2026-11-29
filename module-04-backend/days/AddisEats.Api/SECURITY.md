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
