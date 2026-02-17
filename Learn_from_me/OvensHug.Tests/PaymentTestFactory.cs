using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using OvensHug.Data;
using OvensHug.Models;
using OvensHug.Services;

namespace OvensHug.Tests;

public class PaymentTestFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"PaymentTestDb_{Guid.NewGuid()}";

    public PaymentStatusResult? MockPaymentStatus { get; set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            // Remove existing DbContext registration
            var descriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>));
            if (descriptor != null)
            {
                services.Remove(descriptor);
            }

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

            // Add InMemory database
            services.AddDbContext<ApplicationDbContext>(options =>
            {
                options.UseInMemoryDatabase(_dbName);
                options.ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning));
            });

            // Replace UpaymentsService with mock
            services.RemoveAll<UpaymentsService>();
            services.RemoveAll<IUpaymentsService>();
            var mockService = new MockUpaymentsService(this);
            services.AddSingleton<IUpaymentsService>(sp => mockService);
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

        var permissions = db.Permissions.ToList();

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
        await CreateTestUserAsync(userManager, db, "user@test.com", "User123!", "Regular", "User", "User");

        // Seed category
        var category = new Category { Name = "Cakes", Description = "Delicious cakes" };
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        // Seed in-stock product with options
        var product = new Product
        {
            Name = "Chocolate Cake",
            Description = "Rich chocolate cake",
            CategoryId = category.Id,
            InStock = true
        };
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var optionGroup = new OptionGroup
        {
            ProductId = product.Id,
            Name = "Size",
            IsRequired = true
        };
        db.OptionGroups.Add(optionGroup);
        await db.SaveChangesAsync();

        db.Options.AddRange(
            new Option { OptionGroupId = optionGroup.Id, Name = "Small", Price = 5.000m },
            new Option { OptionGroupId = optionGroup.Id, Name = "Medium", Price = 8.000m },
            new Option { OptionGroupId = optionGroup.Id, Name = "Large", Price = 12.000m }
        );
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

public class MockUpaymentsService : IUpaymentsService
{
    private readonly PaymentTestFactory _factory;

    public MockUpaymentsService(PaymentTestFactory factory)
    {
        _factory = factory;
    }

    public Task<ChargeResult> CreateChargeAsync(ChargeRequest request)
    {
        return Task.FromResult(new ChargeResult
        {
            Success = true,
            PaymentLink = "https://mock-payment.test/pay",
            TrackId = $"mock-track-{request.Order.Id}"
        });
    }

    public Task<PaymentStatusResult?> GetPaymentStatusAsync(string trackId)
    {
        return Task.FromResult(_factory.MockPaymentStatus);
    }

    public Task<RefundResult> CreateRefundAsync(RefundRequest request)
    {
        return Task.FromResult(new RefundResult
        {
            Success = true,
            OrderId = request.OrderId,
            RefundOrderId = $"refund-{request.OrderId}"
        });
    }
}
