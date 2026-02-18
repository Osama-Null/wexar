using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Wexar.Models;

namespace Wexar.Data
{
    public static class SeedData
    {
        public static async Task InitializeAsync(IServiceProvider services)
        {
            var roleManager = services.GetRequiredService<RoleManager<ApplicationRole>>();
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var context = services.GetRequiredService<ApplicationDbContext>();

            await context.Database.MigrateAsync();

            await SeedRolesAsync(roleManager);
            await SeedPermissionsAsync(context);
            await SeedRolePermissionsAsync(context, roleManager);
            await SeedUsersAsync(userManager, context);
        }

        private static async Task SeedRolesAsync(RoleManager<ApplicationRole> roleManager)
        {
            var roles = new[]
            {
                new { Name = "Admin", Description = "Full system administrator" },
                new { Name = "StoreManager", Description = "Store owner/manager" },
                new { Name = "Employee", Description = "Store employee" },
                new { Name = "Customer", Description = "Regular customer" }
            };

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role.Name))
                {
                    await roleManager.CreateAsync(new ApplicationRole(role.Name)
                    {
                        Description = role.Description
                    });
                }
            }
        }

        private static async Task SeedPermissionsAsync(ApplicationDbContext context)
        {
            if (await context.Permissions.AnyAsync()) return;

            var permissions = new[]
            {
                new Permission { Name = "CanManageAll", Description = "Full system access" },
                new Permission { Name = "CanManageStores", Description = "Manage all stores" },
                new Permission { Name = "CanManageProducts", Description = "Manage products" },
                new Permission { Name = "CanManageInventory", Description = "Manage inventory" },
                new Permission { Name = "CanManageOrders", Description = "Manage orders" },
                new Permission { Name = "CanManageUsers", Description = "Manage users" },
                new Permission { Name = "CanViewReports", Description = "View reports and analytics" },
                new Permission { Name = "CanManageCategories", Description = "Manage categories" },
                new Permission { Name = "CanManageDelivery", Description = "Manage delivery methods" },
                new Permission { Name = "CanManageRoles", Description = "Manage roles and permissions" },
                new Permission { Name = "CanViewHealth", Description = "View system health" }
            };

            context.Permissions.AddRange(permissions);
            await context.SaveChangesAsync();
        }

        private static async Task SeedRolePermissionsAsync(ApplicationDbContext context, RoleManager<ApplicationRole> roleManager)
        {
            var allPermissions = await context.Permissions.ToListAsync();

            var rolePermissionMap = new Dictionary<string, string[]>
            {
                ["Admin"] = allPermissions.Select(p => p.Name).ToArray(),
                ["StoreManager"] = new[] { "CanManageProducts", "CanManageInventory", "CanManageOrders", "CanViewReports" },
                ["Employee"] = new[] { "CanManageInventory", "CanManageOrders" }
            };

            foreach (var (roleName, permNames) in rolePermissionMap)
            {
                var role = await roleManager.FindByNameAsync(roleName);
                if (role == null) continue;

                foreach (var permName in permNames)
                {
                    var permission = allPermissions.FirstOrDefault(p => p.Name == permName);
                    if (permission == null) continue;

                    var exists = await context.RolePermissions
                        .AnyAsync(rp => rp.RoleId == role.Id && rp.PermissionId == permission.Id);

                    if (!exists)
                    {
                        context.RolePermissions.Add(new RolePermission
                        {
                            RoleId = role.Id,
                            PermissionId = permission.Id
                        });
                    }
                }
            }

            await context.SaveChangesAsync();
        }

        private static async Task SeedUsersAsync(UserManager<ApplicationUser> userManager, ApplicationDbContext context)
        {
            // Admin user
            if (await userManager.FindByEmailAsync("admin@wexar.com") == null)
            {
                var admin = new ApplicationUser
                {
                    UserName = "admin@wexar.com",
                    Email = "admin@wexar.com",
                    FirstName = "System",
                    LastName = "Administrator",
                    EmailConfirmed = true
                };

                var result = await userManager.CreateAsync(admin, "Admin@123");
                if (result.Succeeded)
                    await userManager.AddToRoleAsync(admin, "Admin");
            }

            // Store Manager user
            if (await userManager.FindByEmailAsync("manager@wexar.com") == null)
            {
                var manager = new ApplicationUser
                {
                    UserName = "manager@wexar.com",
                    Email = "manager@wexar.com",
                    FirstName = "Store",
                    LastName = "Manager",
                    EmailConfirmed = true
                };

                var result = await userManager.CreateAsync(manager, "Manager@123");
                if (result.Succeeded)
                    await userManager.AddToRoleAsync(manager, "StoreManager");
            }

            // Customer user
            if (await userManager.FindByEmailAsync("customer@wexar.com") == null)
            {
                var customer = new ApplicationUser
                {
                    UserName = "customer@wexar.com",
                    Email = "customer@wexar.com",
                    FirstName = "John",
                    LastName = "Doe",
                    EmailConfirmed = true
                };

                var result = await userManager.CreateAsync(customer, "Customer@123");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(customer, "Customer");

                    context.Customers.Add(new Customer
                    {
                        ApplicationUserId = customer.Id,
                        Name = "John Doe",
                        Email = customer.Email!,
                        PhoneNumber = "+1234567890"
                    });
                    await context.SaveChangesAsync();
                }
            }
        }
    }
}
