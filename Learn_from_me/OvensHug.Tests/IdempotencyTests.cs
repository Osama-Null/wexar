using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using OvensHug.Data;

namespace OvensHug.Tests;

public class IdempotencyTests : IntegrationTestBase
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public IdempotencyTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task CreateOrder_WithIdempotencyKey_ReturnsSameOrderOnRetry()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);

        int productId;
        int optionId;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var product = db.Products.First(p => p.InStock);
            productId = product.Id;
            var optionGroup = db.OptionGroups.First(g => g.ProductId == productId);
            var option = db.Options.First(o => o.OptionGroupId == optionGroup.Id);
            optionId = option.Id;
        }

        var idempotencyKey = Guid.NewGuid().ToString();
        var orderRequest = new
        {
            OrderItems = new[]
            {
                new { ProductId = productId, Quantity = 1, SelectedOptionIds = new[] { optionId } }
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

        // Act - First request
        var request1 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders")
        {
            Content = JsonContent.Create(orderRequest)
        };
        request1.Headers.Add("Idempotency-Key", idempotencyKey);
        var response1 = await Client.SendAsync(request1);
        response1.EnsureSuccessStatusCode();
        var content1 = await response1.Content.ReadAsStringAsync();
        var order1 = JsonSerializer.Deserialize<OrderResponse>(content1, JsonOptions);

        // Act - Second request with same key
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);
        var request2 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders")
        {
            Content = JsonContent.Create(orderRequest)
        };
        request2.Headers.Add("Idempotency-Key", idempotencyKey);
        var response2 = await Client.SendAsync(request2);

        // Assert - Should return the same order
        Assert.Equal(HttpStatusCode.OK, response2.StatusCode);
        var content2 = await response2.Content.ReadAsStringAsync();
        var order2 = JsonSerializer.Deserialize<OrderResponse>(content2, JsonOptions);

        Assert.NotNull(order1);
        Assert.NotNull(order2);
        Assert.Equal(order1.Id, order2.Id);
    }

    [Fact]
    public async Task CreateOrder_WithDifferentIdempotencyKeys_CreatesDifferentOrders()
    {
        // Arrange
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);

        int productId;
        int optionId;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var product = db.Products.First(p => p.InStock);
            productId = product.Id;
            var optionGroup = db.OptionGroups.First(g => g.ProductId == productId);
            var option = db.Options.First(o => o.OptionGroupId == optionGroup.Id);
            optionId = option.Id;
        }

        var orderRequest = new
        {
            OrderItems = new[]
            {
                new { ProductId = productId, Quantity = 1, SelectedOptionIds = new[] { optionId } }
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

        // Act - First request
        var request1 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders")
        {
            Content = JsonContent.Create(orderRequest)
        };
        request1.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        var response1 = await Client.SendAsync(request1);
        response1.EnsureSuccessStatusCode();
        var content1 = await response1.Content.ReadAsStringAsync();
        var order1 = JsonSerializer.Deserialize<OrderResponse>(content1, JsonOptions);

        // Act - Second request with different key
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);
        var request2 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders")
        {
            Content = JsonContent.Create(orderRequest)
        };
        request2.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        var response2 = await Client.SendAsync(request2);
        response2.EnsureSuccessStatusCode();
        var content2 = await response2.Content.ReadAsStringAsync();
        var order2 = JsonSerializer.Deserialize<OrderResponse>(content2, JsonOptions);

        // Assert - Should create different orders
        Assert.NotNull(order1);
        Assert.NotNull(order2);
        Assert.NotEqual(order1.Id, order2.Id);
    }

    private class OrderResponse
    {
        public int Id { get; set; }
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = string.Empty;
    }
}
