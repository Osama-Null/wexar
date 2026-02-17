using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OvensHug.Data;
using OvensHug.Models;

namespace OvensHug.Services;

/// <summary>
/// Seeds sample data for development and testing.
/// Only runs in Development environment.
/// </summary>
public static class DataSeeder
{
    public static async Task SeedDevelopmentDataAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        // Delivery zones are now seeded separately via SeedDeliveryZonesAsync (runs in all environments)
        await SeedDeliveryZonesInternalAsync(db);

        // Only seed products/users if database is empty
        if (await db.Products.AnyAsync())
        {
            return; // Already seeded
        }

        // Seed test users
        await SeedUsersAsync(userManager, db);

        // Seed categories
        await SeedCategoriesAsync(db);

        // Seed products with options
        await SeedProductsAsync(db);
    }

    private static async Task SeedUsersAsync(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
    {
        // Development-only test accounts with hardcoded passwords
        // These are ONLY created in Development environment
        var testUsers = new[]
        {
            new { Email = "owner@ovenshug.test", Password = "TestOwner123!", FirstName = "Test", LastName = "Owner", Role = "Owner" },
            new { Email = "admin@ovenshug.test", Password = "TestAdmin123!", FirstName = "Test", LastName = "Admin", Role = "Admin" },
            new { Email = "employee@ovenshug.test", Password = "TestEmployee123!", FirstName = "Test", LastName = "Employee", Role = "Employee" },
            new { Email = "delivery@ovenshug.test", Password = "TestDelivery123!", FirstName = "Test", LastName = "Delivery", Role = "DeliveryAgent" },
            new { Email = "customer@ovenshug.test", Password = "TestCustomer123!", FirstName = "Test", LastName = "Customer", Role = "User" },
        };

        foreach (var testUser in testUsers)
        {
            if (await userManager.FindByEmailAsync(testUser.Email) != null)
                continue;

            var user = new ApplicationUser
            {
                UserName = testUser.Email,
                Email = testUser.Email,
                FirstName = testUser.FirstName,
                LastName = testUser.LastName,
                EmailConfirmed = true,
                PhoneNumber = "96512345"
            };

            var result = await userManager.CreateAsync(user, testUser.Password);
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(user, testUser.Role);

                // Create Customer record for User role
                if (testUser.Role == "User")
                {
                    db.Customers.Add(new Customer
                    {
                        ApplicationUserId = user.Id,
                        Name = $"{testUser.FirstName} {testUser.LastName}",
                        Email = testUser.Email,
                        PhoneNumber = "96512345"
                    });
                    await db.SaveChangesAsync();
                }
            }
        }
    }

    private static async Task SeedCategoriesAsync(ApplicationDbContext db)
    {
        var categories = new[]
        {
            new Category { Name = "Cakes", Description = "Delicious celebration and everyday cakes" },
            new Category { Name = "Cookies", Description = "Fresh baked cookies and biscuits" },
            new Category { Name = "Pastries", Description = "Traditional and modern pastries" },
            new Category { Name = "Chocolates", Description = "Handcrafted chocolates and truffles" },
            new Category { Name = "Traditional Sweets", Description = "Authentic Kuwaiti and Middle Eastern sweets" },
        };

        db.Categories.AddRange(categories);
        await db.SaveChangesAsync();
    }

    private static async Task SeedProductsAsync(ApplicationDbContext db)
    {
        var categories = await db.Categories.ToListAsync();
        var cakes = categories.First(c => c.Name == "Cakes");
        var cookies = categories.First(c => c.Name == "Cookies");
        var traditional = categories.First(c => c.Name == "Traditional Sweets");

        // Product 1: Chocolate Cake
        var chocolateCake = new Product
        {
            Name = "Chocolate Fudge Cake",
            Description = "Rich, moist chocolate cake with layers of chocolate ganache. Perfect for celebrations.",
            CategoryId = cakes.Id,
            InStock = true
        };
        db.Products.Add(chocolateCake);
        await db.SaveChangesAsync();

        var cakeSizeGroup = new OptionGroup { ProductId = chocolateCake.Id, Name = "Size", IsRequired = true };
        db.OptionGroups.Add(cakeSizeGroup);
        await db.SaveChangesAsync();

        db.Options.AddRange(
            new Option { OptionGroupId = cakeSizeGroup.Id, Name = "Small (6 inch)", Price = 8.000m },
            new Option { OptionGroupId = cakeSizeGroup.Id, Name = "Medium (8 inch)", Price = 12.000m },
            new Option { OptionGroupId = cakeSizeGroup.Id, Name = "Large (10 inch)", Price = 18.000m }
        );

        // Product 2: Red Velvet Cake
        var redVelvet = new Product
        {
            Name = "Red Velvet Cake",
            Description = "Classic red velvet cake with cream cheese frosting.",
            CategoryId = cakes.Id,
            InStock = true
        };
        db.Products.Add(redVelvet);
        await db.SaveChangesAsync();

        var rvSizeGroup = new OptionGroup { ProductId = redVelvet.Id, Name = "Size", IsRequired = true };
        db.OptionGroups.Add(rvSizeGroup);
        await db.SaveChangesAsync();

        db.Options.AddRange(
            new Option { OptionGroupId = rvSizeGroup.Id, Name = "Small (6 inch)", Price = 9.000m },
            new Option { OptionGroupId = rvSizeGroup.Id, Name = "Medium (8 inch)", Price = 14.000m },
            new Option { OptionGroupId = rvSizeGroup.Id, Name = "Large (10 inch)", Price = 20.000m }
        );

        // Product 3: Butter Cookies Box
        var butterCookies = new Product
        {
            Name = "Butter Cookies Assortment",
            Description = "Assorted butter cookies in a beautiful gift box.",
            CategoryId = cookies.Id,
            InStock = true
        };
        db.Products.Add(butterCookies);
        await db.SaveChangesAsync();

        var cookieBoxGroup = new OptionGroup { ProductId = butterCookies.Id, Name = "Box Size", IsRequired = true };
        db.OptionGroups.Add(cookieBoxGroup);
        await db.SaveChangesAsync();

        db.Options.AddRange(
            new Option { OptionGroupId = cookieBoxGroup.Id, Name = "Small (250g)", Price = 3.500m },
            new Option { OptionGroupId = cookieBoxGroup.Id, Name = "Medium (500g)", Price = 6.000m },
            new Option { OptionGroupId = cookieBoxGroup.Id, Name = "Large (1kg)", Price = 10.000m }
        );

        // Product 4: Baklava
        var baklava = new Product
        {
            Name = "Mixed Baklava",
            Description = "Traditional Middle Eastern baklava with pistachios and walnuts.",
            CategoryId = traditional.Id,
            InStock = true
        };
        db.Products.Add(baklava);
        await db.SaveChangesAsync();

        var baklavaGroup = new OptionGroup { ProductId = baklava.Id, Name = "Weight", IsRequired = true };
        db.OptionGroups.Add(baklavaGroup);
        await db.SaveChangesAsync();

        db.Options.AddRange(
            new Option { OptionGroupId = baklavaGroup.Id, Name = "500g", Price = 5.000m },
            new Option { OptionGroupId = baklavaGroup.Id, Name = "1kg", Price = 9.000m },
            new Option { OptionGroupId = baklavaGroup.Id, Name = "2kg", Price = 16.000m }
        );

        // Product 5: Out of Stock item (for testing)
        var specialCake = new Product
        {
            Name = "Seasonal Special Cake",
            Description = "Limited edition seasonal cake - currently unavailable.",
            CategoryId = cakes.Id,
            InStock = false // Out of stock
        };
        db.Products.Add(specialCake);
        await db.SaveChangesAsync();

        var specialGroup = new OptionGroup { ProductId = specialCake.Id, Name = "Size", IsRequired = true };
        db.OptionGroups.Add(specialGroup);
        await db.SaveChangesAsync();

        db.Options.Add(new Option { OptionGroupId = specialGroup.Id, Name = "Standard", Price = 25.000m });

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Seeds Kuwait delivery zones and configuration.
    /// Runs in ALL environments (essential reference data).
    /// </summary>
    public static async Task SeedDeliveryZonesAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await SeedDeliveryZonesInternalAsync(db);
    }

    private static async Task SeedDeliveryZonesInternalAsync(ApplicationDbContext db)
    {
        // Skip if already seeded
        if (await db.DeliveryZones.AnyAsync())
            return;

        // Seed delivery configuration (GLOBAL_FEE mode by default)
        if (!await db.DeliveryConfigs.AnyAsync())
        {
            db.DeliveryConfigs.Add(new DeliveryConfig
            {
                Mode = DeliveryFeeMode.GlobalFee,
                GlobalFee = 1.500m,
                OnNotFound = OnNotFoundBehavior.UseDefault,
                DefaultFee = 2.000m,
                DefaultEstimatedDeliveryDays = 1,
                UpdatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        // Kuwait's 6 governorates with their areas
        var zonesData = new Dictionary<string, (decimal fee, int days, string[] areas)>
        {
            ["Capital"] = (1.500m, 1, new[]
            {
                "Abdulla Al-Salem", "Adailiya", "Bnaid Al-Qar", "Daiya", "Dasma", "Doha",
                "Faiha", "Granada", "Jibla", "Kaifan", "Khaldiya", "Mansouriya", "Mirqab",
                "Nahdha", "Nuzha", "Qadsiya", "Qortuba", "Rawda", "Shamiya", "Sharq",
                "Shuwaikh", "Shuwaikh Industrial Area", "Sulaibikhat", "Qairawan", "Surra", "Yarmouk"
            }),
            ["Hawalli"] = (1.500m, 1, new[]
            {
                "Bayan", "Jabriya", "Rumaithiya", "Salam", "Salwa", "Al-Bida'a", "Anjafa",
                "Hawalli", "Hitteen", "Mishrif", "Mubarak Al-Abdullah", "Salmiya", "Shaab",
                "Shuhada", "Al-Siddiq", "Ministries Area", "Zahra"
            }),
            ["Mubarak Al-Kabeer"] = (2.000m, 1, new[]
            {
                "Abu Al Hasaniya", "Abu Ftaira", "Al-Adan", "Al Qurain", "Al-Qusour",
                "Al-Fnaitees", "Messila", "Al-Masayel", "Mubarak Al-Kabeer", "Sabah Al-Salem",
                "Subhan Industrial", "Wista", "West Abu Ftaira Herafiya"
            }),
            ["Ahmadi"] = (2.500m, 1, new[]
            {
                "Abu Halifa", "Mina Abdulla", "Ahmadi", "Ali Sabah Al-Salem", "Egaila",
                "Fahaheel", "Fahad Al-Ahmad", "Hadiya", "Jaber Al-Ali", "Khairan",
                "Mahboula", "Mangaf", "Riqqa", "Sabah Al Ahmad", "Sabahiya", "Fintas",
                "Al Shadadiya Industrial"
            }),
            ["Farwaniya"] = (2.000m, 1, new[]
            {
                "Abdullah Al-Mubarak", "Airport District", "Andalus", "Ardiya",
                "Ardiya Herafiya", "Ishbiliya", "Al-Dajeej", "Farwaniya", "Ferdous",
                "Jleeb Al-Shuyoukh", "Khaitan", "Omariya", "Rabiya", "Al-Rai", "Al-Riggai",
                "Rehab", "Sabah Al-Nasser", "West Abdullah Al-Mubarak", "South Abdullah Al-Mubarak"
            }),
            ["Jahra"] = (3.000m, 2, new[]
            {
                "Abdali", "Al-Mutlaa", "Kazma", "Bahra", "Kabd", "Jahra", "Naeem", "Nasseem",
                "Oyoun", "Qasr", "Jaber Al-Ahmad", "Saad Al Abdullah", "Sulaibiya",
                "Sulaibiya Agricultural Area", "Sulaibiya Residential", "Taima", "Waha"
            })
        };

        foreach (var (governorate, data) in zonesData)
        {
            var zone = new DeliveryZone
            {
                Governorate = governorate,
                DeliveryFee = data.fee,
                EstimatedDeliveryDays = data.days,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            foreach (var area in data.areas)
            {
                zone.Areas.Add(new DeliveryZoneArea
                {
                    AreaName = area,
                    AreaNameNormalized = area.Trim().ToLowerInvariant()
                });
            }

            db.DeliveryZones.Add(zone);
        }

        await db.SaveChangesAsync();
    }
}
