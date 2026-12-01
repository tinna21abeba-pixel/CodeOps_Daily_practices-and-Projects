# AddisEats.Api Security Review & Hardening Report

## Six Threat-Model Questions (Audit & Remediation)

### 1. Can an unauthenticated or low-privilege caller assign themselves a privileged role or escalate privileges?
- **Affected endpoints:** `POST /api/v1/auth/register`, `POST /api/v1/menu-items`, `DELETE /api/v1/menu-items/{id}`, `GET /api/v1/orders`, `GET /api/v1/orders/admin`, `GET /api/v1/orders/{id}`, `PATCH /api/v1/orders/{id}/status`, `GET /api/v1/health/error`, `GET /api/v1/health/slow`
- **What we checked & found:**
  - `RegisterRequest` accepts only `Name`, `Email`, and `Password`, and `AuthController.Register` hardcodes `UserRoles.Customer`. Any `"role"`, `"restaurantId"`, or `"isVerifiedRestaurant"` JSON property sent by a caller is ignored by model binding.
  - Global `FallbackPolicy` (`RequireAuthenticatedUser()`), controller-level `[Authorize]` with explicit `[AllowAnonymous]` exceptions, the `"VerifiedRestaurant"` policy (`Role == "Restaurant"` + `restaurant_verified == "true"`), and resource handlers (`OrderOwnerHandler`, `RestaurantOrderHandler`, `CourierOrderHandler`, `AdminOrderHandler`, `MenuOwnerHandler`) enforce role and resource ownership with `Forbid()` (`403`).
- **Status:** Hardened.

### 2. Can a caller overwrite server-owned identity, money, or permission fields through request bodies?
- **Affected endpoints:** `POST /api/v1/orders`, `PATCH /api/v1/orders/{id}/status`, `POST /api/v1/menu-items`, `POST /api/v1/auth/register`
- **What we checked & found:**
  - `CreateOrderRequest` binds no `CustomerId`, `CourierId`, `DeliveryFee`, `TotalAmount`, `TotalEtb`, `UnitPrice`, or `Status`. `OrdersController.Create` sets `CustomerId` solely from the JWT `sub` claim, and `OrderService.Place` computes line-item prices, delivery fee, and `TotalAmount` exclusively on the server.
  - `CreateMenuItemRequest` previously exposed optional `Id`, `RestaurantId`, and `PriceWithVat` properties, which could allow a caller to supply a tampered `PriceWithVat` or target `RestaurantId` in the JSON body.
- **Fix applied:**
  - Removed `Id`, `RestaurantId`, and `PriceWithVat` from `CreateMenuItemRequest` (`DTOs/CreateMenuItemRequest.cs`) so only `Name`, `Category`, and `Price` are accepted.
  - `MenuController.Create` derives `restaurantId` exclusively from the authenticated caller's `restaurant_id` JWT claim, and `MenuService.Add` computes `PriceWithVat = Math.Round(request.Price * 1.15m, 2)` on the server.
- **Status:** Fixed and verified.

### 3. Can an untrusted website make cross-origin requests or exploit missing browser security headers or server fingerprinting?
- **Affected endpoints:** All endpoints (`GET`, `POST`, `PATCH`, `DELETE`, `OPTIONS`)
- **What we checked & found:**
  - `Program.cs` previously hardcoded CORS origins directly in code, did not enable `UseHsts()` outside Development, emitted the `Server: Kestrel` response header, and did not set defensive browser security headers.
- **Fix applied:**
  - Moved allowed origins to `Cors:AllowedOrigins` in `appsettings.json` (`http://localhost:5173`, `https://localhost:5173`, `http://localhost:3000`, `https://localhost:3000`) and loaded them via configuration in `Program.cs`.
  - Enabled `app.UseHsts()` when `!app.Environment.IsDevelopment()`.
  - Disabled Kestrel's `Server` header (`options.AddServerHeader = false`).
  - Added `Middleware/SecurityHeadersMiddleware.cs` (registered first in the pipeline) setting:
    - `X-Content-Type-Options: nosniff`
    - `X-Frame-Options: DENY`
    - `Referrer-Policy: no-referrer`
    - `Content-Security-Policy: default-src 'self'; frame-ancestors 'none'`
- **Status:** Fixed and verified.

### 4. Can a caller send oversized payloads, unbounded collections, or extreme page numbers/sizes to exhaust memory or CPU?
- **Affected endpoints:** `POST /api/v1/orders`, `GET /api/v1/restaurants`, `GET /api/v1/menu-items`, and all JSON body endpoints
- **What we checked & found:**
  - Kestrel's default ~30 MB request body limit was active, `CreateOrderRequest.Items` and `RestaurantQuery.Areas` had no `[MaxLength]` cap, `RestaurantQuery.Page` had no upper bound (`[Range(1, int.MaxValue)]`), and `MenuController.GetAll` had no upper bound on `page`.
