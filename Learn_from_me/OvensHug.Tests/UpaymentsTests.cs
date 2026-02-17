using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using OvensHug.Data;
using OvensHug.DTOs.RequestDTOs;
using OvensHug.Models;
using OvensHug.Services;

namespace OvensHug.Tests;

public class UpaymentsTests : IClassFixture<UpaymentsTestFactory>, IAsyncLifetime
{
    private readonly UpaymentsTestFactory _factory;
    protected HttpClient Client { get; private set; } = null!;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public UpaymentsTests(UpaymentsTestFactory factory)
    {
        _factory = factory;
    }

    public async Task InitializeAsync()
    {
        Client = _factory.CreateClient();
        await _factory.SeedDatabaseAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    #region Webhook Idempotency Tests

    [Fact]
    public async Task Webhook_SameTrackIdTwice_SecondCallDoesNotCreateDuplicate()
    {
        var (orderId, trackId, totalAmount) = await CreatePaidOrderSetupAsync();
        
        var webhookPayload = new UpaymentsWebhookDTO
        {
            Result = "CAPTURED",
            TrackId = trackId,
            RequestedOrderId = orderId.ToString(),
            TotalPrice = totalAmount.ToString("F3"),
            CurrencyType = "KWD"
        };

        var response1 = await Client.PostAsJsonAsync("/api/v1/payments/webhook", webhookPayload);
        Assert.Equal(HttpStatusCode.OK, response1.StatusCode);

        var response2 = await Client.PostAsJsonAsync("/api/v1/payments/webhook", webhookPayload);
        Assert.Equal(HttpStatusCode.OK, response2.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var webhookEvents = db.WebhookEvents.Where(w => w.TrackId == trackId).ToList();
        Assert.Single(webhookEvents);
    }

    #endregion

    #region Webhook Amount Validation Tests

    [Fact]
    public async Task Webhook_AmountMismatch_DoesNotMarkOrderAsPaid()
    {
        var (orderId, trackId, _) = await CreatePaidOrderSetupAsync();

        var webhookPayload = new UpaymentsWebhookDTO
        {
            Result = "CAPTURED",
            TrackId = trackId,
            RequestedOrderId = orderId.ToString(),
            TotalPrice = "15.000",
            CurrencyType = "KWD"
        };

        var response = await Client.PostAsJsonAsync("/api/v1/payments/webhook", webhookPayload);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var order = await db.Orders.FindAsync(orderId);
        Assert.NotNull(order);
        Assert.False(order.IsPaid);

        var webhookEvent = db.WebhookEvents.FirstOrDefault(w => w.TrackId == trackId);
        Assert.NotNull(webhookEvent);
        Assert.Contains("Amount mismatch", webhookEvent.ProcessingError);
    }

    #endregion

    #region Webhook Order Not Found Tests

    [Fact]
    public async Task Webhook_NonExistentOrder_ReturnsOkWithError()
    {
        var trackId = $"TXN-{Guid.NewGuid():N}";
        var webhookPayload = new UpaymentsWebhookDTO
        {
            Result = "CAPTURED",
            TrackId = trackId,
            RequestedOrderId = "99999",
            TotalPrice = "10.000",
            CurrencyType = "KWD"
        };

        var response = await Client.PostAsJsonAsync("/api/v1/payments/webhook", webhookPayload);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var webhookEvent = db.WebhookEvents.FirstOrDefault(w => w.TrackId == trackId);
        Assert.NotNull(webhookEvent);
        Assert.Contains("not found", webhookEvent.ProcessingError);
    }

    #endregion

    #region Webhook Success Flow Tests

    [Fact]
    public async Task Webhook_CapturedResult_MarksOrderAsPaidAndProcessing()
    {
        var (orderId, trackId, totalAmount) = await CreatePaidOrderSetupAsync();

        var webhookPayload = new UpaymentsWebhookDTO
        {
            Result = "CAPTURED",
            TrackId = trackId,
            RequestedOrderId = orderId.ToString(),
            TotalPrice = totalAmount.ToString("F3"),
            CurrencyType = "KWD"
        };

        var response = await Client.PostAsJsonAsync("/api/v1/payments/webhook", webhookPayload);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var order = await db.Orders.FindAsync(orderId);
        Assert.NotNull(order);
        Assert.True(order.IsPaid);
        Assert.Equal(OrderStatus.Processing, order.Status);

        var payment = db.Payments.FirstOrDefault(p => p.OrderId == orderId);
        Assert.NotNull(payment);
        Assert.Equal(trackId, payment.TransactionId);
        Assert.Equal("Captured", payment.Status);
    }

    #endregion

    #region Refund Validation Tests

    [Fact]
    public async Task Refund_CustomAmountExceedsAvailable_ReturnsBadRequest()
    {
        var (orderId, _, totalAmount) = await CreatePaidAndProcessedOrderAsync();
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        // CustomRefund with amount exceeding total
        var refundRequest = new { RefundType = "CustomRefund", CustomAmount = totalAmount + 5.000m, Reason = "Test refund" };
        var response = await Client.PostAsJsonAsync($"/api/v1/admin/orders/{orderId}/refund", refundRequest);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("exceeds", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Refund_OnUnpaidOrder_ReturnsBadRequest()
    {
        var (orderId, _, _) = await CreateOnlinePaymentOrderAsync();
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        var refundRequest = new { RefundType = "ProductRefund", Reason = "Test refund" };
        var response = await Client.PostAsJsonAsync($"/api/v1/admin/orders/{orderId}/refund", refundRequest);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("not been paid", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Refund_MultiplePartialRefunds_ReducesAvailableBalance()
    {
        var (orderId, _, totalAmount) = await CreatePaidAndProcessedOrderAsync();
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        // Get order to calculate subtotal
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var order = await db.Orders.FindAsync(orderId);
        Assert.NotNull(order);
        var subtotal = order.Subtotal;

        // First custom refund: 1/3 of subtotal
        var firstRefundAmount = Math.Round(subtotal / 3, 3);
        var firstRefund = new { RefundType = "CustomRefund", CustomAmount = firstRefundAmount, Reason = "First partial refund" };
        var response1 = await Client.PostAsJsonAsync($"/api/v1/admin/orders/{orderId}/refund", firstRefund);
        Assert.Equal(HttpStatusCode.OK, response1.StatusCode);

        // Second custom refund: another 1/3 of subtotal
        var secondRefund = new { RefundType = "CustomRefund", CustomAmount = firstRefundAmount, Reason = "Second partial refund" };
        var response2 = await Client.PostAsJsonAsync($"/api/v1/admin/orders/{orderId}/refund", secondRefund);
        Assert.Equal(HttpStatusCode.OK, response2.StatusCode);

        // Try excessive refund - should fail
        var remainingSubtotal = subtotal - (firstRefundAmount * 2);
        var excessiveRefund = new { RefundType = "CustomRefund", CustomAmount = totalAmount, Reason = "Excessive refund" };
        var response3 = await Client.PostAsJsonAsync($"/api/v1/admin/orders/{orderId}/refund", excessiveRefund);
        Assert.Equal(HttpStatusCode.BadRequest, response3.StatusCode);

        // Final refund for remaining amount
        var finalRefund = new { RefundType = "CustomRefund", CustomAmount = remainingSubtotal + order.DeliveryFee, Reason = "Final refund" };
        var response4 = await Client.PostAsJsonAsync($"/api/v1/admin/orders/{orderId}/refund", finalRefund);
        Assert.Equal(HttpStatusCode.OK, response4.StatusCode);
    }

    [Fact]
    public async Task Refund_ProductRefund_RefundsSubtotalOnly()
    {
        var (orderId, _, totalAmount) = await CreatePaidAndProcessedOrderAsync();
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        // Get order to verify subtotal
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var order = await db.Orders.FindAsync(orderId);
        Assert.NotNull(order);

        var refundRequest = new { RefundType = "ProductRefund", Reason = "Product quality issue" };
        var response = await Client.PostAsJsonAsync($"/api/v1/admin/orders/{orderId}/refund", refundRequest);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.NotNull(content);
        var amount = content.RootElement.GetProperty("amount").GetDecimal();
        var subtotalRefunded = content.RootElement.GetProperty("subtotalRefunded").GetDecimal();
        var deliveryFeeRefunded = content.RootElement.GetProperty("deliveryFeeRefunded").GetDecimal();
        var refundType = content.RootElement.GetProperty("refundType").GetString();

        Assert.Equal("ProductRefund", refundType);
        Assert.Equal(order.Subtotal, subtotalRefunded);
        Assert.Equal(0m, deliveryFeeRefunded);
        Assert.Equal(order.Subtotal, amount);
    }

    [Fact]
    public async Task Refund_FullRefund_RefundsTotalAmount()
    {
        var (orderId, _, totalAmount) = await CreatePaidAndProcessedOrderAsync();
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var order = await db.Orders.FindAsync(orderId);
        Assert.NotNull(order);

        var refundRequest = new { RefundType = "FullRefund", Reason = "Customer cancelled" };
        var response = await Client.PostAsJsonAsync($"/api/v1/admin/orders/{orderId}/refund", refundRequest);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.NotNull(content);
        var amount = content.RootElement.GetProperty("amount").GetDecimal();
        var subtotalRefunded = content.RootElement.GetProperty("subtotalRefunded").GetDecimal();
        var deliveryFeeRefunded = content.RootElement.GetProperty("deliveryFeeRefunded").GetDecimal();

        Assert.Equal(order.Subtotal, subtotalRefunded);
        Assert.Equal(order.DeliveryFee, deliveryFeeRefunded);
        Assert.Equal(order.TotalAmount, amount);
    }

    [Fact]
    public async Task Refund_FullRefundOnDeliveredOrder_ReturnsBadRequest()
    {
        var (orderId, _, _) = await CreatePaidAndProcessedOrderAsync();
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        // Update order status to Delivered
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var order = await db.Orders.FindAsync(orderId);
        Assert.NotNull(order);
        order.Status = OrderStatus.Delivered;
        await db.SaveChangesAsync();

        var refundRequest = new { RefundType = "FullRefund", Reason = "Customer complaint" };
        var response = await Client.PostAsJsonAsync($"/api/v1/admin/orders/{orderId}/refund", refundRequest);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("delivered", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Refund_ProductRefundOnDeliveredOrder_Succeeds()
    {
        var (orderId, _, _) = await CreatePaidAndProcessedOrderAsync();
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        // Update order status to Delivered
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var order = await db.Orders.FindAsync(orderId);
        Assert.NotNull(order);
        order.Status = OrderStatus.Delivered;
        await db.SaveChangesAsync();

        // ProductRefund should still work for delivered orders
        var refundRequest = new { RefundType = "ProductRefund", Reason = "Product quality issue" };
        var response = await Client.PostAsJsonAsync($"/api/v1/admin/orders/{orderId}/refund", refundRequest);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Refund_CustomRefundRequiresOwnerPermission()
    {
        var (orderId, _, _) = await CreatePaidAndProcessedOrderAsync();
        // Login as Admin (no CanCustomRefund permission)
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.AdminEmail, TestUsers.AdminPassword);

        var refundRequest = new { RefundType = "CustomRefund", CustomAmount = 5.000m, Reason = "Custom refund" };
        var response = await Client.PostAsJsonAsync($"/api/v1/admin/orders/{orderId}/refund", refundRequest);

        // Should get 403 Forbidden
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Refund_CustomRefundWithOwnerPermission_Succeeds()
    {
        var (orderId, _, _) = await CreatePaidAndProcessedOrderAsync();
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        var refundRequest = new { RefundType = "CustomRefund", CustomAmount = 5.000m, Reason = "Custom refund" };
        var response = await Client.PostAsJsonAsync($"/api/v1/admin/orders/{orderId}/refund", refundRequest);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.NotNull(content);
        var amount = content.RootElement.GetProperty("amount").GetDecimal();
        Assert.Equal(5.000m, amount);
    }

    [Fact]
    public async Task Refund_CustomRefundOnDeliveredOrder_CapsToSubtotal()
    {
        var (orderId, _, _) = await CreatePaidAndProcessedOrderAsync();
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        // Update order status to Delivered
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var order = await db.Orders.FindAsync(orderId);
        Assert.NotNull(order);
        order.Status = OrderStatus.Delivered;
        await db.SaveChangesAsync();

        // Try to refund more than subtotal on delivered order (should fail)
        var excessiveAmount = order.Subtotal + 1.000m;
        var refundRequest = new { RefundType = "CustomRefund", CustomAmount = excessiveAmount, Reason = "Custom refund" };
        var response = await Client.PostAsJsonAsync($"/api/v1/admin/orders/{orderId}/refund", refundRequest);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("remaining subtotal", content, StringComparison.OrdinalIgnoreCase);
    }

    #endregion

    #region Payment Initiation Tests

    [Fact]
    public async Task Initiate_OnAlreadyPaidOrder_ReturnsBadRequest()
    {
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);
        var (orderId, _, _) = await CreatePaidAndProcessedOrderAsync();

        var response = await Client.PostAsync($"/api/v1/payments/initiate/{orderId}", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("already been paid", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Initiate_OnCashOrder_ReturnsBadRequest()
    {
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);
        var orderId = await CreateCashOrderAsync();

        var response = await Client.PostAsync($"/api/v1/payments/initiate/{orderId}", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("online payment orders", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Initiate_WhenOnlinePaymentDisabled_ReturnsBadRequest()
    {
        await DisableOnlinePaymentsAsync();
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);
        var (orderId, _, _) = await CreateOnlinePaymentOrderAsync();

        var response = await Client.PostAsync($"/api/v1/payments/initiate/{orderId}", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("unavailable", content, StringComparison.OrdinalIgnoreCase);

        await EnableOnlinePaymentsAsync();
    }

    #endregion

    #region Helper Methods

    private async Task<(int orderId, string trackId, decimal totalAmount)> CreatePaidOrderSetupAsync()
    {
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);

        int productId;
        int optionId;

        using (var scope = _factory.Services.CreateScope())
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
            PaymentMethod = "online"
        };

        var response = await Client.PostAsJsonAsync("/api/v1/orders", orderRequest);
        response.EnsureSuccessStatusCode();
        var content = await response.Content.ReadAsStringAsync();
        var order = JsonSerializer.Deserialize<OrderResponse>(content, JsonOptions);

        var trackId = $"TXN-{Guid.NewGuid():N}";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var dbOrder = await db.Orders.FindAsync(order!.Id);
            dbOrder!.PaymentTrackId = trackId;
            await db.SaveChangesAsync();
        }

        return (order!.Id, trackId, order.TotalAmount);
    }

    private async Task<(int orderId, string trackId, decimal totalAmount)> CreateOnlinePaymentOrderAsync()
    {
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);

        int productId;
        int optionId;

        using (var scope = _factory.Services.CreateScope())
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
            PaymentMethod = "online"
        };

        var response = await Client.PostAsJsonAsync("/api/v1/orders", orderRequest);
        response.EnsureSuccessStatusCode();
        var content = await response.Content.ReadAsStringAsync();
        var order = JsonSerializer.Deserialize<OrderResponse>(content, JsonOptions);

        var trackId = $"TXN-{Guid.NewGuid():N}";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var dbOrder = await db.Orders.FindAsync(order!.Id);
            dbOrder!.PaymentTrackId = trackId;
            await db.SaveChangesAsync();
        }

        return (order!.Id, trackId, order.TotalAmount);
    }

    private async Task<(int orderId, string trackId, decimal totalAmount)> CreatePaidAndProcessedOrderAsync()
    {
        var (orderId, trackId, totalAmount) = await CreateOnlinePaymentOrderAsync();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var order = await db.Orders.FindAsync(orderId);
        order!.IsPaid = true;
        order.Status = OrderStatus.Processing;

        var payment = new Payment
        {
            OrderId = orderId,
            PaymentDate = DateTime.UtcNow,
            TransactionId = trackId,
            Status = "Captured"
        };
        db.Payments.Add(payment);
        await db.SaveChangesAsync();

        return (orderId, trackId, totalAmount);
    }

    private async Task<int> CreateCashOrderAsync()
    {
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);

        int productId;
        int optionId;

        using (var scope = _factory.Services.CreateScope())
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

        var response = await Client.PostAsJsonAsync("/api/v1/orders", orderRequest);
        response.EnsureSuccessStatusCode();
        var content = await response.Content.ReadAsStringAsync();
        var order = JsonSerializer.Deserialize<OrderResponse>(content, JsonOptions);
        return order!.Id;
    }

    private async Task DisableOnlinePaymentsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var config = db.PaymentConfigs.FirstOrDefault();
        if (config == null)
        {
            config = new PaymentConfig
            {
                OnlinePaymentEnabled = false,
                DisabledMessage = "Online payments temporarily unavailable",
                UpdatedAt = DateTime.UtcNow
            };
            db.PaymentConfigs.Add(config);
        }
        else
        {
            config.OnlinePaymentEnabled = false;
            config.DisabledMessage = "Online payments temporarily unavailable";
            config.UpdatedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();
    }

    private async Task EnableOnlinePaymentsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var config = db.PaymentConfigs.FirstOrDefault();
        if (config != null)
        {
            config.OnlinePaymentEnabled = true;
            config.DisabledMessage = null;
            config.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }
    }

    private class OrderResponse
    {
        public int Id { get; set; }
        public decimal Subtotal { get; set; }
        public decimal DeliveryFee { get; set; }
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    #endregion
}

public class UpaymentsTestFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"UpaymentsTestDb_{Guid.NewGuid()}";

    public PaymentStatusResult? MockPaymentStatus { get; set; }
    public RefundResult? MockRefundResult { get; set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>));
            if (descriptor != null)
            {
                services.Remove(descriptor);
            }

            var dbContextDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(ApplicationDbContext));
            if (dbContextDescriptor != null)
            {
                services.Remove(dbContextDescriptor);
            }

            var hostedServiceDescriptors = services
                .Where(d => d.ServiceType == typeof(IHostedService))
                .ToList();
            foreach (var hostedService in hostedServiceDescriptors)
            {
                services.Remove(hostedService);
            }

            services.AddDbContext<ApplicationDbContext>(options =>
            {
                options.UseInMemoryDatabase(_dbName);
                options.ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning));
            });

            services.RemoveAll<UpaymentsService>();
            services.RemoveAll<IUpaymentsService>();
            var mockService = new UpaymentsTestMockService(this);
            services.AddSingleton<IUpaymentsService>(sp => mockService);
        });

        builder.UseEnvironment("Development");
    }

    public async Task SeedDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        await db.Database.EnsureCreatedAsync();
        await SeedTestDataAsync(db, userManager, roleManager);
    }

    private static async Task SeedTestDataAsync(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager)
    {
        var roles = new[] { "Owner", "Developer", "Admin", "Employee", "DeliveryAgent", "User" };
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new ApplicationRole(role, isSystem: true));
            }
        }

        var permissionNames = new[]
        {
            "CanManageAll",
            "CanManageOrders",
            "CanManageCatalog",
            "CanDeliverAssignedOrders",
            "CanManageSelf",
            "CanCustomRefund"
        };

        foreach (var permName in permissionNames)
        {
            if (!db.Permissions.Any(p => p.Name == permName))
            {
                db.Permissions.Add(new Permission { Name = permName });
            }
        }
        await db.SaveChangesAsync();

        var permissions = db.Permissions.ToList();

        var rolePermissionMap = new Dictionary<string, string[]>
        {
            ["Owner"] = permissionNames, // Owner gets all permissions including CanCustomRefund
            ["Developer"] = permissionNames,
            ["Admin"] = new[] { "CanManageAll", "CanManageOrders", "CanManageCatalog", "CanManageSelf" }, // Admin: no CanCustomRefund
            ["Employee"] = new[] { "CanManageOrders", "CanManageCatalog" },
            ["DeliveryAgent"] = new[] { "CanDeliverAssignedOrders" },
            ["User"] = new[] { "CanManageSelf" }
        };

        foreach (var kvp in rolePermissionMap)
        {
            var role = await roleManager.FindByNameAsync(kvp.Key);
            if (role == null) continue;

            foreach (var permName in kvp.Value)
            {
                var permission = permissions.FirstOrDefault(p => p.Name == permName);
                if (permission == null) continue;

                if (!db.RolePermissions.Any(rp => rp.RoleId == role.Id && rp.PermissionId == permission.Id))
                {
                    db.RolePermissions.Add(new RolePermission
                    {
                        RoleId = role.Id,
                        PermissionId = permission.Id
                    });
                }
            }
        }
        await db.SaveChangesAsync();

        await CreateTestUserAsync(userManager, db, "owner@test.com", "Owner123!", "Test", "Owner", "Owner");
        await CreateTestUserAsync(userManager, db, "admin@test.com", "Admin123!", "Test", "Admin", "Admin");
        await CreateTestUserAsync(userManager, db, "user@test.com", "User123!", "Regular", "User", "User");

        var category = new Category { Name = "Cakes", Description = "Delicious cakes" };
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        var product = new Product
        {
            Name = "Chocolate Cake",
            Description = "Rich chocolate cake",
            CategoryId = category.Id,
            InStock = true
        };
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var optionGroup = new OptionGroup
        {
            ProductId = product.Id,
            Name = "Size",
            IsRequired = true
        };
        db.OptionGroups.Add(optionGroup);
        await db.SaveChangesAsync();

        db.Options.AddRange(
            new Option { OptionGroupId = optionGroup.Id, Name = "Small", Price = 5.000m },
            new Option { OptionGroupId = optionGroup.Id, Name = "Medium", Price = 8.000m },
            new Option { OptionGroupId = optionGroup.Id, Name = "Large", Price = 12.000m }
        );
        await db.SaveChangesAsync();

        var deliveryConfig = new DeliveryConfig
        {
            Mode = DeliveryFeeMode.GlobalFee,
            GlobalFee = 1.500m,
            OnNotFound = OnNotFoundBehavior.UseDefault,
            DefaultFee = 2.000m,
            DefaultEstimatedDeliveryDays = 1,
            UpdatedAt = DateTime.UtcNow
        };
        db.DeliveryConfigs.Add(deliveryConfig);
        await db.SaveChangesAsync();

        var paymentConfig = new PaymentConfig
        {
            OnlinePaymentEnabled = true,
            DisabledMessage = null,
            UpdatedAt = DateTime.UtcNow
        };
        db.PaymentConfigs.Add(paymentConfig);
        await db.SaveChangesAsync();
    }

    private static async Task CreateTestUserAsync(
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext db,
        string email,
        string password,
        string firstName,
        string lastName,
        string role)
    {
        if (await userManager.FindByEmailAsync(email) != null)
            return;

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = firstName,
            LastName = lastName,
            EmailConfirmed = true,
            PhoneNumber = "12345678"
        };

        var result = await userManager.CreateAsync(user, password);
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(user, role);

            if (role == "User")
            {
                var customer = new Customer
                {
                    ApplicationUserId = user.Id,
                    Name = $"{firstName} {lastName}",
                    Email = email,
                    PhoneNumber = "12345678"
                };
                db.Customers.Add(customer);
                await db.SaveChangesAsync();
            }
        }
    }
}

public class UpaymentsTestMockService : IUpaymentsService
{
    private readonly UpaymentsTestFactory _factory;

    public UpaymentsTestMockService(UpaymentsTestFactory factory)
    {
        _factory = factory;
    }

    public Task<ChargeResult> CreateChargeAsync(ChargeRequest request)
    {
        return Task.FromResult(new ChargeResult
        {
            Success = true,
            PaymentLink = "https://mock-payment.test/pay",
            TrackId = $"mock-track-{request.Order.Id}"
        });
    }

    public Task<PaymentStatusResult?> GetPaymentStatusAsync(string trackId)
    {
        return Task.FromResult(_factory.MockPaymentStatus);
    }

    public Task<RefundResult> CreateRefundAsync(RefundRequest request)
    {
        if (_factory.MockRefundResult != null)
        {
            return Task.FromResult(_factory.MockRefundResult);
        }

        return Task.FromResult(new RefundResult
        {
            Success = true,
            OrderId = request.OrderId,
            RefundOrderId = $"refund-{request.OrderId}-{Guid.NewGuid():N}"
        });
    }
}
