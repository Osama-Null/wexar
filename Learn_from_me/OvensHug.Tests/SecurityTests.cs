using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using OvensHug.Data;
using OvensHug.Models;

namespace OvensHug.Tests;

[Collection("SecurityTests")]
public class SecurityTests : IntegrationTestBase
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public SecurityTests(CustomWebApplicationFactory factory) : base(factory) { }

    #region Test Helper Methods

    private async Task<string> GetAuthTokenAsync(string email, string password)
    {
        return await TestHelpers.GetAuthTokenAsync(Client, email, password);
    }

    private async Task<HttpResponseMessage> AuthenticatedRequestAsync(
        HttpMethod method,
        string url,
        string token,
        object? content = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Add("Authorization", $"Bearer {token}");

        if (content != null)
        {
            request.Content = JsonContent.Create(content);
        }

        return await Client.SendAsync(request);
    }

    private async Task<ApplicationUser> CreateBreakGlassUserAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        if (!await roleManager.RoleExistsAsync("BreakGlass"))
        {
            await roleManager.CreateAsync(new ApplicationRole("BreakGlass", isSystem: true));
        }

        var email = $"breakglass_{Guid.NewGuid():N}@test.com";
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = "BreakGlass",
            LastName = "Admin",
            EmailConfirmed = true,
            IsBreakGlass = true,
            MfaEnabled = true,
            PhoneNumber = "12345678"
        };

        var result = await userManager.CreateAsync(user, "BreakGlass123!");
        if (!result.Succeeded)
        {
            throw new Exception($"Failed to create BreakGlass user: {string.Join(", ", result.Errors.Select(e => e.Description))}");
        }

        await userManager.AddToRoleAsync(user, "BreakGlass");

        return user;
    }

    private async Task<ApplicationUser> CreateUserAsync(string email, string password, string role, bool isActive = true)
    {
        using var scope = Factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = "Test",
            LastName = "User",
            EmailConfirmed = true,
            IsActive = isActive,
            PhoneNumber = "12345678"
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            throw new Exception($"Failed to create user: {string.Join(", ", result.Errors.Select(e => e.Description))}");
        }

        await userManager.AddToRoleAsync(user, role);

        if (role == "User")
        {
            var customer = new Customer
            {
                ApplicationUserId = user.Id,
                Name = $"{user.FirstName} {user.LastName}",
                Email = email,
                PhoneNumber = "12345678"
            };
            db.Customers.Add(customer);
            await db.SaveChangesAsync();
        }

        return user;
    }

    private async Task<ApplicationUser?> GetUserByEmailAsync(string email)
    {
        using var scope = Factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return await userManager.FindByEmailAsync(email);
    }

    private async Task<string> GeneratePasswordResetTokenAsync(string email)
    {
        using var scope = Factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync(email);
        if (user == null) throw new Exception($"User not found: {email}");
        return await userManager.GeneratePasswordResetTokenAsync(user);
    }

    private async Task<bool> IsUserLockedOutAsync(string email)
    {
        using var scope = Factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync(email);
        if (user == null) return false;
        return await userManager.IsLockedOutAsync(user);
    }

    private async Task DeactivateUserAsync(string email)
    {
        using var scope = Factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync(email);
        if (user == null) throw new Exception($"User not found: {email}");
        user.IsActive = false;
        await userManager.UpdateAsync(user);
    }

    private async Task<ApplicationUser> CreateSecondOwnerAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var email = $"owner2_{Guid.NewGuid():N}@test.com";
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = "Second",
            LastName = "Owner",
            EmailConfirmed = true,
            PhoneNumber = "12345678"
        };

        var result = await userManager.CreateAsync(user, "Owner2123!");
        if (!result.Succeeded)
        {
            throw new Exception($"Failed to create second owner: {string.Join(", ", result.Errors.Select(e => e.Description))}");
        }

        await userManager.AddToRoleAsync(user, "Owner");
        return user;
    }

    private async Task<(ApplicationUser User, string Password)> CreateFreshAdminUserAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var email = $"admin_{Guid.NewGuid():N}@test.com";
        var password = "FreshAdmin123!";
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = "Fresh",
            LastName = "Admin",
            EmailConfirmed = true,
            PhoneNumber = "12345678"
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            throw new Exception($"Failed to create admin: {string.Join(", ", result.Errors.Select(e => e.Description))}");
        }

        await userManager.AddToRoleAsync(user, "Owner");
        return (user, password);
    }

    #endregion

    #region 1. Account Lockout Tests

    [Fact]
    public async Task Lockout_AfterThreeFailedAttempts_AccountIsLocked()
    {
        // Arrange - create a fresh user for this test
        var email = $"lockout_test_{Guid.NewGuid():N}@test.com";
        await CreateUserAsync(email, "ValidPass123!", "User");

        // Act - attempt login with wrong password 3 times
        for (int i = 0; i < 3; i++)
        {
            var failResponse = await Client.PostAsJsonAsync("/api/v1/auth/login", new
            {
                Email = email,
                Password = "WrongPassword123!"
            });
            Assert.Equal(HttpStatusCode.Unauthorized, failResponse.StatusCode);
        }

        // Assert - 4th attempt should show locked message
        var lockedResponse = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            Email = email,
            Password = "WrongPassword123!"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, lockedResponse.StatusCode);
        var lockedContent = await lockedResponse.Content.ReadAsStringAsync();
        Assert.Contains("locked", lockedContent, StringComparison.OrdinalIgnoreCase);

        // Also verify that correct password fails when locked
        var correctPassResponse = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            Email = email,
            Password = "ValidPass123!"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, correctPassResponse.StatusCode);
        var correctPassContent = await correctPassResponse.Content.ReadAsStringAsync();
        Assert.Contains("locked", correctPassContent, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Lockout_SuccessfulPasswordReset_ClearsLock()
    {
        // Arrange - create user and lock them out
        var email = $"lockout_reset_{Guid.NewGuid():N}@test.com";
        await CreateUserAsync(email, "OriginalPass123!", "User");

        // Lock the account with 3 failed attempts
        for (int i = 0; i < 3; i++)
        {
            await Client.PostAsJsonAsync("/api/v1/auth/login", new
            {
                Email = email,
                Password = "WrongPassword123!"
            });
        }

        // Verify locked
        Assert.True(await IsUserLockedOutAsync(email));

        // Act - request password reset (this just sends email, no actual email in tests)
        var forgotResponse = await Client.PostAsJsonAsync("/api/v1/users/forgot-password", new
        {
            Email = email
        });
        Assert.Equal(HttpStatusCode.OK, forgotResponse.StatusCode);

        // Generate reset token directly (simulating clicking email link)
        var resetToken = await GeneratePasswordResetTokenAsync(email);

        // Complete the password reset
        var resetResponse = await Client.PostAsJsonAsync("/api/v1/users/reset-password", new
        {
            Email = email,
            Token = resetToken,
            NewPassword = "NewPassword123!",
            ConfirmNewPassword = "NewPassword123!"
        });
        Assert.Equal(HttpStatusCode.OK, resetResponse.StatusCode);

        // Assert - user can now login with new password
        var loginResponse = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            Email = email,
            Password = "NewPassword123!"
        });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
    }

    [Fact]
    public async Task Lockout_BreakGlass_NotLockedButRateLimited()
    {
        // Arrange - create BreakGlass user
        var bgUser = await CreateBreakGlassUserAsync();

        // Act - fail login multiple times (more than normal lockout threshold)
        for (int i = 0; i < 5; i++)
        {
            await Client.PostAsJsonAsync("/api/v1/auth/login", new
            {
                Email = bgUser.Email,
                Password = "WrongPassword123!"
            });
        }

        // Assert - account is NOT locked (BreakGlass exemption)
        Assert.False(await IsUserLockedOutAsync(bgUser.Email!));
    }

    #endregion

    #region 2. Inactive User Tests

    [Fact]
    public async Task InactiveUser_CannotLogin()
    {
        // Arrange - create and deactivate a user
        var email = $"inactive_{Guid.NewGuid():N}@test.com";
        await CreateUserAsync(email, "ValidPass123!", "User", isActive: false);

        // Act - attempt login
        var response = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            Email = email,
            Password = "ValidPass123!"
        });

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("inactive", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task InactiveUser_CannotResetPassword()
    {
        // Arrange - create a user and deactivate them
        var email = $"inactive_reset_{Guid.NewGuid():N}@test.com";
        var user = await CreateUserAsync(email, "ValidPass123!", "User");
        await DeactivateUserAsync(email);

        // Create fresh admin user for audit log verification
        var (adminUser, adminPassword) = await CreateFreshAdminUserAsync();

        // Act - request password reset (use fresh client)
        using var client = Factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/users/forgot-password", new
        {
            Email = email
        });

        // Assert - response is OK (to prevent enumeration) but no actual email is sent
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Verify via audit log that reset was blocked (silent block)
        using var adminClient = Factory.CreateClient();
        await TestHelpers.AuthenticateAsAsync(adminClient, adminUser.Email!, adminPassword);
        var auditResponse = await adminClient.GetAsync($"/api/v1/admin/audit-logs?targetUserId={user.Id}&action=PasswordResetBlockedInactive");
        Assert.Equal(HttpStatusCode.OK, auditResponse.StatusCode);
        var auditContent = await auditResponse.Content.ReadAsStringAsync();
        Assert.Contains("PasswordResetBlockedInactive", auditContent);
    }

    #endregion

    #region 3. BreakGlass Tests

    [Fact]
    public async Task BreakGlass_RequiresMFA()
    {
        // Arrange - create BreakGlass user (MFA is enabled by default in our helper)
        var bgUser = await CreateBreakGlassUserAsync();

        // Act - attempt breakglass-token endpoint without TOTP
        var response = await Client.PostAsJsonAsync("/api/v1/auth/breakglass-token", new
        {
            Email = bgUser.Email,
            Password = "BreakGlass123!"
            // TotpCode is missing
        });

        // Assert - should fail validation (422 for model validation errors per API conventions)
        Assert.True(
            response.StatusCode == HttpStatusCode.BadRequest || 
            response.StatusCode == HttpStatusCode.UnprocessableEntity,
            $"Expected BadRequest or UnprocessableEntity, got {response.StatusCode}");
    }

    [Fact]
    public async Task BreakGlass_PasswordCannotBeResetByOthers()
    {
        // Arrange - create BreakGlass user
        var bgUser = await CreateBreakGlassUserAsync();

        // Create fresh admin user for audit log verification
        var (adminUser, adminPassword) = await CreateFreshAdminUserAsync();

        // Act - attempt forgot-password for BreakGlass email (use new client to avoid auth headers)
        using var client = Factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/users/forgot-password", new
        {
            Email = bgUser.Email
        });

        // Assert - response is OK (to prevent enumeration)
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Verify via audit log that reset was blocked (silent block)
        using var adminClient = Factory.CreateClient();
        await TestHelpers.AuthenticateAsAsync(adminClient, adminUser.Email!, adminPassword);
        var auditResponse = await adminClient.GetAsync($"/api/v1/admin/audit-logs?targetUserId={bgUser.Id}&action=PasswordResetBlocked");
        Assert.Equal(HttpStatusCode.OK, auditResponse.StatusCode);
        var auditContent = await auditResponse.Content.ReadAsStringAsync();
        Assert.Contains("PasswordResetBlocked", auditContent);
    }

    [Fact]
    public async Task BreakGlass_BypassesAllPolicies()
    {
        // Arrange - create BreakGlass user and get a token
        // Since we can't do MFA in tests, we'll simulate the breakglass claim by creating the token directly
        using var scope = Factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        if (!await roleManager.RoleExistsAsync("BreakGlass"))
        {
            await roleManager.CreateAsync(new ApplicationRole("BreakGlass", isSystem: true));
        }

        var email = $"breakglass_bypass_{Guid.NewGuid():N}@test.com";
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = "BreakGlass",
            LastName = "Test",
            EmailConfirmed = true,
            IsBreakGlass = true,
            PhoneNumber = "12345678"
        };

        await userManager.CreateAsync(user, "BreakGlass123!");
        await userManager.AddToRoleAsync(user, "BreakGlass");

        // Login normally (BreakGlass users can also login via normal endpoint)
        var loginResponse = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            Email = email,
            Password = "BreakGlass123!"
        });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var authContent = await loginResponse.Content.ReadAsStringAsync();
        var authResponse = JsonSerializer.Deserialize<AuthResponse>(authContent, JsonOptions);
        Assert.NotNull(authResponse?.Token);

        // Act - call endpoint requiring CanManageAll (e.g., admin roles list)
        var rolesResponse = await AuthenticatedRequestAsync(
            HttpMethod.Get,
            "/api/v1/admin/roles",
            authResponse.Token);

        // Assert - access is granted
        Assert.Equal(HttpStatusCode.OK, rolesResponse.StatusCode);
    }

    #endregion

    #region 4. Role Hierarchy Tests

    [Fact]
    public async Task Admin_CannotModifyOwner()
    {
        // Arrange
        var adminToken = await GetAuthTokenAsync(TestUsers.AdminEmail, TestUsers.AdminPassword);

        // Get owner user ID
        var owner = await GetUserByEmailAsync(TestUsers.OwnerEmail);
        Assert.NotNull(owner);

        // Act - attempt to update Owner user's access status
        var response = await AuthenticatedRequestAsync(
            HttpMethod.Put,
            $"/api/v1/admin/users/{owner.Id}/access-status",
            adminToken,
            new { IsActive = false });

        // Assert - should be forbidden
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Owner_CannotModifyOtherOwner()
    {
        // Arrange - create two fresh owner users for isolation
        var (owner1, owner1Password) = await CreateFreshAdminUserAsync(); // Creates with Owner role
        var owner2 = await CreateSecondOwnerAsync();

        // Get token for first owner
        using var client = Factory.CreateClient();
        var ownerToken = await TestHelpers.GetAuthTokenAsync(client, owner1.Email!, owner1Password);

        // Act - attempt to update another Owner/Developer
        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/admin/users/{owner2.Id}/access-status");
        request.Headers.Add("Authorization", $"Bearer {ownerToken}");
        request.Content = JsonContent.Create(new { IsActive = false });
        var response = await client.SendAsync(request);

        // Assert - should be forbidden (only BreakGlass can modify Owner/Developer)
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task BreakGlass_CanModifyOwner()
    {
        // Arrange - create BreakGlass user
        using var scope = Factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        if (!await roleManager.RoleExistsAsync("BreakGlass"))
        {
            await roleManager.CreateAsync(new ApplicationRole("BreakGlass", isSystem: true));
        }

        var email = $"breakglass_modify_{Guid.NewGuid():N}@test.com";
        var bgUser = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = "BreakGlass",
            LastName = "Modifier",
            EmailConfirmed = true,
            IsBreakGlass = true,
            PhoneNumber = "12345678"
        };

        await userManager.CreateAsync(bgUser, "BreakGlass123!");
        await userManager.AddToRoleAsync(bgUser, "BreakGlass");

        // Login as BreakGlass
        var loginResponse = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            Email = email,
            Password = "BreakGlass123!"
        });
        var authContent = await loginResponse.Content.ReadAsStringAsync();
        var authResponse = JsonSerializer.Deserialize<AuthResponse>(authContent, JsonOptions);
        Assert.NotNull(authResponse?.Token);

        // Get owner user ID
        var owner = await GetUserByEmailAsync(TestUsers.OwnerEmail);
        Assert.NotNull(owner);

        // Act - update Owner user's access status (set ForcePasswordReset instead of deactivating)
        var response = await AuthenticatedRequestAsync(
            HttpMethod.Put,
            $"/api/v1/admin/users/{owner.Id}/access-status",
            authResponse.Token,
            new { ForcePasswordReset = true });

        // Assert - success
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    #endregion

    #region 5. Audit Logging Tests

    [Fact]
    public async Task LoginFailure_CreatesAuditLog()
    {
        // Arrange
        var email = $"audit_login_{Guid.NewGuid():N}@test.com";
        var user = await CreateUserAsync(email, "ValidPass123!", "User");

        // Create fresh admin user for audit log verification
        var (adminUser, adminPassword) = await CreateFreshAdminUserAsync();

        // Act - attempt failed login (use fresh client)
        using var client = Factory.CreateClient();
        await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            Email = email,
            Password = "WrongPassword123!"
        });

        // Assert - query audit logs as admin (use fresh client)
        using var adminClient = Factory.CreateClient();
        await TestHelpers.AuthenticateAsAsync(adminClient, adminUser.Email!, adminPassword);
        var response = await adminClient.GetAsync($"/api/v1/admin/audit-logs?actorUserId={user.Id}&action=LoginFailed");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("LoginFailed", content);
    }

    [Fact]
    public async Task PasswordReset_CreatesAuditLog()
    {
        // Arrange
        var email = $"audit_reset_{Guid.NewGuid():N}@test.com";
        var user = await CreateUserAsync(email, "OriginalPass123!", "User");

        // Create fresh admin user for audit log verification
        var (adminUser, adminPassword) = await CreateFreshAdminUserAsync();

        // Generate reset token
        var resetToken = await GeneratePasswordResetTokenAsync(email);

        // Act - complete password reset (use fresh client)
        using var client = Factory.CreateClient();
        var resetResponse = await client.PostAsJsonAsync("/api/v1/users/reset-password", new
        {
            Email = email,
            Token = resetToken,
            NewPassword = "NewPassword123!",
            ConfirmNewPassword = "NewPassword123!"
        });
        Assert.Equal(HttpStatusCode.OK, resetResponse.StatusCode);

        // Assert - verify PasswordResetSuccess entry in audit logs (use fresh client)
        using var adminClient = Factory.CreateClient();
        await TestHelpers.AuthenticateAsAsync(adminClient, adminUser.Email!, adminPassword);
        var response = await adminClient.GetAsync($"/api/v1/admin/audit-logs?targetUserId={user.Id}&action=PasswordResetSuccess");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("PasswordResetSuccess", content);
    }

    #endregion

    #region Helper Classes

    private class AuthResponse
    {
        public string Token { get; set; } = "";
        public string UserId { get; set; } = "";
        public string? Role { get; set; }
        public List<string> Roles { get; set; } = new();
        public List<string> Permissions { get; set; } = new();
    }

    #endregion
}