- **Fix applied:**
  - Capped Kestrel `MaxRequestBodySize` to `2 * 1024 * 1024` bytes (2 MB) in `Program.cs`, and handled `BadHttpRequestException` (`413`) in `Middleware/ExceptionMiddleware.cs` to return RFC 7807 `ProblemDetails` (`413 Payload Too Large`, `code: "PAYLOAD_TOO_LARGE"`).
  - Added `[MaxLength(50)]` to `CreateOrderRequest.Items` (`Models/Order.cs`) and `[MaxLength(10)]` to `RestaurantQuery.Areas` (`Models/RestaurantQuery.cs`).
  - Clamped `RestaurantQuery.Page` (`1..1000`) and `RestaurantQuery.Limit` (`1..50`), and capped `MenuController.GetAll` `page` (`1..1000`) and `pageSize` (`1..50`).
- **Status:** Fixed and verified.

### 5. Are JWT signing keys or secrets stored in committed configuration files?
- **Affected files & endpoints:** `appsettings.json`, `appsettings.Development.json`, `POST /api/v1/auth/login`, and all JWT-protected endpoints
- **What we checked & found:**
  - Plaintext `Jwt:Key` values were previously committed to git in both `appsettings.json` (`ThisIsMySuperSecretJwtKey...`) and `appsettings.Development.json` (`AddisEats-Development-Only-Signing-Key...`).
- **Fix applied:**
  - Removed `Jwt:Key` from both `appsettings.json` and `appsettings.Development.json`.
  - Initialized `.NET User Secrets` on `ADdisEAts.Api.csproj` (`UserSecretsId: 8928f898-f2b5-4f51-88e2-c2a0d8576137`) and rotated `Jwt:Key` to a newly generated cryptographically random key stored outside the repository. Production deployments supply `Jwt__Key` via environment variables or a secret manager.
- **Status:** Fixed and verified (the old committed keys are no longer accepted).

### 6. Can an attacker brute-force login/registration or flood order endpoints without throttling?
- **Affected endpoints:** `POST /api/v1/auth/login`, `POST /api/v1/auth/register`, `GET/POST/PATCH /api/v1/orders*`
- **What we checked & found:**
  - Rate limiting was disabled (`//app.UseRateLimiter();` was commented out in `Program.cs` with no policies configured).
- **Fix applied:**
  - Configured ASP.NET Core fixed-window rate limiting in `Program.cs` and enabled `app.UseRateLimiter()` after `UseAuthorization()`:
    - `"auth"` policy on `AuthController`: 10 requests/minute per client IP.
    - `"orders"` policy on `OrdersController`: 10 requests/minute per authenticated `sub` claim (falling back to IP).
    - `OnRejected` returns `429 Too Many Requests` (`application/problem+json`), sets the `Retry-After` header, and includes `code: "RATE_LIMIT_EXCEEDED"` and `traceId`.
- **Status:** Fixed and verified.

---

## Security Pass Checklist

- [x] Every line of the six threat-model questions answered and documented in `SECURITY.md`.
- [x] No identity (`Id`, `CustomerId`, `RestaurantId`, `CourierId`, `Role`), money (`PriceWithVat`, `TotalAmount`, `TotalEtb`, `DeliveryFee`, `UnitPrice`), or permission field bound from any request body.
- [x] CORS policy (`"frontend"`) reads allowed origins from `Cors:AllowedOrigins` configuration (`appsettings.json`), with no `AllowAnyOrigin()`.
- [x] HSTS enabled outside Development (`if (!app.Environment.IsDevelopment()) { app.UseHsts(); }`).
- [x] All four security headers set (`X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Content-Security-Policy: default-src 'self'; frame-ancestors 'none'`) and Kestrel `Server` header removed (`AddServerHeader = false`).
- [x] Request body size capped at 2 MB (`413 Payload Too Large` `ProblemDetails`), collection sizes capped (`Items <= 50`, `Areas <= 10`), and page number/size capped (`Page 1..1000`, `Limit`/`PageSize 1..50`).
- [x] Rate limits configured on auth (`"auth"`, 10 req/min/IP) and ordering (`"orders"`, 10 req/min/user) returning `429 Too Many Requests` with `Retry-After`.
- [x] JWT signing key removed from `appsettings.json` and `appsettings.Development.json` and rotated into `.NET User Secrets` outside the repository.
- [x] Hostile test cases added to `AddisEats.Api.http` (and `AddisEAts.Api.http`).
