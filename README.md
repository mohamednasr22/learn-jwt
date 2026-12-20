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

## Multi-tenancy by claim

One database shared by all tenants (companies); every tenant-owned row has a `TenantId` column.
The tenant of a request comes **only** from the signed `tenant_id` claim in the access token, never
from the URL, a header or the request body, so a client cannot switch tenants.

```
login ──► token { sub, role, tenant_id: <user.TenantId> }
request ──► ClaimsTenantContext reads tenant_id
         ──► AppDbContext query filter:  WHERE TenantId = @tenant   (reads)
         ──► AppDbContext.SaveChanges:   stamps TenantId on insert, blocks cross-tenant writes
```

| Piece | File |
|---|---|
| `ITenantEntity`, `ITenantContext`, `ClaimsTenantContext` | `MultiTenancy/TenantContext.cs` |
| Global query filter + SaveChanges rules | `Data/AppDbContext.cs` |
| `tenant_id` claim; fallback policy requires it | `Auth/JwtTokenGenerator.cs`, `Extensions/JwtAuthenticationExtensions.cs` |
| Tenant must be active on login / refresh; sign-up creates a tenant | `Auth/AuthService.cs` |
| Template tenant-owned resource (no tenant code inside) | `Entities/Note.cs`, `Controllers/NotesController.cs` |
| Tenant info, members, Admin adds members | `Controllers/TenantController.cs` |

**To make a new entity tenant-owned:** implement `ITenantEntity`, add a `DbSet`, add a migration.
Nothing else: the filter and the stamping apply automatically.

Demo tenants (Development): **Acme Corp** (`admin@learnjwt.local`, `user@learnjwt.local`) and
**Globex Inc** (`admin@globex.local` / `Admin@12345`). Each sees only its own notes and members;
another tenant's note id returns 404.

Notes:
- `User` is not an `ITenantEntity` (login has to find the user before a tenant is known), so user
  queries filter by `TenantId` explicitly. Emails are unique across all tenants.
- Background jobs / seeding have no token: set `TenantId` yourself and use `IgnoreQueryFilters()`
  where you really need to cross tenants.
- Deactivating a tenant (`tenants.IsActive = 0`) stops login and refresh; open sessions end when
  their access token expires.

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
