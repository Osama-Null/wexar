using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using OvensHug.Data;
using OvensHug.Models;
using System.Text.Json.Serialization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Diagnostics;
using Asp.Versioning;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Primitives;
using System.Linq;
using OvensHug.Services;
using Microsoft.AspNetCore.Authorization;
using OvensHug.Authorization;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using System.IO;
using Microsoft.OpenApi.Models;
using Microsoft.OpenApi.Writers;
using Microsoft.OpenApi.Extensions;
using OvensHug.Swagger;
using DotNetEnv;
using Microsoft.AspNetCore.HttpOverrides;
using Azure.Identity;
using Microsoft.AspNetCore.DataProtection;

// Load .env file if it exists (for local development with production-like settings)
var envPath = Path.Combine(Directory.GetCurrentDirectory(), ".env");
if (File.Exists(envPath))
{
    Env.Load(envPath);
}

var builder = WebApplication.CreateBuilder(args);

// Add environment variables to configuration (needed after Env.Load)
builder.Configuration.AddEnvironmentVariables();

// Validate required configuration on startup
ValidateConfiguration(builder.Configuration, builder.Environment);

// Add services to the container.
// Configure MVC with Views + JSON options (Views needed for Break-Glass console)
builder.Services.AddControllersWithViews().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
    options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
    options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});

// Use ProblemDetails for consistent error responses (RFC 7807)
builder.Services.AddProblemDetails();
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    // Return 422 UnprocessableEntity for validation errors instead of the default 400
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(entry => entry.Value is not null && entry.Value.Errors.Count > 0)
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value!.Errors.Select(e => e.ErrorMessage).ToArray()
            );
        var problem = new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status422UnprocessableEntity,
            Title = "Validation failed",
            Detail = "One or more validation errors occurred. See the 'errors' field for details."
        };
        return new UnprocessableEntityObjectResult(problem);
    };
});

// Expose API explorer and configure Swagger generation.
builder.Services.AddEndpointsApiExplorer();
// Configure Swagger/OpenAPI generation with versioned document, Bearer security
// definition and custom operation filters for concurrency and authorization.
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "OvensHug API",
        Version = "v1",
        Description = "RESTful API for the OvensHug dessert store"
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Example: 'Bearer {token}'",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    // Register custom operation filter for authorization.  Documentation for
    // concurrency headers has been removed as the API no longer uses ETag/
    // If‑Match for optimistic concurrency.
    options.OperationFilter<AuthorizeCheckOperationFilter>();
});

// 2. Database
builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"));
});

// 2.5 Data Protection - persist keys to Azure Blob Storage, encrypt with Key Vault
if (!builder.Environment.IsDevelopment())
{
    var blobUri = builder.Configuration["DataProtection:BlobUri"];
    var keyVaultKeyUri = builder.Configuration["DataProtection:KeyVaultKeyUri"];
    
    if (!string.IsNullOrEmpty(blobUri) && !string.IsNullOrEmpty(keyVaultKeyUri))
    {
        builder.Services.AddDataProtection()
            .SetApplicationName("OvensHug")
            .PersistKeysToAzureBlobStorage(new Uri(blobUri), new DefaultAzureCredential())
            .ProtectKeysWithAzureKeyVault(new Uri(keyVaultKeyUri), new DefaultAzureCredential());
        builder.Logging.AddFilter("Microsoft.AspNetCore.DataProtection", LogLevel.Information);
        Console.WriteLine("[INFO] Data Protection: Azure Blob + Key Vault (multi-replica safe)");
    }
    else
    {
        Console.WriteLine("[WARNING] Data Protection: Local keys only (single-replica mode - DO NOT scale)");
    }
}
else
{
    Console.WriteLine("[INFO] Data Protection: Development mode (local keys)");
}

// 3. Identity & Authentication
builder.Services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
{
    // Account lockout settings - lock indefinitely after 3 failures
    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 3;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromDays(36500); // ~100 years = indefinite

    // Password requirements
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequiredLength = 8;
})
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key is not configured")))
    };
});

