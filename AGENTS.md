# AGENTS.md — Wexar Multi-Vendor Clothing Platform

## Project Overview
Centralized multi-vendor clothing management platform. ASP.NET Core 8 MVC + EF Core (Code First) + SQL Server + ASP.NET Core Identity (Cookie Auth).

## Build & Run Commands
```bash
# Restore dependencies
dotnet restore

# Build
dotnet build

# Run (Development)
dotnet run

# Run with watch
dotnet watch run

# Apply EF migrations
dotnet ef database update

# Add new migration
dotnet ef migrations add <MigrationName>

# Drop database (for fresh start)
dotnet ef database drop
```

## Project Structure
```
├── Areas/
│   ├── Admin/
│   │   ├── Controllers/     # Admin dashboard controllers (9 controllers)
│   │   └── Views/           # Admin views with sidebar layout
│   └── StoreManager/
│       ├── Controllers/     # Store manager controllers (7 controllers)
│       └── Views/           # Store manager views with sidebar layout
├── Authorization/           # Permission-based auth (claims factory, handlers)
├── Controllers/             # Public controllers (Home, Account, Shop, Cart, Checkout)
├── Data/                    # ApplicationDbContext + SeedData
├── Learn_from_me/           # Reference API project (excluded from build)
├── Migrations/              # EF Core migrations
├── Models/                  # Domain entities
├── Services/                # Business services (interfaces + implementations)
├── ViewComponents/          # Reusable view components
├── ViewModels/              # Input/Output models for views
│   ├── Account/             # Login, Register
│   ├── Admin/               # All admin view models
│   ├── Public/              # Storefront view models
│   ├── Shared/              # Paged results, shared types
│   └── StoreManager/        # Store manager view models
├── Views/                   # Public Razor views
└── wwwroot/                 # Static files (CSS, JS, images)
```

## Authentication & Authorization

### Cookie-Based Auth (NOT JWT)
- Uses ASP.NET Core Identity with `SignInManager`
- Cookie configured in Program.cs with sliding expiration
- Login path: `/Account/Login`
- Access denied path: `/Account/AccessDenied`

### Policy-Based Authorization (CRITICAL)
```csharp
// ❌ WRONG - Never use role checks in controllers
if (User.IsInRole("Admin")) { ... }

// ✅ CORRECT - Use policy-based authorization
[Authorize(Policy = Policies.ManageAll)]
public async Task<IActionResult> Index() { ... }
```

### Permission Claims Flow
1. User logs in via Identity `SignInManager`
2. `AppClaimsPrincipalFactory` reads `RolePermissions` from DB
3. Permission claims added to cookie identity
4. `[Authorize(Policy = "...")]` checks claims via `PermissionHandler`

### Available Policies
| Policy | Permission | Used By |
|--------|------------|---------|
| `CanManageAll` | Full system access | Admin |
| `CanManageStores` | Manage all stores | Admin |
| `CanManageProducts` | Product CRUD | Admin, StoreManager |
| `CanManageInventory` | Inventory management | Admin, StoreManager, Employee |
| `CanManageOrders` | Order lifecycle | Admin, StoreManager, Employee |
| `CanManageUsers` | User management | Admin |
| `CanViewReports` | Analytics | Admin, StoreManager |
| `CanManageCategories` | Category CRUD | Admin |
| `CanManageDelivery` | Delivery methods | Admin |
| `CanManageRoles` | Role/permission editing | Admin |
| `CanViewHealth` | System health | Admin |

### Seeded Users
| Email | Password | Role |
|-------|----------|------|
| admin@wexar.com | Admin@123 | Admin |
| manager@wexar.com | Manager@123 | StoreManager |
| customer@wexar.com | Customer@123 | Customer |

## Architecture Rules

### 1. ViewModels (NOT DTOs)
- All view input/output uses ViewModels from `Wexar.ViewModels.*`
- DTOs are NOT used - they were removed
- Services return entities; controllers map to ViewModels

### 2. Area-Based Routing
- `/Admin/*` → Admin area (requires CanManageAll policy)
- `/StoreManager/*` → Store manager area (requires StoreManager/Admin role)
- `/` → Public area (no auth required for browsing)

### 3. Multi-Vendor Store Isolation
- `StoreUser` table links users to stores with `StoreRole` (Owner/Manager/Employee)
- StoreManager controllers scope all queries to the user's store
- Stores require admin approval (`IsApproved` flag)

### 4. Session-Based Cart
- Cart stored in session as JSON
- `ICartService` manages cart operations
- No persistent cart entities

### 5. Pricing
- Product has direct `Price` property (decimal 18,2)
- Backend computes order totals (subtotal, tax 5%, shipping fee from DeliveryMethod)

## Models
- `ApplicationUser` (Identity user with FirstName, LastName, StoreUsers)
- `ApplicationRole` (Identity role with IsSystem, Description)
- `Store` (multi-vendor with IsApproved, StoreUsers, ManagerUserId)
- `StoreUser` (links User to Store with StoreRole enum)
- `Product` (belongs to Store and Category, has Price)
- `Category` (hierarchical with ParentCategory)
- `StoreInventory` (quantity tracking per store-product)
- `Order` + `OrderItem` (with DeliveryMethod)
- `Customer` (linked to ApplicationUser)
- `Permission` + `RolePermission` (policy-based auth)
- `DeliveryMethod` (shipping options with fees)

## Order Status Lifecycle
```
Pending → Confirmed → Processing → Shipped → Delivered
    ↓         ↓           ↓           ↓
 Cancelled Cancelled   Cancelled   Cancelled
```

## Configuration (appsettings.json)
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=WexarDb;..."
  }
}
```
No JWT, no CORS, no Swagger configuration needed.

## Learn_from_me Folder
Reference-only production API project (OvensHug). Excluded from build via `.csproj`. Do NOT modify or compile files in this folder.

## Troubleshooting

### Permission changes not reflected
Users must re-login after role/permission changes (claims are baked into the auth cookie).

### Build errors from Learn_from_me
The folder is excluded via `<Compile Remove="Learn_from_me\**" />` in Wexar.csproj. If errors appear, verify the exclusion is present.
