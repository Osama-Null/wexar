using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using OvensHug.Data;

namespace OvensHug.Tests;

public class OrderPricingTests : IntegrationTestBase
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public OrderPricingTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task CreateOrder_TotalIsCalculatedFromSelectedOptions()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);

        int productId;
        int largeOptionId;
        decimal expectedPrice;

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var product = db.Products.First(p => p.InStock && p.Name == "Chocolate Cake");
            productId = product.Id;

            var sizeGroup = db.OptionGroups.First(g => g.ProductId == productId && g.Name == "Size");
            var largeOption = db.Options.First(o => o.OptionGroupId == sizeGroup.Id && o.Name == "Large");
            largeOptionId = largeOption.Id;
            expectedPrice = largeOption.Price;
        }

        var orderRequest = new
        {
            OrderItems = new[]
            {
                new { ProductId = productId, Quantity = 2, SelectedOptionIds = new[] { largeOptionId } }
            },
            ShippingAddress = new
            {
                Governorate = "Kuwait City",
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

        var content = await response.Content.ReadAsStringAsync();
        var order = JsonSerializer.Deserialize<OrderResponse>(content, JsonOptions);

        // Assert - Price should be from options, not product
        Assert.NotNull(order);
        Assert.Equal(expectedPrice * 2, order.Subtotal); // 2 x Large price
        Assert.True(order.DeliveryFee >= 0); // Delivery fee should be non-negative
        Assert.Equal(order.Subtotal + order.DeliveryFee, order.TotalAmount); // Total = Subtotal + DeliveryFee
    }

    [Fact]
    public async Task CreateOrder_WithMultipleItems_CalculatesTotalCorrectly()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);

        int productId;
        int smallOptionId;
        int mediumOptionId;
        decimal smallPrice;
        decimal mediumPrice;

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var product = db.Products.First(p => p.InStock && p.Name == "Chocolate Cake");
            productId = product.Id;

            var sizeGroup = db.OptionGroups.First(g => g.ProductId == productId && g.Name == "Size");
            var smallOption = db.Options.First(o => o.OptionGroupId == sizeGroup.Id && o.Name == "Small");
            var mediumOption = db.Options.First(o => o.OptionGroupId == sizeGroup.Id && o.Name == "Medium");

            smallOptionId = smallOption.Id;
            mediumOptionId = mediumOption.Id;
            smallPrice = smallOption.Price;
            mediumPrice = mediumOption.Price;
        }

        var orderRequest = new
        {
            OrderItems = new[]
            {
                new { ProductId = productId, Quantity = 1, SelectedOptionIds = new[] { smallOptionId } },
                new { ProductId = productId, Quantity = 2, SelectedOptionIds = new[] { mediumOptionId } }
            },
            ShippingAddress = new
            {
                Governorate = "Kuwait City",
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

        var content = await response.Content.ReadAsStringAsync();
        var order = JsonSerializer.Deserialize<OrderResponse>(content, JsonOptions);

        // Assert
        Assert.NotNull(order);
        var expectedSubtotal = (smallPrice * 1) + (mediumPrice * 2);
        Assert.Equal(expectedSubtotal, order.Subtotal);
        Assert.True(order.DeliveryFee >= 0); // Delivery fee should be non-negative
        Assert.Equal(order.Subtotal + order.DeliveryFee, order.TotalAmount); // Total = Subtotal + DeliveryFee
    }

    private class OrderResponse
    {
        public int Id { get; set; }
        public decimal Subtotal { get; set; }
        public decimal DeliveryFee { get; set; }
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = string.Empty;
    }
}
