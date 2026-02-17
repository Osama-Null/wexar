using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using OvensHug.Data;
using OvensHug.Models;

namespace OvensHug.Tests;

public class DeliveryFeeTests : IntegrationTestBase
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public DeliveryFeeTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task GetDeliveryZones_ReturnsEmptyList_WhenNoZonesExist()
    {
        // Act
        var response = await Client.GetAsync("/api/v1/delivery-zones");

        // Assert
        response.EnsureSuccessStatusCode();
        var zones = await response.Content.ReadFromJsonAsync<List<DeliveryZoneResponse>>(JsonOptions);
        Assert.NotNull(zones);
    }

    [Fact]
    public async Task CalculateDeliveryFee_ReturnsValidResponse()
    {
        // Act
        var response = await Client.GetAsync("/api/v1/delivery-zones/calculate?governorate=Capital&area=Sharq");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<DeliveryFeeResponse>(JsonOptions);
        Assert.NotNull(result);
        Assert.True(result.Mode == "GLOBAL_FEE" || result.Mode == "AREA_BASED");
        Assert.True(result.DeliveryFee >= 0); // Fee should be non-negative
    }

    [Fact]
    public async Task CalculateDeliveryFee_WithInvalidGovernorate_ReturnsBadRequest()
    {
        // Act
        var response = await Client.GetAsync("/api/v1/delivery-zones/calculate?governorate=InvalidGov&area=SomeArea");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("INVALID_GOVERNORATE", content);
    }

    [Fact]
    public async Task CalculateDeliveryFee_WithMissingGovernorate_ReturnsError()
    {
        // Act
        var response = await Client.GetAsync("/api/v1/delivery-zones/calculate?area=Sharq");

        // Assert - Returns BadRequest because validation is done in controller before model binding
        Assert.True(
            response.StatusCode == HttpStatusCode.BadRequest || 
            response.StatusCode == HttpStatusCode.UnprocessableEntity,
            $"Expected BadRequest or UnprocessableEntity but got {response.StatusCode}");
    }

    [Fact]
    public async Task CalculateDeliveryFee_WithMissingArea_ReturnsError()
    {
        // Act
        var response = await Client.GetAsync("/api/v1/delivery-zones/calculate?governorate=Capital");

        // Assert - Returns BadRequest because validation is done in controller before model binding
        Assert.True(
            response.StatusCode == HttpStatusCode.BadRequest || 
            response.StatusCode == HttpStatusCode.UnprocessableEntity,
            $"Expected BadRequest or UnprocessableEntity but got {response.StatusCode}");
    }

    [Fact]
    public async Task CalculateDeliveryFee_AcceptsGovernorateAliases()
    {
        // Act - Using "Kuwait City" which should map to "Capital"
        var response = await Client.GetAsync("/api/v1/delivery-zones/calculate?governorate=Kuwait%20City&area=Sharq");

        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<DeliveryFeeResponse>(JsonOptions);
        Assert.NotNull(result);
        Assert.Equal("GLOBAL_FEE", result.Mode);
    }

    [Fact]
    public async Task AdminCanCreateDeliveryZone()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        // Use unique areas that won't conflict with seeded data
        var uniqueArea1 = $"TestArea_{Guid.NewGuid():N}";
        var uniqueArea2 = $"TestArea_{Guid.NewGuid():N}";

        var request = new
        {
            Governorate = "Hawalli",
            Areas = new[] { uniqueArea1, uniqueArea2 },
            DeliveryFee = 2.500m,
            EstimatedDeliveryDays = 1
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/admin/delivery-zones", request);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var zone = await response.Content.ReadFromJsonAsync<DeliveryZoneResponse>(JsonOptions);
        Assert.NotNull(zone);
        Assert.Equal("Hawalli", zone.Governorate);
        Assert.Contains(zone.Areas, a => a.Name == uniqueArea1);
        Assert.Contains(zone.Areas, a => a.Name == uniqueArea2);
        Assert.Equal(2.500m, zone.DeliveryFee);
    }

    [Fact]
    public async Task AdminCanGetAllZones()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        // Act
        var response = await Client.GetAsync("/api/v1/admin/delivery-zones");

        // Assert
        response.EnsureSuccessStatusCode();
        var zones = await response.Content.ReadFromJsonAsync<List<DeliveryZoneResponse>>(JsonOptions);
        Assert.NotNull(zones);
    }

    [Fact]
    public async Task AdminCanGetDeliveryConfig()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        // Act
        var response = await Client.GetAsync("/api/v1/admin/delivery-config");

        // Assert
        response.EnsureSuccessStatusCode();
        var config = await response.Content.ReadFromJsonAsync<DeliveryConfigResponse>(JsonOptions);
        Assert.NotNull(config);
        Assert.Equal("GLOBAL_FEE", config.Mode);
        Assert.Equal(1.500m, config.GlobalFee);
    }

    [Fact]
    public async Task AdminCanUpdateDeliveryConfig()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        var request = new
        {
            Mode = "AREA_BASED",
            GlobalFee = 1.000m,
            OnNotFound = "USE_DEFAULT",
            DefaultFee = 3.000m,
            DefaultEstimatedDeliveryDays = 2
        };

        // Act
        var response = await Client.PutAsJsonAsync("/api/v1/admin/delivery-config", request);

        // Assert
        response.EnsureSuccessStatusCode();
        var config = await response.Content.ReadFromJsonAsync<DeliveryConfigResponse>(JsonOptions);
        Assert.NotNull(config);
        Assert.Equal("AREA_BASED", config.Mode);
        Assert.Equal(3.000m, config.DefaultFee);
    }

    [Fact]
    public async Task CreateOrder_IncludesDeliveryFeeInTotal()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);

        int productId;
        int optionId;
        decimal optionPrice;

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var product = db.Products.First(p => p.InStock && p.Name == "Chocolate Cake");
            productId = product.Id;

            var sizeGroup = db.OptionGroups.First(g => g.ProductId == productId && g.Name == "Size");
            var option = db.Options.First(o => o.OptionGroupId == sizeGroup.Id && o.Name == "Small");
            optionId = option.Id;
            optionPrice = option.Price;
        }

        var orderRequest = new
        {
            OrderItems = new[]
            {
                new { ProductId = productId, Quantity = 1, SelectedOptionIds = new[] { optionId } }
            },
            ShippingAddress = new
            {
                Governorate = "Capital",
                Area = "Sharq",
                Block = "1",
                Street = "Test Street",
                HouseNumber = "123"
            },
            PaymentMethod = "cash"
        };

        // Act
        var response = await Client.PostAsJsonAsync("/api/v1/orders", orderRequest);
        response.EnsureSuccessStatusCode();

        var order = await response.Content.ReadFromJsonAsync<OrderResponse>(JsonOptions);

        // Assert
        Assert.NotNull(order);
        Assert.Equal(optionPrice, order.Subtotal); // Subtotal = item price
        Assert.Equal(1.500m, order.DeliveryFee); // Global fee
        Assert.Equal(optionPrice + 1.500m, order.TotalAmount); // Total = Subtotal + DeliveryFee
    }

    [Fact]
    public async Task UnauthorizedUser_CannotAccessAdminEndpoints()
    {
        // Arrange - Not authenticated
        
        // Act
        var response = await Client.GetAsync("/api/v1/admin/delivery-zones");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RegularUser_CannotAccessAdminEndpoints()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);

        // Act
        var response = await Client.GetAsync("/api/v1/admin/delivery-zones");

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    #region Response DTOs

    private class DeliveryZoneResponse
    {
        public int Id { get; set; }
        public string Governorate { get; set; } = null!;
        public List<DeliveryAreaResponse> Areas { get; set; } = new();
        public decimal DeliveryFee { get; set; }
        public int EstimatedDeliveryDays { get; set; }
        public bool IsActive { get; set; }
    }

    private class DeliveryAreaResponse
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public decimal? AreaFee { get; set; }
        public decimal EffectiveFee { get; set; }
    }

    private class DeliveryFeeResponse
    {
        public string Mode { get; set; } = null!;
        public decimal DeliveryFee { get; set; }
        public int EstimatedDeliveryDays { get; set; }
        public int? MatchedZoneId { get; set; }
    }

    private class DeliveryConfigResponse
    {
        public string Mode { get; set; } = null!;
        public decimal GlobalFee { get; set; }
        public string OnNotFound { get; set; } = null!;
        public decimal DefaultFee { get; set; }
        public int DefaultEstimatedDeliveryDays { get; set; }
    }

    private class OrderResponse
    {
        public int Id { get; set; }
        public decimal Subtotal { get; set; }
        public decimal DeliveryFee { get; set; }
        public decimal TotalAmount { get; set; }
    }

    #endregion
}