// 4. Authorization & policies
builder.Services.AddAuthorization(options =>
{
    // Register policies dynamically via permission requirements.  Each
    // policy name corresponds to a permission defined in the database.
    var policyNames = new[]
    {
        "CanManageAll",
        "CanManageUsers",
        "CanManageRoles",
        "CanManageProducts",
        "CanManageCategories",
        "CanManageOrders",
        "CanViewOrders",
        "CanManageDeliveries",
        "CanDeliverAssignedOrders",
        "CanViewReports",
        "CanViewDashboard",
        "CanManageSettings",
        "CanManageCatalog",
        "CanManageSelf",
        "CanCustomRefund",
        "CanViewDiagnostics",
        "CanManageAudit",
        "CanManageBreakGlass"
    };

    foreach (var policyName in policyNames)
    {
        options.AddPolicy(policyName, policy =>
            policy.Requirements.Add(new PermissionRequirement(policyName)));
    }
});

// Register authorization handlers
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddSingleton<IAuthorizationHandler, BreakGlassAuthorizationHandler>();
builder.Services.AddScoped<IAuthorizationHandler, UserManagementAuthorizationHandler>();

// 4.5 Email service
builder.Services.Configure<PostmarkOptions>(builder.Configuration.GetSection(PostmarkOptions.SectionName));

// Use Postmark when configured, console logger otherwise
var postmarkToken = builder.Configuration["Postmark:ServerToken"];
if (!string.IsNullOrWhiteSpace(postmarkToken))
{
    builder.Services.AddScoped<IEmailService, PostmarkEmailService>();
}
else
{
    builder.Services.AddScoped<IEmailService, ConsoleEmailService>();
}

// OTP service for login verification
builder.Services.AddScoped<IOtpService, OtpService>();
builder.Services.AddSingleton<IClientIpResolver, ClientIpResolver>();

// Image signing service for Cloudflare R2 private images
builder.Services.AddSingleton<IImageSigningService, ImageSigningService>();

// R2 storage service for Cloudflare R2 image uploads
builder.Services.AddSingleton<IR2StorageService, R2StorageService>();

// 5. CORS
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? new[] { "*" };
builder.Services.AddCors(options =>
{
    options.AddPolicy("Default",
        policy =>
        {
            if (allowedOrigins.Contains("*"))
            {
                policy.AllowAnyOrigin();
            }
            else
            {
                policy.WithOrigins(allowedOrigins);
                policy.AllowCredentials();
            }
            policy.WithHeaders(
                "Content-Type",
                "Authorization",
                "X-Correlation-ID",
                "Idempotency-Key",
                "X-Requested-With",
                "Accept",
                "Origin"
            );
            policy.WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS");
        });
});

// 6. Rate limiting (Fixed window, global default)
builder.Services.AddRateLimiter(options =>
{
    // Return proper 429 response with Retry-After header
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/problem+json";
        
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfterValue)
            ? (int)retryAfterValue.TotalSeconds
            : 60;
        
        context.HttpContext.Response.Headers.RetryAfter = retryAfter.ToString();
        
        await context.HttpContext.Response.WriteAsJsonAsync(new
        {
            title = "Too many requests",
            detail = "You have exceeded the rate limit. Please try again later.",
            status = 429,
            retryAfter
        }, cancellationToken);
    };

    // General rate limit: 100 requests per minute per IP
    options.AddPolicy("fixed-per-ip", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 100,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            }));

    // Login: 5 attempts per IP per minute (sliding window)
    options.AddPolicy("auth-login", httpContext =>
        RateLimitPartition.GetSlidingWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                SegmentsPerWindow = 6,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            }));

    // Register: 3 registrations per IP per hour
    options.AddPolicy("auth-register", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 3,
                Window = TimeSpan.FromHours(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            }));

    // Password reset: 10 requests per IP per hour
    options.AddPolicy("password-reset", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromHours(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            }));

    // Break-Glass: Very strict - 5 attempts per 5 minutes
    options.AddPolicy("auth-strict", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(5),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            }));
});

// 7. API versioning
builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;
});

