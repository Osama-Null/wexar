using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OvensHug.Data;
using OvensHug.Models;
using DotNetEnv;

namespace OvensHug.Tests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"TestDb_{Guid.NewGuid()}";

    static CustomWebApplicationFactory()
    {
        // Load .env file from project root (same as main app uses)
        var projectRoot = FindProjectRoot();
        var envPath = Path.Combine(projectRoot, ".env");
        if (File.Exists(envPath))
        {
            Env.Load(envPath);
        }
    }

    private static string FindProjectRoot()
    {
        var dir = Directory.GetCurrentDirectory();
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir, "OvensHug.sln")))
                return dir;
            dir = Directory.GetParent(dir)?.FullName;
        }
        return Directory.GetCurrentDirectory();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((context, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ImageSigning:Secret"] = "test-secret-key-for-image-signing-32chars!"
            });
        });

        builder.ConfigureServices(services =>
        {
            // Remove existing DbContext registration
            var descriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>));
            if (descriptor != null)
            {
                services.Remove(descriptor);
            }

            // Remove any existing ApplicationDbContext service
            var dbContextDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(ApplicationDbContext));
            if (dbContextDescriptor != null)
            {
                services.Remove(dbContextDescriptor);
            }

            // Remove hosted services that need SQL Server
            var hostedServiceDescriptors = services
                .Where(d => d.ServiceType == typeof(IHostedService))
                .ToList();
            foreach (var hostedService in hostedServiceDescriptors)
            {
                services.Remove(hostedService);
            }

            // Add InMemory database with consistent name
            // Suppress transaction warnings since in-memory doesn't support transactions
            services.AddDbContext<ApplicationDbContext>(options =>
            {
                options.UseInMemoryDatabase(_dbName);
                options.ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning));
            });
        });

        builder.UseEnvironment("Development");
    }

    public async Task SeedDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        await db.Database.EnsureCreatedAsync();
        await SeedTestDataAsync(db, userManager, roleManager);
    }

    private static async Task SeedTestDataAsync(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager)
    {
        // Seed roles
        var roles = new[] { "Owner", "Developer", "Admin", "Employee", "DeliveryAgent", "User" };
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new ApplicationRole(role, isSystem: true));
            }
        }

        // Seed permissions
        var permissionNames = new[]
        {
            "CanManageAll",
            "CanManageOrders",
            "CanManageCatalog",
            "CanDeliverAssignedOrders",
            "CanManageSelf"
        };

        foreach (var permName in permissionNames)
        {
            if (!db.Permissions.Any(p => p.Name == permName))
            {
                db.Permissions.Add(new Permission { Name = permName });
            }
        }
        await db.SaveChangesAsync();

        // Load permissions
        var permissions = db.Permissions.ToList();

        // Define role-permission mappings
        var rolePermissionMap = new Dictionary<string, string[]>
        {
            ["Owner"] = permissionNames,
            ["Developer"] = permissionNames,
            ["Employee"] = new[] { "CanManageOrders", "CanManageCatalog" },
            ["DeliveryAgent"] = new[] { "CanDeliverAssignedOrders" },
            ["User"] = new[] { "CanManageSelf" }
        };

        foreach (var kvp in rolePermissionMap)
        {
            var role = await roleManager.FindByNameAsync(kvp.Key);
            if (role == null) continue;

            foreach (var permName in kvp.Value)
            {
                var permission = permissions.FirstOrDefault(p => p.Name == permName);
                if (permission == null) continue;

                if (!db.RolePermissions.Any(rp => rp.RoleId == role.Id && rp.PermissionId == permission.Id))
                {
                    db.RolePermissions.Add(new RolePermission
                    {
                        RoleId = role.Id,
                        PermissionId = permission.Id
                    });
                }
            }
        }
        await db.SaveChangesAsync();

        // Seed test users
        await CreateTestUserAsync(userManager, db, "owner@test.com", "Owner123!", "Owner", "Test", "Owner");
        await CreateTestUserAsync(userManager, db, "admin@test.com", "Admin123!", "Admin", "Test", "Developer");
        await CreateTestUserAsync(userManager, db, "employee@test.com", "Employee123!", "Employee", "Test", "Employee");
        await CreateTestUserAsync(userManager, db, "delivery@test.com", "Delivery123!", "Delivery", "Agent", "DeliveryAgent");
        await CreateTestUserAsync(userManager, db, "user@test.com", "User123!", "Regular", "User", "User");
        await CreateTestUserAsync(userManager, db, "user2@test.com", "User123!", "Another", "User", "User");

        // Seed categories
        var category = new Category { Name = "Cakes", Description = "Delicious cakes" };
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        // Seed in-stock product with options
        var product1 = new Product
        {
            Name = "Chocolate Cake",
            Description = "Rich chocolate cake",
            CategoryId = category.Id,
            InStock = true
        };
        db.Products.Add(product1);
        await db.SaveChangesAsync();

        var optionGroup1 = new OptionGroup
        {
            ProductId = product1.Id,
            Name = "Size",
            IsRequired = true
        };
        db.OptionGroups.Add(optionGroup1);
        await db.SaveChangesAsync();

        db.Options.AddRange(
            new Option { OptionGroupId = optionGroup1.Id, Name = "Small", Price = 5.000m },
            new Option { OptionGroupId = optionGroup1.Id, Name = "Medium", Price = 8.000m },
            new Option { OptionGroupId = optionGroup1.Id, Name = "Large", Price = 12.000m }
        );
        await db.SaveChangesAsync();

        // Seed out-of-stock product
        var outOfStockProduct = new Product
        {
            Name = "Vanilla Cake",
            Description = "Classic vanilla cake",
            CategoryId = category.Id,
            InStock = false
        };
        db.Products.Add(outOfStockProduct);
        await db.SaveChangesAsync();

        var optionGroup2 = new OptionGroup
        {
            ProductId = outOfStockProduct.Id,
            Name = "Size",
            IsRequired = true
        };
        db.OptionGroups.Add(optionGroup2);
        await db.SaveChangesAsync();

        db.Options.Add(new Option { OptionGroupId = optionGroup2.Id, Name = "Regular", Price = 7.000m });
        await db.SaveChangesAsync();

        // Seed delivery configuration (global fee mode for consistent test behavior)
        var deliveryConfig = new DeliveryConfig
        {
            Mode = DeliveryFeeMode.GlobalFee,
            GlobalFee = 1.500m,
            OnNotFound = OnNotFoundBehavior.UseDefault,
            DefaultFee = 2.000m,
            DefaultEstimatedDeliveryDays = 1,
            UpdatedAt = DateTime.UtcNow
        };
        db.DeliveryConfigs.Add(deliveryConfig);
        await db.SaveChangesAsync();
    }

    private static async Task CreateTestUserAsync(
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext db,
        string email,
        string password,
        string firstName,
        string lastName,
        string role)
    {
        if (await userManager.FindByEmailAsync(email) != null)
            return;

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = firstName,
            LastName = lastName,
            EmailConfirmed = true,
            PhoneNumber = "12345678"
        };

        var result = await userManager.CreateAsync(user, password);
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(user, role);

            if (role == "User")
            {
                var customer = new Customer
                {
                    ApplicationUserId = user.Id,
                    Name = $"{firstName} {lastName}",
                    Email = email,
                    PhoneNumber = "12345678"
                };
                db.Customers.Add(customer);
                await db.SaveChangesAsync();
            }
        }
    }
}

public static class TestUsers
{
    public const string OwnerEmail = "owner@test.com";
    public const string OwnerPassword = "Owner123!";

    public const string AdminEmail = "admin@test.com";
    public const string AdminPassword = "Admin123!";

    public const string EmployeeEmail = "employee@test.com";
    public const string EmployeePassword = "Employee123!";

    public const string DeliveryEmail = "delivery@test.com";
    public const string DeliveryPassword = "Delivery123!";

    public const string UserEmail = "user@test.com";
    public const string UserPassword = "User123!";

    public const string User2Email = "user2@test.com";
    public const string User2Password = "User123!";
}
