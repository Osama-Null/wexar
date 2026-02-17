# Errors Log — Wexar MVP

## Resolved Issues

### 1. Learn_from_me folder causing build errors
**Error:** Learn_from_me reference project files (JWT, Swagger, xUnit, etc.) being compiled with the main Wexar project.
**Fix:** Added `<Compile Remove="Learn_from_me\**" />` and related exclusions to `Wexar.csproj`.

### 2. DTOs referenced in services after migration to ViewModels
**Error:** `CS0246: The type or namespace name 'DTOs' could not be found`
**Fix:** Deleted entire `DTOs/` folder. Rewrote all services to return entities. Controllers map entities to ViewModels.

### 3. JWT authentication removed
**Error:** `Jwt:Key is not configured` on startup.
**Fix:** Replaced JWT authentication with ASP.NET Core Identity cookie-based auth. Removed `Microsoft.AspNetCore.Authentication.JwtBearer` package. Removed JWT config from `appsettings.json`.

### 4. Duplicate assembly attributes from obj folders
**Error:** `CS0579: Duplicate assembly attributes` from stale obj files.
**Fix:** Cleaned `obj/` folder and rebuilt.

## Known Limitations (MVP)
- Permission changes require user re-login (claims in cookie)
- No file upload for store logos (URL input only)
- Cart is session-based (lost on session expiry)
- No email notifications
- No payment gateway integration (COD + placeholder CreditCard)
