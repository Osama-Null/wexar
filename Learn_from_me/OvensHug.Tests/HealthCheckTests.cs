using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using OvensHug.Data;
using OvensHug.Models;
using OvensHug.Services;

namespace OvensHug.Tests;

public class HealthCheckTests : IntegrationTestBase
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public HealthCheckTests(CustomWebApplicationFactory factory) : base(factory) { }

    #region Public Health Endpoint Tests

    [Fact]
    public async Task PublicHealth_ReturnsOkWithoutAuth()
    {
        TestHelpers.ClearAuth(Client);

        var response = await Client.GetAsync("/healthz");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        var health = JsonSerializer.Deserialize<HealthResponse>(content, JsonOptions);
        Assert.NotNull(health);
        Assert.Equal("OK", health.Status);
    }

    [Fact]
    public async Task PublicHealth_DoesNotExposeInternalDetails()
    {
        TestHelpers.ClearAuth(Client);

        var response = await Client.GetAsync("/healthz");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        
        Assert.DoesNotContain("database", content, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("connection", content, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("stack", content, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("exception", content, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("trace", content, StringComparison.OrdinalIgnoreCase);
    }

    #endregion

    #region Payment Health Endpoint Tests

    [Fact]
    public async Task PaymentHealth_ReturnsAvailabilityStatus()
    {
        TestHelpers.ClearAuth(Client);

        var response = await Client.GetAsync("/health/payments");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        var paymentHealth = JsonSerializer.Deserialize<PaymentHealthResponse>(content, JsonOptions);
        Assert.NotNull(paymentHealth);
        Assert.NotNull(paymentHealth.Message);
    }

    [Fact]
    public async Task PaymentHealth_WhenDisabled_ReturnsUnavailable()
    {
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);
        await Client.PostAsJsonAsync("/health/payments/toggle", new
        {
            OnlinePaymentEnabled = false,
            DisabledMessage = "Payments disabled for testing"
        });

        TestHelpers.ClearAuth(Client);
        var response = await Client.GetAsync("/health/payments");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        var paymentHealth = JsonSerializer.Deserialize<PaymentHealthResponse>(content, JsonOptions);
        Assert.NotNull(paymentHealth);
        Assert.False(paymentHealth.Available);
        Assert.Contains("disabled", paymentHealth.Message, StringComparison.OrdinalIgnoreCase);

        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);
        await Client.PostAsJsonAsync("/health/payments/toggle", new
        {
            OnlinePaymentEnabled = true,
            DisabledMessage = (string?)null
        });
    }

    #endregion

    #region Admin Diagnostics Tests

    [Fact]
    public async Task Diagnostics_RequiresAuthentication()
    {
        TestHelpers.ClearAuth(Client);

        var response = await Client.GetAsync("/health/diagnostics");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Diagnostics_RequiresAdminPolicy()
    {
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);

        var response = await Client.GetAsync("/health/diagnostics");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Diagnostics_ReturnsDetailedStatus()
    {
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        var response = await Client.GetAsync("/health/diagnostics");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        var diagnostics = JsonSerializer.Deserialize<DiagnosticsResponse>(content, JsonOptions);
        Assert.NotNull(diagnostics);
        Assert.NotNull(diagnostics.Checks);
        Assert.Contains("database", diagnostics.Checks.Keys);
        Assert.Contains("payments", diagnostics.Checks.Keys);
    }

    [Fact]
    public async Task Diagnostics_BreakGlassCanAccess()
    {
        await SeedBreakGlassUserAsync();
        await TestHelpers.AuthenticateAsAsync(Client, BreakGlassEmail, BreakGlassPassword);

        var response = await Client.GetAsync("/health/diagnostics");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    #endregion

    #region Payment Toggle Tests

    [Fact]
    public async Task PaymentToggle_RequiresAdminPolicy()
    {
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);

        var response = await Client.PostAsJsonAsync("/health/payments/toggle", new
        {
            OnlinePaymentEnabled = false,
            DisabledMessage = "Test"
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task PaymentToggle_DisablesPayments()
    {
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        var toggleResponse = await Client.PostAsJsonAsync("/health/payments/toggle", new
        {
            OnlinePaymentEnabled = false,
            DisabledMessage = "Maintenance in progress"
        });
        Assert.Equal(HttpStatusCode.OK, toggleResponse.StatusCode);

        TestHelpers.ClearAuth(Client);
        var healthResponse = await Client.GetAsync("/health/payments");
        var content = await healthResponse.Content.ReadAsStringAsync();
        var paymentHealth = JsonSerializer.Deserialize<PaymentHealthResponse>(content, JsonOptions);
        Assert.NotNull(paymentHealth);
        Assert.False(paymentHealth.Available);

        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);
        await Client.PostAsJsonAsync("/health/payments/toggle", new
        {
            OnlinePaymentEnabled = true,
            DisabledMessage = (string?)null
        });
    }

    [Fact]
    public async Task PaymentToggle_CreatesAuditLog()
    {
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        await Client.PostAsJsonAsync("/health/payments/toggle", new
        {
            OnlinePaymentEnabled = false,
            DisabledMessage = "Audit test"
        });

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var auditLog = db.SecurityAuditLogs
            .Where(l => l.Action == "PaymentConfigToggled")
            .OrderByDescending(l => l.Timestamp)
            .FirstOrDefault();

        Assert.NotNull(auditLog);
        Assert.Equal(AuditSeverity.High, auditLog.Severity);

        await Client.PostAsJsonAsync("/health/payments/toggle", new
        {
            OnlinePaymentEnabled = true,
            DisabledMessage = (string?)null
        });
    }

    #endregion

    #region Test Helpers

    private const string BreakGlassEmail = "breakglass@test.com";
    private const string BreakGlassPassword = "BreakGlass123!";

    private async Task SeedBreakGlassUserAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.RoleManager<ApplicationRole>>();

        if (!await roleManager.RoleExistsAsync("BreakGlass"))
        {
            await roleManager.CreateAsync(new ApplicationRole("BreakGlass", isSystem: true));
        }

        var breakGlassRole = await roleManager.FindByNameAsync("BreakGlass");
        if (breakGlassRole != null)
        {
            var permissions = db.Permissions.ToList();
            foreach (var perm in permissions)
            {
                if (!db.RolePermissions.Any(rp => rp.RoleId == breakGlassRole.Id && rp.PermissionId == perm.Id))
                {
                    db.RolePermissions.Add(new RolePermission
                    {
                        RoleId = breakGlassRole.Id,
                        PermissionId = perm.Id
                    });
                }
            }
            await db.SaveChangesAsync();
        }

        if (await userManager.FindByEmailAsync(BreakGlassEmail) != null)
            return;

        var user = new ApplicationUser
        {
            UserName = BreakGlassEmail,
            Email = BreakGlassEmail,
            FirstName = "Break",
            LastName = "Glass",
            EmailConfirmed = true,
            PhoneNumber = "99999999",
            IsBreakGlass = true,
            TwoFactorEnabled = false
        };

        var result = await userManager.CreateAsync(user, BreakGlassPassword);
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(user, "BreakGlass");
        }
    }

    private class HealthResponse
    {
        public string Status { get; set; } = "";
        public string? Timestamp { get; set; }
    }

    private class PaymentHealthResponse
    {
        public bool Available { get; set; }
        public string? Message { get; set; }
    }

    private class DiagnosticsResponse
    {
        public string? Status { get; set; }
        public DateTime? Timestamp { get; set; }
        public Dictionary<string, ComponentHealthResponse>? Checks { get; set; }
    }

    private class ComponentHealthResponse
    {
        public string? Name { get; set; }
        public string? Status { get; set; }
        public string? Duration { get; set; }
        public string? Description { get; set; }
    }

    #endregion
}
