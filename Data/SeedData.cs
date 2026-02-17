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
            await SeedCategoriesAsync(context);
            await SeedDeliveryMethodsAsync(context);
            await SeedSampleStoresAndProductsAsync(context, userManager);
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

        private static async Task SeedCategoriesAsync(ApplicationDbContext context)
        {
            if (await context.Categories.AnyAsync()) return;

            var categories = new[]
            {
                new Category { Name = "Men's Clothing", Description = "Clothing for men" },
                new Category { Name = "Women's Clothing", Description = "Clothing for women" },
                new Category { Name = "Kids' Clothing", Description = "Clothing for children" },
                new Category { Name = "Accessories", Description = "Fashion accessories" },
                new Category { Name = "Footwear", Description = "Shoes and footwear" },
                new Category { Name = "Sportswear", Description = "Athletic and sportswear" }
            };

            context.Categories.AddRange(categories);
            await context.SaveChangesAsync();
        }

        private static async Task SeedDeliveryMethodsAsync(ApplicationDbContext context)
        {
            if (await context.DeliveryMethods.AnyAsync()) return;

            var methods = new[]
            {
                new DeliveryMethod { Name = "Standard Shipping", Description = "5-7 business days", Fee = 5.00m, IsActive = true },
                new DeliveryMethod { Name = "Express Shipping", Description = "2-3 business days", Fee = 12.00m, IsActive = true },
                new DeliveryMethod { Name = "Same Day Delivery", Description = "Delivered today", Fee = 25.00m, IsActive = true },
                new DeliveryMethod { Name = "Store Pickup", Description = "Pick up at store", Fee = 0.00m, IsActive = true }
            };

            context.DeliveryMethods.AddRange(methods);
            await context.SaveChangesAsync();
        }

        private static async Task SeedSampleStoresAndProductsAsync(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            if (await context.Stores.AnyAsync()) return;

            var manager = await userManager.FindByEmailAsync("manager@wexar.com");
            if (manager == null) return;

            var categories = await context.Categories.ToListAsync();
            var mensCat = categories.First(c => c.Name == "Men's Clothing");
            var womensCat = categories.First(c => c.Name == "Women's Clothing");
            var accessoriesCat = categories.First(c => c.Name == "Accessories");
            var footwearCat = categories.First(c => c.Name == "Footwear");

            // Store 1
            var store1 = new Store
            {
                Name = "Urban Style Co.",
                Description = "Modern urban clothing for the fashion-forward individual.",
                LogoUrl = "/images/stores/urban-style.png",
                WebsiteUrl = "https://urbanstyle.example.com",
                IsActive = true,
                IsApproved = true,
                ManagerUserId = manager.Id
            };
            context.Stores.Add(store1);
            await context.SaveChangesAsync();

            context.StoreUsers.Add(new StoreUser
            {
                StoreId = store1.Id,
                UserId = manager.Id,
                StoreRole = StoreRole.Owner,
                IsActive = true
            });

            // Store 1 Products
            var products1 = new[]
            {
                new Product { Name = "Classic Fit Polo", Description = "Premium cotton polo shirt with a classic fit.", StoreId = store1.Id, CategoryId = mensCat.Id, Price = 45.99m, Brand = "Urban Style", Size = "M", Color = "Navy", Gender = "Male", Material = "Cotton", IsAvailable = true },
                new Product { Name = "Slim Denim Jeans", Description = "Modern slim fit denim jeans.", StoreId = store1.Id, CategoryId = mensCat.Id, Price = 69.99m, Brand = "Urban Style", Size = "32", Color = "Dark Blue", Gender = "Male", Material = "Denim", IsAvailable = true },
                new Product { Name = "Floral Maxi Dress", Description = "Elegant floral print maxi dress.", StoreId = store1.Id, CategoryId = womensCat.Id, Price = 89.99m, Brand = "Urban Style", Size = "S", Color = "Floral", Gender = "Female", Material = "Polyester", IsAvailable = true },
                new Product { Name = "Leather Crossbody Bag", Description = "Compact leather crossbody bag.", StoreId = store1.Id, CategoryId = accessoriesCat.Id, Price = 55.00m, Brand = "Urban Style", Color = "Brown", Gender = "Unisex", Material = "Leather", IsAvailable = true },
            };
            context.Products.AddRange(products1);
            await context.SaveChangesAsync();

            foreach (var p in products1)
            {
                context.StoreInventories.Add(new StoreInventory
                {
                    StoreId = store1.Id,
                    ProductId = p.Id,
                    QuantityInStock = Random.Shared.Next(5, 50),
                    ReorderLevel = 10,
                    IsAvailable = true
                });
            }

            // Store 2 (no manager linked, for admin to see)
            var store2 = new Store
            {
                Name = "Classic Threads",
                Description = "Timeless fashion pieces that never go out of style.",
                LogoUrl = "/images/stores/classic-threads.png",
                IsActive = true,
                IsApproved = true
            };
            context.Stores.Add(store2);
            await context.SaveChangesAsync();

            var products2 = new[]
            {
                new Product { Name = "Oxford Button-Down Shirt", Description = "Classic oxford shirt in crisp white.", StoreId = store2.Id, CategoryId = mensCat.Id, Price = 59.99m, Brand = "Classic Threads", Size = "L", Color = "White", Gender = "Male", Material = "Cotton", IsAvailable = true },
                new Product { Name = "Cashmere Sweater", Description = "Luxurious cashmere pullover sweater.", StoreId = store2.Id, CategoryId = womensCat.Id, Price = 129.99m, Brand = "Classic Threads", Size = "M", Color = "Cream", Gender = "Female", Material = "Cashmere", IsAvailable = true },
                new Product { Name = "Leather Chelsea Boots", Description = "Hand-crafted leather chelsea boots.", StoreId = store2.Id, CategoryId = footwearCat.Id, Price = 159.99m, Brand = "Classic Threads", Size = "10", Color = "Black", Gender = "Unisex", Material = "Leather", IsAvailable = true },
            };
            context.Products.AddRange(products2);
            await context.SaveChangesAsync();

            foreach (var p in products2)
            {
                context.StoreInventories.Add(new StoreInventory
                {
                    StoreId = store2.Id,
                    ProductId = p.Id,
                    QuantityInStock = Random.Shared.Next(5, 50),
                    ReorderLevel = 10,
                    IsAvailable = true
                });
            }

            await context.SaveChangesAsync();
        }
    }
}