// 8. Caching
builder.Services.AddMemoryCache();
builder.Services.AddResponseCaching();
builder.Services.AddSingleton<IProductCacheService, ProductCacheService>();
builder.Services.AddSingleton<IWebhookUrlValidator, WebhookUrlValidator>();

builder.Services.AddHealthChecks().AddDbContextCheck<ApplicationDbContext>(
        "Database",
        failureStatus: HealthStatus.Unhealthy,
        tags: new[] { "ready" });

// 9. External services
// Register UPayments options and HTTP client for the payment gateway.
builder.Services.Configure<UpaymentsOptions>(builder.Configuration.GetSection(UpaymentsOptions.SectionName));
builder.Services.AddHttpClient<UpaymentsService>();
builder.Services.AddScoped<IUpaymentsService>(sp => sp.GetRequiredService<UpaymentsService>());

builder.Services.AddScoped<IAuditService, AuditService>();

// Email service already registered above (lines 186-195)

// Option validation service for cart/order validation
builder.Services.AddScoped<OptionValidationService>();

// Feature flag service for staged rollout of new features
builder.Services.AddSingleton<IFeatureFlagService, FeatureFlagService>();

// Delivery event publisher for webhook notifications
builder.Services.AddScoped<IDeliveryEventPublisher, DeliveryEventPublisher>();

// Delivery lifecycle service for dual-field delivery status management
builder.Services.AddScoped<IDeliveryLifecycleService, DeliveryLifecycleService>();

// Delivery fee service for zone-based and global fee calculation
builder.Services.AddScoped<IDeliveryFeeService, DeliveryFeeService>();

// Payment configuration service for enabling/disabling online payments
builder.Services.AddScoped<IPaymentConfigService, PaymentConfigService>();

// Security services
builder.Services.AddScoped<ISecurityAuditService, SecurityAuditService>();
builder.Services.AddScoped<IUserAccessService, UserAccessService>();
builder.Services.AddScoped<IPaymentHealthService, PaymentHealthService>();
builder.Services.AddScoped<ICorrelationIdAccessor, CorrelationIdAccessor>();
builder.Services.AddHttpContextAccessor();

// HTTP client factory for webhooks
builder.Services.AddHttpClient("Webhooks");

builder.Services.AddHostedService<OutboxPublisherHostedService>();
builder.Services.AddHostedService<IdempotencyKeyCleanupService>();
builder.Services.AddHostedService<WebhookOutboxProcessor>();
builder.Services.AddHostedService<PaymentHealthMonitorService>();
builder.Services.AddHostedService<UnpaidOrderExpiryService>();

// Configure forwarded headers for reverse proxy (Azure Container Apps + Cloudflare)
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
    options.ForwardLimit = null;
});

var app = builder.Build();

// Handle unobserved task exceptions to prevent process crashes
TaskScheduler.UnobservedTaskException += (sender, e) =>
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogError(e.Exception, "Unobserved task exception occurred. This would have crashed the process.");
    e.SetObserved(); // Prevent process crash
};

// Handle unhandled exceptions in the current AppDomain
AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    var exception = e.ExceptionObject as Exception;
    logger.LogCritical(exception, "Unhandled exception in AppDomain. IsTerminating: {IsTerminating}", e.IsTerminating);
};

// Seed default roles and permissions at startup.  Ensures that the built‑in
// roles (Owner, Developer, Employee, DeliveryAgent, User) and their
// corresponding permissions exist in the database.  Without seeding, dynamic
// authorization policies would have no effect.
await SeedRolesAndPermissionsAsync(app.Services);

// Seed Kuwait delivery zones (runs in ALL environments - essential reference data)
await DataSeeder.SeedDeliveryZonesAsync(app.Services);

// Seed development data (users, categories, products) in Development environment only
if (app.Environment.IsDevelopment())
{
    await DataSeeder.SeedDevelopmentDataAsync(app.Services);
}

// Use forwarded headers from reverse proxy (must be before other middleware)
app.UseForwardedHeaders();

