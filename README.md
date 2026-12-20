# Learn JWT — .NET 8 API + Angular 17

JWT authentication with **access token + rotating refresh token**, built the same way as
`CRM.Medical` (API: `JwtAuthenticationExtensions`, `JwtTokenGenerator`, `RefreshTokenService`;
Angular: `AuthService`, `authInterceptor`, guards), cut down to a single API project and a small UI.

```
backend/
  LearnJwt.Api/
    Auth/            JwtSettings, JwtTokenGenerator, RefreshTokenService, AuthService (login/register/refresh/logout)
    Extensions/      JwtAuthenticationExtensions  (JwtBearer validation + deny-by-default fallback policy)
    Controllers/     AuthController, UsersController (/me), DemoController (public / protected / admin)
    Entities/ Data/  User (Identity), RefreshToken, AppDbContext (SQLite), migrations, seeder
    LearnJwt.Api.http   step-by-step requests for the whole flow
frontend/
  learn-jwt-ui/src/app/
    auth/            auth.service.ts, auth.interceptor.ts, guards.ts, session.storage.ts, auth.models.ts
    pages/           login, register, home (token inspector), admin, forbidden
```

## Run

```powershell
# 1. API  -> http://localhost:5080  (Swagger at /swagger)
cd backend/LearnJwt.Api
dotnet run

# 2. UI   -> http://localhost:4200
cd frontend/learn-jwt-ui
npm install   # first time only
npm start
```

The database (`learnjwt.db`, SQLite) is created and migrated on startup. In Development two accounts are seeded:

| Email | Password | Role |
|---|---|---|
| `admin@learnjwt.local` | `Admin@12345` | Admin |
| `user@learnjwt.local`  | `User@12345`  | User  |

In Development the access token lives **1 minute** (`appsettings.Development.json`), so you can watch
it expire on the home page and see the interceptor refresh it on the next call.

## The flow

```
login / register ──► { accessToken (JWT, short), refreshToken (opaque, 7 days), expiresAt, user }
                      stored in localStorage by AuthService

every API call   ──► authInterceptor adds  Authorization: Bearer <accessToken>

401 (expired)    ──► authInterceptor ─► POST /api/auth/refresh-token { token }
                                         API revokes that refresh token, returns a NEW pair (rotation)
                     ─► retries the original request with the new access token
                     (parallel 401s share one refresh request: shareReplay in AuthService.refresh)

refresh fails    ──► logout

logout           ──► POST /api/auth/logout { token }  revokes the refresh token server-side
```

| Endpoint | Access |
|---|---|
| `POST /api/auth/login`, `register`, `refresh-token`, `logout` | anonymous (rate-limited: login/register 10/min per IP) |
| `GET /api/demo/public` | anonymous |
| `GET /api/demo/protected`, `GET /api/users/me` | any signed-in user (fallback policy, no attribute needed) |
| `GET /api/demo/admin` | `[Authorize(Roles = "Admin")]` |

## Differences from CRM.Medical

- One project and an `AuthService` instead of Clean Architecture + MediatR handlers (same logic).
- Refresh tokens are stored as a **SHA-256 hash**, not the raw value.
- `MapInboundClaims = false`: claims keep their JWT names (`sub`, `email`, `name`, `role`).
- Logout also revokes the refresh token on the server (CRM.Medical only clears the browser).
- Wrong-password lockout (5 tries / 5 min) via `SignInManager.CheckPasswordSignInAsync`.

## Before production

- Put `Jwt:SecretKey` in user-secrets / environment variables / a vault (the Development key is for local use only), at least 32 bytes.
- Set `AccessTokenExpirationMinutes` to something like 15.
- Serve over HTTPS and set `Cors:AllowedOrigins` to the real UI origin.
