using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using OvensHug.Data;
using OvensHug.Models;
using OvensHug.Services;

namespace OvensHug.Tests;

public class PaymentCallbackTests : IClassFixture<PaymentTestFactory>, IAsyncLifetime
{
    private readonly PaymentTestFactory _factory;
    protected HttpClient Client { get; private set; } = null!;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public PaymentCallbackTests(PaymentTestFactory factory)
    {
        _factory = factory;
    }

    public async Task InitializeAsync()
    {
        Client = _factory.CreateClient();
        await _factory.SeedDatabaseAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Callback_WithValidToken_ProcessesPayment()
    {
        // Arrange - Create an order with online payment
        var (orderId, callbackToken, totalAmount) = await CreateOnlinePaymentOrderAsync();
        var trackId = $"TXN-{Guid.NewGuid():N}";

        // Configure mock to return valid payment status
        _factory.MockPaymentStatus = new PaymentStatusResult
        {
            IsPaid = true,
            TrackId = trackId,
            OrderReference = orderId.ToString(),
            Amount = totalAmount,
            Currency = "KWD",
            Result = "CAPTURED"
        };

        // Act
        var response = await Client.GetAsync(
            $"/api/v1/payments/callback?orderId={orderId}&trackId={trackId}&state={callbackToken}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("Payment processed successfully", content);

        // Verify order is now paid
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var order = await db.Orders.FindAsync(orderId);
        Assert.NotNull(order);
        Assert.True(order.IsPaid);
        Assert.Equal(OrderStatus.Processing, order.Status);
    }

    [Fact]
    public async Task Callback_WithInvalidToken_ReturnsBadRequest()
    {
        // Arrange
        var (orderId, _, totalAmount) = await CreateOnlinePaymentOrderAsync();
        var trackId = $"TXN-{Guid.NewGuid():N}";

        // Act - Use wrong callback token
        var response = await Client.GetAsync(
            $"/api/v1/payments/callback?orderId={orderId}&trackId={trackId}&state=wrong-token");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("Invalid callback token", content);
    }

    [Fact]
    public async Task Callback_WithMissingToken_ReturnsBadRequest()
    {
        // Arrange
        var (orderId, _, _) = await CreateOnlinePaymentOrderAsync();
        var trackId = $"TXN-{Guid.NewGuid():N}";

        // Act - Missing state parameter
        var response = await Client.GetAsync(
            $"/api/v1/payments/callback?orderId={orderId}&trackId={trackId}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Callback_WithAmountMismatch_ReturnsBadRequest()
    {
        // Arrange
        var (orderId, callbackToken, _) = await CreateOnlinePaymentOrderAsync();
        var trackId = $"TXN-{Guid.NewGuid():N}";

        // Configure mock to return mismatched amount
        _factory.MockPaymentStatus = new PaymentStatusResult
        {
            IsPaid = true,
            TrackId = trackId,
            OrderReference = orderId.ToString(),
            Amount = 999.999m, // Wrong amount
            Currency = "KWD",
            Result = "CAPTURED"
        };

        // Act
        var response = await Client.GetAsync(
            $"/api/v1/payments/callback?orderId={orderId}&trackId={trackId}&state={callbackToken}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("Payment amount mismatch", content);
    }

    [Fact]
    public async Task Callback_WithOrderReferenceMismatch_ReturnsBadRequest()
    {
        // Arrange
        var (orderId, callbackToken, totalAmount) = await CreateOnlinePaymentOrderAsync();
        var trackId = $"TXN-{Guid.NewGuid():N}";

        // Configure mock to return mismatched order reference
        _factory.MockPaymentStatus = new PaymentStatusResult
        {
            IsPaid = true,
            TrackId = trackId,
            OrderReference = "99999", // Wrong order reference
            Amount = totalAmount,
            Currency = "KWD",
            Result = "CAPTURED"
        };

        // Act
        var response = await Client.GetAsync(
            $"/api/v1/payments/callback?orderId={orderId}&trackId={trackId}&state={callbackToken}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("Transaction does not belong to this order", content);
    }

    [Fact]
    public async Task Callback_WithInvalidCurrency_ReturnsBadRequest()
    {
        // Arrange
        var (orderId, callbackToken, totalAmount) = await CreateOnlinePaymentOrderAsync();
        var trackId = $"TXN-{Guid.NewGuid():N}";

        // Configure mock to return wrong currency
        _factory.MockPaymentStatus = new PaymentStatusResult
        {
            IsPaid = true,
            TrackId = trackId,
            OrderReference = orderId.ToString(),
            Amount = totalAmount,
            Currency = "USD", // Wrong currency
            Result = "CAPTURED"
        };

        // Act
        var response = await Client.GetAsync(
            $"/api/v1/payments/callback?orderId={orderId}&trackId={trackId}&state={callbackToken}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("Invalid payment currency", content);
    }

    [Fact]
    public async Task Callback_WithUnpaidStatus_ReturnsBadRequest()
    {
        // Arrange
        var (orderId, callbackToken, totalAmount) = await CreateOnlinePaymentOrderAsync();
        var trackId = $"TXN-{Guid.NewGuid():N}";

        // Configure mock to return unpaid status
        _factory.MockPaymentStatus = new PaymentStatusResult
        {
            IsPaid = false,
            TrackId = trackId,
            OrderReference = orderId.ToString(),
            Amount = totalAmount,
            Currency = "KWD",
            Result = "PENDING"
        };

        // Act
        var response = await Client.GetAsync(
            $"/api/v1/payments/callback?orderId={orderId}&trackId={trackId}&state={callbackToken}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("Payment validation failed", content);
    }

    [Fact]
    public async Task Callback_ReplayAttack_WithSameTransaction_ReturnsBadRequest()
    {
        // Arrange - Create two orders
        var (orderId1, callbackToken1, totalAmount1) = await CreateOnlinePaymentOrderAsync();
        var (orderId2, callbackToken2, totalAmount2) = await CreateOnlinePaymentOrderAsync();
        var trackId = $"TXN-{Guid.NewGuid():N}";

        // First callback - process payment for order 1
        _factory.MockPaymentStatus = new PaymentStatusResult
        {
            IsPaid = true,
            TrackId = trackId,
            OrderReference = orderId1.ToString(),
            Amount = totalAmount1,
            Currency = "KWD",
            Result = "CAPTURED"
        };

        var response1 = await Client.GetAsync(
            $"/api/v1/payments/callback?orderId={orderId1}&trackId={trackId}&state={callbackToken1}");
        Assert.Equal(HttpStatusCode.OK, response1.StatusCode);

        // Act - Try to reuse transaction for order 2 (replay attack)
        _factory.MockPaymentStatus = new PaymentStatusResult
        {
            IsPaid = true,
            TrackId = trackId,
            OrderReference = orderId2.ToString(),
            Amount = totalAmount2,
            Currency = "KWD",
            Result = "CAPTURED"
        };

        var response2 = await Client.GetAsync(
            $"/api/v1/payments/callback?orderId={orderId2}&trackId={trackId}&state={callbackToken2}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response2.StatusCode);
        var content = await response2.Content.ReadAsStringAsync();
        Assert.Contains("Transaction already used for another order", content);
    }

    [Fact]
    public async Task Callback_IdempotentReplay_SameOrder_ReturnsOk()
    {
        // Arrange
        var (orderId, callbackToken, totalAmount) = await CreateOnlinePaymentOrderAsync();
        var trackId = $"TXN-{Guid.NewGuid():N}";

        _factory.MockPaymentStatus = new PaymentStatusResult
        {
            IsPaid = true,
            TrackId = trackId,
            OrderReference = orderId.ToString(),
            Amount = totalAmount,
            Currency = "KWD",
            Result = "CAPTURED"
        };

        // First callback
        var response1 = await Client.GetAsync(
            $"/api/v1/payments/callback?orderId={orderId}&trackId={trackId}&state={callbackToken}");
        Assert.Equal(HttpStatusCode.OK, response1.StatusCode);

        // Act - Same callback again (idempotent)
        var response2 = await Client.GetAsync(
            $"/api/v1/payments/callback?orderId={orderId}&trackId={trackId}&state={callbackToken}");

        // Assert - Should still succeed (idempotent)
        Assert.Equal(HttpStatusCode.OK, response2.StatusCode);
        var content = await response2.Content.ReadAsStringAsync();
        Assert.Contains("already", content.ToLower());
    }

    [Fact]
    public async Task Callback_NonExistentOrder_ReturnsNotFound()
    {
        // Act
        var response = await Client.GetAsync(
            "/api/v1/payments/callback?orderId=99999&trackId=TXN-123&state=token");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<(int orderId, string callbackToken, decimal totalAmount)> CreateOnlinePaymentOrderAsync()
    {
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);

        int productId;
        int optionId;
        decimal optionPrice;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var product = db.Products.First(p => p.InStock);
            productId = product.Id;
            var optionGroup = db.OptionGroups.First(g => g.ProductId == productId);
            var option = db.Options.First(o => o.OptionGroupId == optionGroup.Id);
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
                Governorate = "Kuwait City",
                Area = "Sharq",
                Block = "1",
                Street = "Test Street",
                HouseNumber = "123"
            },
            PaymentMethod = "online"
        };

        var response = await Client.PostAsJsonAsync("/api/v1/orders", orderRequest);
        response.EnsureSuccessStatusCode();
        var content = await response.Content.ReadAsStringAsync();
        var order = JsonSerializer.Deserialize<OrderResponse>(content, JsonOptions);

        // Set callback token directly (normally this is done via /payments/initiate)
        var callbackToken = Guid.NewGuid().ToString("N");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var dbOrder = await db.Orders.FindAsync(order!.Id);
            dbOrder!.CallbackToken = callbackToken;
            await db.SaveChangesAsync();
        }

        return (order!.Id, callbackToken, order.TotalAmount);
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