// Configure the HTTP request pipeline.
// Swagger/OpenAPI specification is only exposed in development environments
// to prevent information disclosure in production.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    // Expose a YAML representation of the OpenAPI document alongside the default JSON.
    app.MapGet("/swagger/v1/swagger.yaml", (Swashbuckle.AspNetCore.Swagger.ISwaggerProvider provider) =>
    {
        var document = provider.GetSwagger("v1");
        using var writer = new StringWriter();
        var yamlWriter = new OpenApiYamlWriter(writer);
        document.SerializeAsV3(yamlWriter);
        yamlWriter.Flush();
        var yaml = writer.ToString();
        return Results.Text(yaml, "application/yaml");
    });
}

// Global error handling – unhandled exceptions will be converted to ProblemDetails
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exceptionFeature = context.Features.Get<IExceptionHandlerFeature>();
        var exception = exceptionFeature?.Error;

        // Log the exception with full details
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("GlobalExceptionHandler");
        var correlationId = context.Items.ContainsKey("CorrelationId") ? context.Items["CorrelationId"]?.ToString() : null;

        logger.LogError(exception,
            "Unhandled exception caught by global handler. Path: {Path}, Method: {Method}, CorrelationId: {CorrelationId}, ExceptionType: {ExceptionType}",
            context.Request.Path,
            context.Request.Method,
            correlationId,
            exception?.GetType().FullName);

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Detail = app.Environment.IsDevelopment() ? exception?.ToString() : exception?.Message,
            Instance = context.Request.Path
        };

        // Add correlation ID to response for debugging
        if (!string.IsNullOrEmpty(correlationId))
        {
            problem.Extensions["correlationId"] = correlationId;
        }

        context.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(problem);
    });
});

// HSTS (HTTP Strict Transport Security) - only in production
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

// HTTPS redirection
app.UseHttpsRedirection();

// Enable response caching
app.UseResponseCaching();

// Apply rate limiting
app.UseRateLimiter();

// Apply CORS policy
app.UseCors("Default");

// Correlation ID middleware – assigns or propagates a correlation ID for request tracking
app.Use(async (context, next) =>
{
    // Try to read an existing correlation ID from the request
    if (!context.Request.Headers.TryGetValue("X-Correlation-ID", out var correlationId) || StringValues.IsNullOrEmpty(correlationId))
    {
        correlationId = Guid.NewGuid().ToString();
    }
    // Store in HttpContext for downstream access
    context.Items["CorrelationId"] = correlationId.ToString();
    // Echo back in response header
    context.Response.Headers["X-Correlation-ID"] = correlationId.ToString();
    await next.Invoke();
});

// Simple request/response logging middleware.  Logs the HTTP method, path and correlation ID.
app.Use(async (context, next) =>
{
    var logger = context.RequestServices.GetService<ILoggerFactory>()?.CreateLogger("RequestLogging");
    var correlationId = context.Items.ContainsKey("CorrelationId") ? context.Items["CorrelationId"] : null;
    logger?.LogInformation("HTTP {Method} {Path} started. CorrelationId: {CorrelationId}", context.Request.Method, context.Request.Path, correlationId);
    await next.Invoke();
    logger?.LogInformation("HTTP {Method} {Path} completed with {StatusCode}. CorrelationId: {CorrelationId}", context.Request.Method, context.Request.Path, context.Response.StatusCode, correlationId);
});

// Authentication/Authorization pipeline
app.UseAuthentication();
app.UseAuthorization();

// Map controllers
app.MapControllers().RequireRateLimiting("fixed-per-ip");

app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");

// Run the app
app.Run();

