using Microsoft.AspNetCore.Mvc;
using Wexar.Services;
using Wexar.ViewModels.Public;
using Wexar.ViewModels.Shared;

namespace Wexar.Controllers
{
    public class ShopController : Controller
    {
        private readonly IProductService _productService;
        private readonly IStoreService _storeService;
        private readonly ICategoryService _categoryService;

        public ShopController(IProductService productService, IStoreService storeService, ICategoryService categoryService)
        {
            _productService = productService;
            _storeService = storeService;
            _categoryService = categoryService;
        }

        public async Task<IActionResult> Index(ProductSearchVm search)
        {
            var products = await _productService.SearchAsync(
                search.Query, search.CategoryId, search.StoreId,
                search.Gender, search.MinPrice, search.MaxPrice,
                search.SortBy, search.Page, search.PageSize);

            var totalCount = await _productService.GetSearchCountAsync(
                search.Query, search.CategoryId, search.StoreId,
                search.Gender, search.MinPrice, search.MaxPrice);

            ViewBag.Search = search;
            ViewBag.Categories = await _categoryService.GetAllAsync();
            ViewBag.Stores = await _storeService.GetActiveApprovedStoresAsync();
            ViewBag.Products = new PagedResultVm<ProductCardVm>
            {
                Items = products.Select(p => new ProductCardVm
                {
                    Id = p.Id,
                    Name = p.Name,
                    Description = p.Description,
                    Price = p.Price,
                    Currency = p.Currency,
                    ImageUrl = p.ImageUrls?.Split(',').FirstOrDefault()?.Trim(),
                    StoreName = p.Store?.Name ?? "",
                    CategoryName = p.Category?.Name ?? "",
                    Brand = p.Brand,
                    IsAvailable = p.IsAvailable
                }).ToList(),
                CurrentPage = search.Page,
                PageSize = search.PageSize,
                TotalCount = totalCount,
                TotalPages = (int)Math.Ceiling(totalCount / (double)search.PageSize)
            };

            return View();
        }

        public async Task<IActionResult> Details(int id)
        {
            var product = await _productService.GetByIdAsync(id);
            if (product == null) return NotFound();

            var stock = product.Inventories.FirstOrDefault();
            var model = new ProductDetailsVm
            {
                Id = product.Id,
                Name = product.Name,
                Description = product.Description,
                Price = product.Price,
                Currency = product.Currency,
                Brand = product.Brand,
                Size = product.Size,
                Color = product.Color,
                Gender = product.Gender,
                Material = product.Material,
                ImageUrls = product.ImageUrls,
                IsAvailable = product.IsAvailable,
                StoreId = product.StoreId,
                StoreName = product.Store?.Name ?? "",
                CategoryName = product.Category?.Name ?? "",
                StockQuantity = stock?.QuantityInStock ?? 0
            };

            return View(model);
        }

        public async Task<IActionResult> Store(int id)
        {
            var store = await _storeService.GetByIdAsync(id);
            if (store == null || !store.IsActive || !store.IsApproved) return NotFound();

            var model = new StoreDetailsVm
            {
                Id = store.Id,
                Name = store.Name,
                Description = store.Description,
                LogoUrl = store.LogoUrl,
                WebsiteUrl = store.WebsiteUrl,
                Products = new PagedResultVm<ProductCardVm>
                {
                    Items = store.Products.Where(p => p.IsAvailable).Select(p => new ProductCardVm
                    {
                        Id = p.Id,
                        Name = p.Name,
                        Description = p.Description,
                        Price = p.Price,
                        Currency = p.Currency,
                        ImageUrl = p.ImageUrls?.Split(',').FirstOrDefault()?.Trim(),
                        StoreName = store.Name,
                        CategoryName = p.Category?.Name ?? "",
                        Brand = p.Brand,
                        IsAvailable = p.IsAvailable
                    }).ToList()
                }
            };

            return View(model);
        }

        public async Task<IActionResult> Stores()
        {
            var stores = await _storeService.GetActiveApprovedStoresAsync();
            var model = stores.Select(s => new StoreCardVm
            {
                Id = s.Id,
                Name = s.Name,
                Description = s.Description,
                LogoUrl = s.LogoUrl,
                ProductCount = s.Products.Count
            }).ToList();

            return View(model);
        }
    }
}
