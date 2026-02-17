using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Wexar.Authorization;
using Wexar.Data;
using Wexar.Models;
using Wexar.Services;

var builder = WebApplication.CreateBuilder(args);

// MVC
builder.Services.AddControllersWithViews();

// Session
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Database
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Identity with cookie auth
builder.Services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedEmail = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders()
.AddClaimsPrincipalFactory<AppClaimsPrincipalFactory>();

// Cookie configuration
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// HttpContextAccessor
builder.Services.AddHttpContextAccessor();

// Authorization policies
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(Policies.ManageAll,
        policy => policy.Requirements.Add(new PermissionRequirement(Permissions.ManageAll)));
    options.AddPolicy(Policies.ManageStores,
        policy => policy.Requirements.Add(new PermissionRequirement(Permissions.ManageStores)));
    options.AddPolicy(Policies.ManageProducts,
        policy => policy.Requirements.Add(new PermissionRequirement(Permissions.ManageProducts)));
    options.AddPolicy(Policies.ManageInventory,
        policy => policy.Requirements.Add(new PermissionRequirement(Permissions.ManageInventory)));
    options.AddPolicy(Policies.ManageOrders,
        policy => policy.Requirements.Add(new PermissionRequirement(Permissions.ManageOrders)));
    options.AddPolicy(Policies.ManageUsers,
        policy => policy.Requirements.Add(new PermissionRequirement(Permissions.ManageUsers)));
    options.AddPolicy(Policies.ViewReports,
        policy => policy.Requirements.Add(new PermissionRequirement(Permissions.ViewReports)));
    options.AddPolicy(Policies.ManageCategories,
        policy => policy.Requirements.Add(new PermissionRequirement(Permissions.ManageCategories)));
    options.AddPolicy(Policies.ManageDelivery,
        policy => policy.Requirements.Add(new PermissionRequirement(Permissions.ManageDelivery)));
    options.AddPolicy(Policies.ManageRoles,
        policy => policy.Requirements.Add(new PermissionRequirement(Permissions.ManageRoles)));
    options.AddPolicy(Policies.ViewHealth,
        policy => policy.Requirements.Add(new PermissionRequirement(Permissions.ViewHealth)));
});

builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, PermissionHandler>();

// Application services
builder.Services.AddScoped<IStoreService, StoreService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();
builder.Services.AddScoped<IFileUploadService, FileUploadService>();

var app = builder.Build();

// Pipeline
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

// Area routes first
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

// Default MVC route
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// Seed data
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        await SeedData.InitializeAsync(services);
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred while seeding the database.");
    }
}

app.Run();