static async Task SeedRolesAndPermissionsAsync(IServiceProvider services)
{
    using var scope = services.CreateScope();
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    // Define the set of system permissions with descriptions.
    // These are predefined and cannot be created, modified, or deleted by users.
    var systemPermissions = new Dictionary<string, string>
    {
        ["CanManageAll"] = "Full administrative access to all system features",
        ["CanManageUsers"] = "Create, update, and delete user accounts",
        ["CanManageRoles"] = "Create, update, and delete custom roles; assign permissions to custom roles",
        ["CanManageProducts"] = "Create, update, and delete products",
        ["CanManageCategories"] = "Create, update, and delete categories",
        ["CanManageOrders"] = "View and manage all orders, update order status",
        ["CanViewOrders"] = "View order details (read-only)",
        ["CanManageDeliveries"] = "Manage delivery assignments and reassignments",
        ["CanDeliverAssignedOrders"] = "Update status of assigned deliveries",
        ["CanViewReports"] = "Access reporting and analytics dashboards",
        ["CanViewDashboard"] = "Access the main dashboard",
        ["CanManageSettings"] = "Modify system-wide settings",
        ["CanManageCatalog"] = "Legacy permission for managing products and categories",
        ["CanManageSelf"] = "Manage own profile and account settings",
        ["CanCustomRefund"] = "Issue custom refund amounts (Owner only)",
        ["CanManageAudit"] = "View and manage security audit logs",
        ["CanViewDiagnostics"] = "Access detailed health check and diagnostic information",
        ["CanManageBreakGlass"] = "Manage BreakGlass emergency access (BreakGlass role only)"
    };

    // Ensure each permission exists with IsSystem = true
    foreach (var (permName, description) in systemPermissions)
    {
        var existingPerm = await db.Permissions.FirstOrDefaultAsync(p => p.Name == permName);
        if (existingPerm == null)
        {
            db.Permissions.Add(new Permission
            {
                Name = permName,
                Description = description,
                IsSystem = true
            });
        }
        else
        {
            existingPerm.Description = description;
            existingPerm.IsSystem = true;
        }
    }
    await db.SaveChangesAsync();

    // Define system roles with descriptions
    var systemRoles = new Dictionary<string, string>
    {
        ["Owner"] = "Full access to all system features. Cannot be modified or deleted.",
        ["Developer"] = "Full access for development and debugging. Cannot be modified or deleted.",
        ["Admin"] = "Administrative access to business operations. Cannot be modified or deleted.",
        ["Employee"] = "Staff access for day-to-day operations. Cannot be modified or deleted.",
        ["DeliveryAgent"] = "Access to manage assigned deliveries. Cannot be modified or deleted.",
        ["User"] = "Customer access for self-service features. Cannot be modified or deleted.",
        ["BreakGlass"] = "Emergency super admin account. Full system access with MFA required."
    };

    // Ensure each system role exists with IsSystem = true
    foreach (var (roleName, description) in systemRoles)
    {
        var existingRole = await roleManager.FindByNameAsync(roleName);
        if (existingRole == null)
        {
            var newRole = new ApplicationRole(roleName, isSystem: true, description: description);
            await roleManager.CreateAsync(newRole);
        }
        else
        {
            existingRole.IsSystem = true;
            existingRole.Description = description;
            await roleManager.UpdateAsync(existingRole);
        }
    }

    // Load permissions again with IDs
    var permissions = await db.Permissions.ToListAsync();

    // Define which permissions each system role should have
    var rolePermissionMap = new Dictionary<string, IEnumerable<string>>
    {
        ["Owner"] = systemPermissions.Keys, // Owner has all permissions
        ["Developer"] = systemPermissions.Keys, // Developer has all permissions
        ["BreakGlass"] = systemPermissions.Keys, // BreakGlass has all permissions (emergency access)
        ["Admin"] = new[]
        {
            "CanManageUsers", "CanManageRoles", "CanManageProducts", "CanManageCategories",
            "CanManageOrders", "CanViewOrders", "CanManageDeliveries", "CanViewReports",
            "CanViewDashboard", "CanManageCatalog", "CanManageSelf"
        },
        ["Employee"] = new[]
        {
            "CanManageProducts", "CanManageCategories", "CanManageOrders", "CanViewOrders",
            "CanViewDashboard", "CanManageCatalog"
        },
        ["DeliveryAgent"] = new[] { "CanDeliverAssignedOrders", "CanViewDashboard" },
        ["User"] = new[] { "CanManageSelf" }
    };

    // Assign permissions to system roles
    foreach (var (roleName, permsForRole) in rolePermissionMap)
    {
        var role = await roleManager.FindByNameAsync(roleName);
        if (role == null) continue;
        var roleId = role.Id;

        // Determine which permissions should exist for this role
        var desiredPermissionIds = permissions
            .Where(p => permsForRole.Contains(p.Name))
            .Select(p => p.Id)
            .ToHashSet();

        // Current assignments
        var currentPermissionIds = db.RolePermissions
            .Where(rp => rp.RoleId == roleId)
            .Select(rp => rp.PermissionId)
            .ToHashSet();

        // Add missing assignments
        var toAdd = desiredPermissionIds.Except(currentPermissionIds).ToList();
        foreach (var permId in toAdd)
        {
            db.RolePermissions.Add(new RolePermission
            {
                RoleId = roleId,
                PermissionId = permId
            });
        }
        // Remove assignments no longer desired (only for system roles during seeding)
        var toRemove = currentPermissionIds.Except(desiredPermissionIds).ToList();
        if (toRemove.Count > 0)
        {
            var rpToRemove = db.RolePermissions.Where(rp => rp.RoleId == roleId && toRemove.Contains(rp.PermissionId));
            db.RolePermissions.RemoveRange(rpToRemove);
        }
    }
    await db.SaveChangesAsync();

    // Backfill: confirm email for all existing users created before email verification was enforced
    var unconfirmedUsers = await db.Users.Where(u => !u.EmailConfirmed).ToListAsync();
    if (unconfirmedUsers.Any())
    {
        foreach (var u in unconfirmedUsers)
        {
            u.EmailConfirmed = true;
        }
        await db.SaveChangesAsync();
        logger.LogInformation("Backfilled EmailConfirmed=true for {Count} existing users", unconfirmedUsers.Count);
    }

    // Seed initial admin from environment variables (production-safe)
    await SeedInitialAdminFromEnvAsync(userManager, logger);
}

