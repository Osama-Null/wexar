using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using OvensHug.Data;

namespace OvensHug.Tests;

public class ProductsTests : IntegrationTestBase
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public ProductsTests(CustomWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task GetProducts_PublicUser_DoesNotSeeOutOfStockProducts()
    {
        // Act - anonymous request
        TestHelpers.ClearAuth(Client);
        var response = await Client.GetAsync("/api/v1/products");
        response.EnsureSuccessStatusCode();

        var content = await response.Content.ReadAsStringAsync();
        var products = JsonSerializer.Deserialize<List<ProductDto>>(content, JsonOptions);

        // Assert - should not include out-of-stock products
        Assert.NotNull(products);
        Assert.All(products, p => Assert.True(p.InStock));
        Assert.DoesNotContain(products, p => p.Name == "Vanilla Cake");
    }

    [Fact]
    public async Task GetProduct_OutOfStock_ReturnsNotFoundForPublicUser()
    {
        // Arrange
        int outOfStockProductId;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var product = db.Products.FirstOrDefault(p => !p.InStock);
            Assert.NotNull(product);
            outOfStockProductId = product.Id;
        }

        // Act - anonymous request
        TestHelpers.ClearAuth(Client);
        var response = await Client.GetAsync($"/api/v1/products/{outOfStockProductId}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetProduct_OutOfStock_ReturnsOkForAdmin()
    {
        // Arrange
        int outOfStockProductId;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var product = db.Products.FirstOrDefault(p => !p.InStock);
            Assert.NotNull(product);
            outOfStockProductId = product.Id;
        }

        // Act - authenticated as owner (has CanManageAll)
        await TestHelpers.AuthenticateAsAsync(Client, TestUsers.OwnerEmail, TestUsers.OwnerPassword);
        var response = await Client.GetAsync($"/api/v1/products/{outOfStockProductId}");

        // Assert - should return OK for admin
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetProduct_InStock_ReturnsProductWithOptionGroups()
    {
        // Arrange
        int productId;
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var product = db.Products.FirstOrDefault(p => p.InStock && p.Name == "Chocolate Cake");
            Assert.NotNull(product);
            productId = product.Id;
        }

        // Act
        TestHelpers.ClearAuth(Client);
        var response = await Client.GetAsync($"/api/v1/products/{productId}");
        response.EnsureSuccessStatusCode();

        var content = await response.Content.ReadAsStringAsync();
        var productDto = JsonSerializer.Deserialize<ProductDto>(content, JsonOptions);

        // Assert - product should have option groups with prices
        Assert.NotNull(productDto);
        Assert.NotEmpty(productDto.OptionGroups);
        var sizeGroup = productDto.OptionGroups.First(g => g.Name == "Size");
        Assert.True(sizeGroup.IsRequired);
        Assert.NotEmpty(sizeGroup.Options);
        Assert.All(sizeGroup.Options, o => Assert.True(o.Price > 0));
    }

    private class ProductDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool InStock { get; set; }
        public List<OptionGroupDto> OptionGroups { get; set; } = new();
    }

    private class OptionGroupDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsRequired { get; set; }
        public List<OptionDto> Options { get; set; } = new();
    }

    private class OptionDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
    }
}
