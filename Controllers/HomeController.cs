using Microsoft.AspNetCore.Mvc;
using Wexar.Services;
using Wexar.ViewModels.Public;

namespace Wexar.Controllers
{
    public class HomeController : Controller
    {
        private readonly IProductService _productService;
        private readonly IStoreService _storeService;
        private readonly ICategoryService _categoryService;

        public HomeController(IProductService productService, IStoreService storeService, ICategoryService categoryService)
        {
            _productService = productService;
            _storeService = storeService;
            _categoryService = categoryService;
        }

        public async Task<IActionResult> Index()
        {
            var products = await _productService.GetFeaturedAsync(8);
            var stores = await _storeService.GetActiveApprovedStoresAsync();
            var categories = await _categoryService.GetAllAsync();

            var model = new HomeIndexVm
            {
                FeaturedProducts = products.Select(p => new ProductCardVm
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
                TopStores = stores.Take(6).Select(s => new StoreCardVm
                {
                    Id = s.Id,
                    Name = s.Name,
                    Description = s.Description,
                    LogoUrl = s.LogoUrl,
                    ProductCount = s.Products.Count
                }).ToList(),
                Categories = categories.Select(c => new CategoryVm
                {
                    Id = c.Id,
                    Name = c.Name,
                    Description = c.Description,
                    ProductCount = c.Products.Count
                }).ToList()
            };

            return View(model);
        }

        public IActionResult About()
        {
            return View();
        }

        public IActionResult Contact()
        {
            return View();
        }

        public IActionResult Error()
        {
            return View();
        }
    }
}