/// <summary>
/// Creates the initial Developer account from environment variables.
/// This runs on every startup but only creates the user if they don't exist.
/// 
/// Developer account (for development/debugging/initial setup):
///   - DEVELOPER_EMAIL (defaults to oa@ovenshugkw.com if not set)
///   - DEVELOPER_PASSWORD (required)
///   - DEVELOPER_FIRST_NAME, DEVELOPER_LAST_NAME (optional)
/// 
/// Owner and other admin accounts should be created via the API after initial setup.
/// </summary>
static async Task SeedInitialAdminFromEnvAsync(UserManager<ApplicationUser> userManager, ILogger logger)
{
    // Only seed Developer account - Owner should be created via API
    var email = Environment.GetEnvironmentVariable("DEVELOPER_EMAIL");
    var password = Environment.GetEnvironmentVariable("DEVELOPER_PASSWORD");
    
    // Default developer email for OvensHug
    if (string.IsNullOrWhiteSpace(email))
    {
        email = "oa@ovenshugkw.com";
    }
    
    if (string.IsNullOrWhiteSpace(password))
    {
        logger.LogInformation("DEVELOPER_PASSWORD not set, skipping developer account seeding");
        return;
    }
    
    var existingUser = await userManager.FindByEmailAsync(email);
    if (existingUser != null)
    {
        logger.LogDebug("Developer account {Email} already exists, skipping creation", email);
        return;
    }
    
    var firstName = Environment.GetEnvironmentVariable("DEVELOPER_FIRST_NAME") ?? "Developer";
    var lastName = Environment.GetEnvironmentVariable("DEVELOPER_LAST_NAME") ?? "OvensHug";
    
    var user = new ApplicationUser
    {
        UserName = email,
        Email = email,
        FirstName = firstName,
        LastName = lastName,
        EmailConfirmed = true, // Bootstrap account - auto-confirmed
        IsActive = true
    };
    
    var result = await userManager.CreateAsync(user, password);
    if (result.Succeeded)
    {
        await userManager.AddToRoleAsync(user, "Developer");
        logger.LogInformation("Created initial Developer account: {Email}", email);
    }
    else
    {
        var errors = string.Join(", ", result.Errors.Select(e => e.Description));
        logger.LogError("Failed to create Developer account {Email}: {Errors}", email, errors);
    }
}

