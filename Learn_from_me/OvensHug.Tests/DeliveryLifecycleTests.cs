using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OvensHug.Data;
using OvensHug.Models;

namespace OvensHug.Tests;

public class DeliveryLifecycleTests : IntegrationTestBase
{
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public DeliveryLifecycleTests(CustomWebApplicationFactory factory) : base(factory) { }

    private async Task<int> CreateTestOrderAsync()
    {
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.UserEmail, TestUsers.UserPassword);

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var option = db.Options.Include(o => o.OptionGroup).First();

        var orderPayload = new
        {
            OrderItems = new[]
            {
                new { ProductId = option.OptionGroup!.ProductId, Quantity = 1, SelectedOptionIds = new[] { option.Id } }
            },
            ShippingAddress = new
            {
                Governorate = "Kuwait City",
                Area = "Sharq",
                Block = "1",
                Street = "Test Street",
                HouseNumber = "10"
            },
            PaymentMethod = "Cash"
        };

        var response = await Client.PostAsJsonAsync("/api/v1/orders", orderPayload);
        response.EnsureSuccessStatusCode();

        var content = await response.Content.ReadAsStringAsync();
        var order = JsonSerializer.Deserialize<OrderResponse>(content, _jsonOptions);

        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);
        await Client.PatchAsJsonAsync($"/api/v1/orders/{order!.Id}/status", "Processing");

        return order.Id;
    }

    private Task<string> GetDeliveryAgentIdAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var agent = db.Users.First(u => u.Email == TestUsers.DeliveryEmail);
        return Task.FromResult(agent.Id);
    }

    [Fact]
    public async Task AssignDelivery_ValidOrder_CreatesAssignment()
    {
        var orderId = await CreateTestOrderAsync();
        var agentId = await GetDeliveryAgentIdAsync();

        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        var response = await Client.PostAsJsonAsync("/api/v1/deliveries/assign", new
        {
            OrderId = orderId,
            DeliveryAgentId = agentId
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        var assignment = JsonSerializer.Deserialize<DeliveryAssignmentResponse>(content, _jsonOptions);

        Assert.Equal(orderId, assignment!.OrderId);
        Assert.Equal(agentId, assignment.DeliveryAgentId);
        Assert.Equal("assigned", assignment.Status, ignoreCase: true);
    }

    [Fact]
    public async Task AssignDelivery_DuplicateAssignment_ReturnsConflict()
    {
        var orderId = await CreateTestOrderAsync();
        var agentId = await GetDeliveryAgentIdAsync();

        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);

        var response1 = await Client.PostAsJsonAsync("/api/v1/deliveries/assign", new
        {
            OrderId = orderId,
            DeliveryAgentId = agentId
        });
        Assert.Equal(HttpStatusCode.Created, response1.StatusCode);

        var response2 = await Client.PostAsJsonAsync("/api/v1/deliveries/assign", new
        {
            OrderId = orderId,
            DeliveryAgentId = agentId
        });
        Assert.Equal(HttpStatusCode.Conflict, response2.StatusCode);
    }

    [Fact]
    public async Task UpdateDeliveryStatus_ToPickedUp_UpdatesOrderStatus()
    {
        var orderId = await CreateTestOrderAsync();
        var agentId = await GetDeliveryAgentIdAsync();

        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);
        await Client.PostAsJsonAsync("/api/v1/deliveries/assign", new
        {
            OrderId = orderId,
            DeliveryAgentId = agentId
        });

        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.DeliveryEmail, TestUsers.DeliveryPassword);

        var response = await Client.PatchAsJsonAsync($"/api/v1/deliveries/{orderId}/status", "PickedUp");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var order = db.Orders.Find(orderId);

        Assert.Equal(OrderStatus.PickedUp, order!.Status);
    }

    [Fact]
    public async Task UpdateDeliveryStatus_ToDelivered_UpdatesOrderStatus()
    {
        var orderId = await CreateTestOrderAsync();
        var agentId = await GetDeliveryAgentIdAsync();

        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);
        await Client.PostAsJsonAsync("/api/v1/deliveries/assign", new
        {
            OrderId = orderId,
            DeliveryAgentId = agentId
        });

        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.DeliveryEmail, TestUsers.DeliveryPassword);
        await Client.PatchAsJsonAsync($"/api/v1/deliveries/{orderId}/status", "PickedUp");
        var response = await Client.PatchAsJsonAsync($"/api/v1/deliveries/{orderId}/status", "Delivered");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var order = db.Orders.Find(orderId);

        Assert.Equal(OrderStatus.Delivered, order!.Status);
    }

    [Fact]
    public async Task GetMyAssignments_AsDeliveryAgent_ReturnsAssignedOrders()
    {
        var orderId = await CreateTestOrderAsync();
        var agentId = await GetDeliveryAgentIdAsync();

        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);
        await Client.PostAsJsonAsync("/api/v1/deliveries/assign", new
        {
            OrderId = orderId,
            DeliveryAgentId = agentId
        });

        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.DeliveryEmail, TestUsers.DeliveryPassword);
        var response = await Client.GetAsync("/api/v1/deliveries/my-assignments");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        var assignments = JsonSerializer.Deserialize<List<OrderWithAssignmentResponse>>(content, _jsonOptions);

        Assert.NotNull(assignments);
        Assert.Contains(assignments, a => a.Id == orderId);
        var targetAssignment = assignments.First(a => a.Id == orderId);
        Assert.NotNull(targetAssignment.DeliveryAssignment);
    }

    [Fact]
    public async Task ReassignDelivery_ValidRequest_UpdatesAgent()
    {
        var orderId = await CreateTestOrderAsync();
        var agentId = await GetDeliveryAgentIdAsync();

        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);
        await Client.PostAsJsonAsync("/api/v1/deliveries/assign", new
        {
            OrderId = orderId,
            DeliveryAgentId = agentId
        });

        var response = await Client.PostAsJsonAsync($"/api/v1/deliveries/{orderId}/reassign", new
        {
            NewDeliveryAgentId = agentId,
            Reason = "Agent requested reassignment"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetOrder_WithDeliveryAssignment_IncludesAssignmentDetails()
    {
        var orderId = await CreateTestOrderAsync();
        var agentId = await GetDeliveryAgentIdAsync();

        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);
        await Client.PostAsJsonAsync("/api/v1/deliveries/assign", new
        {
            OrderId = orderId,
            DeliveryAgentId = agentId
        });

        var response = await Client.GetAsync($"/api/v1/orders/{orderId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        var order = JsonSerializer.Deserialize<OrderWithAssignmentResponse>(content, _jsonOptions);

        Assert.NotNull(order!.DeliveryAssignment);
        Assert.Equal(agentId, order.DeliveryAssignment.DeliveryAgentId);
        Assert.Equal("assigned", order.DeliveryAssignment.Status, ignoreCase: true);
    }

    [Fact]
    public async Task DeliveryAssignment_TracksTimestamps()
    {
        var orderId = await CreateTestOrderAsync();
        var agentId = await GetDeliveryAgentIdAsync();

        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);
        await Client.PostAsJsonAsync("/api/v1/deliveries/assign", new
        {
            OrderId = orderId,
            DeliveryAgentId = agentId
        });

        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.DeliveryEmail, TestUsers.DeliveryPassword);
        await Client.PatchAsJsonAsync($"/api/v1/deliveries/{orderId}/status", "PickedUp");
        await Client.PatchAsJsonAsync($"/api/v1/deliveries/{orderId}/status", "Delivered");

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var assignment = db.DeliveryAssignments.First(a => a.OrderId == orderId);

        Assert.True(assignment.AssignedAt != default);
        Assert.True(assignment.PickedUpAt.HasValue);
        Assert.True(assignment.DeliveredAt.HasValue);
    }

    private class OrderResponse
    {
        public int Id { get; set; }
    }

    private class DeliveryAssignmentResponse
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public string DeliveryAgentId { get; set; } = null!;
        public string Status { get; set; } = null!;
    }

    private class OrderWithAssignmentResponse
    {
        public int Id { get; set; }
        public DeliveryAssignmentResponse? DeliveryAssignment { get; set; }
    }
}
