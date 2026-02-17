using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OvensHug.Tests;

public class AuthorizationTests : IntegrationTestBase
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public AuthorizationTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task GetAllOrders_Anonymous_ReturnsUnauthorized()
    {
        // Act
        TestHelpers.ClearAuth(Client);
        var response = await Client.GetAsync("/api/v1/orders");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetAllOrders_RegularUser_ReturnsForbidden()
    {
        // Arrange - authenticate as regular user
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);

        // Act
        var response = await Client.GetAsync("/api/v1/orders");

        // Assert - User role doesn't have CanManageOrders
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetAllOrders_Employee_ReturnsOk()
    {
        // Arrange - authenticate as employee
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.EmployeeEmail, TestUsers.EmployeePassword);

        // Act
        var response = await Client.GetAsync("/api/v1/orders");

        // Assert - Employee has CanManageOrders
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CreateProduct_Anonymous_ReturnsUnauthorized()
    {
        // Arrange
        TestHelpers.ClearAuth(Client);
        var productData = new { Name = "Test Product", InStock = true };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/products", productData);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateProduct_RegularUser_ReturnsForbidden()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);
        var productData = new { Name = "Test Product", InStock = true };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/products", productData);

        // Assert - User doesn't have CanManageCatalog
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreateProduct_Employee_ReturnsCreated()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.EmployeeEmail, TestUsers.EmployeePassword);
        var productData = new
        {
            Name = "New Test Product",
            Description = "A test",
            InStock = true,
            OptionGroup = new
            {
                Name = "Size",
                IsRequired = true,
                Options = new[]
                {
                    new { Name = "Small", Price = 5.000m }
                }
            }
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/products", productData);

        // Assert - Employee has CanManageCatalog
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task DeliveryAssignments_DeliveryAgent_CanAccessOwn()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.DeliveryEmail, TestUsers.DeliveryPassword);

        // Act
        var response = await Client.GetAsync("/api/v1/deliveries/my-assignments");

        // Assert - DeliveryAgent has CanDeliverAssignedOrders
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task DeliveryAssignments_RegularUser_ReturnsForbidden()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);

        // Act
        var response = await Client.GetAsync("/api/v1/deliveries/my-assignments");

        // Assert - User doesn't have CanDeliverAssignedOrders
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetAllOrders_DeliveryAgent_ReturnsForbidden()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.DeliveryEmail, TestUsers.DeliveryPassword);

        // Act
        var response = await Client.GetAsync("/api/v1/orders");

        // Assert - DeliveryAgent doesn't have CanManageOrders
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    #region Auth Permissions Tests

    [Fact]
    public async Task Login_ReturnsUserPermissions()
    {
        // Act - login as owner
        var loginResponse = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            Email = TestUsers.OwnerEmail,
            Password = TestUsers.OwnerPassword
        });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var content = await loginResponse.Content.ReadAsStringAsync();
        var authResponse = JsonSerializer.Deserialize<AuthResponseData>(content, JsonOptions);

        Assert.NotNull(authResponse);
        Assert.NotEmpty(authResponse.Permissions);
        Assert.Contains("CanManageAll", authResponse.Permissions);
        Assert.Contains("CanManageOrders", authResponse.Permissions);
        Assert.NotEmpty(authResponse.Roles);
        Assert.Contains("Owner", authResponse.Roles);
    }

    [Fact]
    public async Task Login_RegularUser_ReturnsLimitedPermissions()
    {
        // Act - login as regular user
        var loginResponse = await Client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            Email = TestUsers.UserEmail,
            Password = TestUsers.UserPassword
        });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var content = await loginResponse.Content.ReadAsStringAsync();
        var authResponse = JsonSerializer.Deserialize<AuthResponseData>(content, JsonOptions);

        Assert.NotNull(authResponse);
        Assert.Contains("CanManageSelf", authResponse.Permissions);
        Assert.DoesNotContain("CanManageAll", authResponse.Permissions);
        Assert.DoesNotContain("CanManageOrders", authResponse.Permissions);
    }

    [Fact]
    public async Task GetCurrentUser_ReturnsUserInfo()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        // Act
        var response = await Client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        var user = JsonSerializer.Deserialize<CurrentUserData>(content, JsonOptions);

        Assert.NotNull(user);
        Assert.Equal(TestUsers.OwnerEmail, user.Email);
        Assert.NotEmpty(user.Permissions);
        Assert.NotEmpty(user.Roles);
        Assert.Contains("Owner", user.Roles);
    }

    [Fact]
    public async Task GetCurrentUser_Anonymous_ReturnsUnauthorized()
    {
        // Arrange
        TestHelpers.ClearAuth(Client);

        // Act
        var response = await Client.GetAsync("/api/v1/auth/me");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetAllPermissions_Admin_ReturnsPermissionList()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        // Act
        var response = await Client.GetAsync("/api/v1/admin/permissions");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.NotNull(content);
        
        // Should be an array with permissions
        Assert.Equal(JsonValueKind.Array, content.RootElement.ValueKind);
        Assert.True(content.RootElement.GetArrayLength() > 0);
        
        var firstPerm = content.RootElement[0];
        Assert.True(firstPerm.TryGetProperty("name", out _));
        Assert.True(firstPerm.TryGetProperty("description", out _));
    }

    [Fact]
    public async Task GetAllRoles_Admin_ReturnsRoleList()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        // Act
        var response = await Client.GetAsync("/api/v1/admin/roles");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.NotNull(content);
        
        Assert.Equal(JsonValueKind.Array, content.RootElement.ValueKind);
        Assert.True(content.RootElement.GetArrayLength() > 0);
        
        var firstRole = content.RootElement[0];
        Assert.True(firstRole.TryGetProperty("name", out _));
        Assert.True(firstRole.TryGetProperty("permissions", out _));
    }

    #endregion

    private class AuthResponseData
    {
        public string Token { get; set; } = "";
        public string UserId { get; set; } = "";
        public string? Role { get; set; }
        public List<string> Roles { get; set; } = new();
        public List<string> Permissions { get; set; } = new();
    }

    private class CurrentUserData
    {
        public string UserId { get; set; } = "";
        public string Email { get; set; } = "";
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public List<string> Roles { get; set; } = new();
        public List<string> Permissions { get; set; } = new();
    }
}