/// <summary>
/// Validates that all required configuration values are present.
/// Throws on startup if critical configuration is missing.
/// </summary>
static void ValidateConfiguration(IConfiguration configuration, IWebHostEnvironment environment)
{
    var errors = new List<string>();

    // JWT Configuration
    var jwtKey = configuration["Jwt:Key"];
    if (string.IsNullOrWhiteSpace(jwtKey))
    {
        errors.Add("Jwt:Key is required. Set via environment variable 'Jwt__Key' or appsettings.");
    }
    else if (jwtKey.Length < 32)
    {
        errors.Add("Jwt:Key must be at least 32 characters (256 bits) for security.");
    }

    // Connection String
    var connectionString = configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        errors.Add("ConnectionStrings:DefaultConnection is required. Set via environment variable 'ConnectionStrings__DefaultConnection'.");
    }

    // CORS - warn in production if using wildcards
    if (!environment.IsDevelopment())
    {
        var corsOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
        if (corsOrigins == null || corsOrigins.Length == 0)
        {
            errors.Add("Cors:AllowedOrigins must be configured in production. Set specific allowed origins.");
        }
        else if (corsOrigins.Any(o => o == "*"))
        {
            errors.Add("Cors:AllowedOrigins cannot use wildcard '*' in production.");
        }
    }

    // UPayments - only required in production
    if (!environment.IsDevelopment())
    {
        var upaymentFields = new[] { "ApiKey", "ReturnUrl", "CancelUrl", "NotificationUrl" };
        foreach (var field in upaymentFields)
        {
            var value = configuration[$"Upayments:{field}"];
            if (string.IsNullOrWhiteSpace(value))
            {
                errors.Add($"Upayments:{field} is required in production. Set via environment variable 'Upayments__{field}'.");
            }
        }
    }

    // Postmark - required in production
    if (!environment.IsDevelopment())
    {
        var postmarkServerToken = configuration["Postmark:ServerToken"];
        if (string.IsNullOrWhiteSpace(postmarkServerToken))
        {
            errors.Add("Postmark:ServerToken is required in production. Set via environment variable 'Postmark__ServerToken'.");
        }
        
        var postmarkPublicUrl = configuration["Postmark:PublicBaseUrl"];
        if (string.IsNullOrWhiteSpace(postmarkPublicUrl))
        {
            errors.Add("Postmark:PublicBaseUrl is required in production. Set via environment variable 'Postmark__PublicBaseUrl'.");
        }
    }

    // R2 Storage - required in production
    if (!environment.IsDevelopment())
    {
        var r2Fields = new[] { "ServiceUrl", "AccessKeyId", "SecretAccessKey" };
        foreach (var field in r2Fields)
        {
            var value = configuration[$"R2:{field}"];
            if (string.IsNullOrWhiteSpace(value))
            {
                errors.Add($"R2:{field} is required in production. Set via environment variable 'R2__{field}'.");
            }
        }
    }

    // Image Signing - required in production
    if (!environment.IsDevelopment())
    {
        var imageSigningSecret = configuration["ImageSigning:Secret"];
        if (string.IsNullOrWhiteSpace(imageSigningSecret))
        {
            errors.Add("ImageSigning:Secret is required in production. Set via environment variable 'ImageSigning__Secret'.");
        }
    }

    // Data Protection - recommended in production for key persistence
    if (!environment.IsDevelopment())
    {
        var blobUri = configuration["DataProtection:BlobUri"];
        var keyVaultKeyUri = configuration["DataProtection:KeyVaultKeyUri"];
        if (string.IsNullOrWhiteSpace(blobUri) || string.IsNullOrWhiteSpace(keyVaultKeyUri))
        {
            // Log warning instead of error - app can still run with ephemeral keys
            Console.WriteLine("WARNING: DataProtection:BlobUri and DataProtection:KeyVaultKeyUri are not configured. Keys will not persist across restarts.");
        }
    }

    if (errors.Count > 0)
    {
        var message = "Configuration validation failed:\n" + string.Join("\n", errors.Select(e => $"  - {e}"));
        throw new InvalidOperationException(message);
    }
}

// Make the implicit Program class accessible to the test project
public partial class Program { }