using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Wexar.Models;
using Wexar.Services;
using Wexar.ViewModels.StoreManager;

namespace Wexar.Areas.StoreManager.Controllers
{
    [Area("StoreManager")]
    [Authorize(Roles = "StoreManager,Admin")]
    public class ProductsController : Controller
    {
        private readonly IProductService _productService;
        private readonly ICategoryService _categoryService;
        private readonly IStoreService _storeService;
        private readonly IInventoryService _inventoryService;
        private readonly UserManager<ApplicationUser> _userManager;

        public ProductsController(IProductService productService, ICategoryService categoryService,
            IStoreService storeService, IInventoryService inventoryService, UserManager<ApplicationUser> userManager)
        {
            _productService = productService;
            _categoryService = categoryService;
            _storeService = storeService;
            _inventoryService = inventoryService;
            _userManager = userManager;
        }

        private async Task<int?> GetCurrentStoreIdAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return null;
            var stores = await _storeService.GetStoresByUserAsync(user.Id);
            return stores.FirstOrDefault()?.Id;
        }

        public async Task<IActionResult> Index()
        {
            var storeId = await GetCurrentStoreIdAsync();
            if (storeId == null) return RedirectToAction("Register", "Shop");

            var products = await _productService.GetByStoreAsync(storeId.Value);
            var model = products.Select(p => new StoreProductListVm
            {
                Id = p.Id,
                Name = p.Name,
                Price = p.Price,
                CategoryName = p.Category?.Name ?? "",
                IsAvailable = p.IsAvailable,
                StockQuantity = p.Inventories.FirstOrDefault()?.QuantityInStock ?? 0
            }).ToList();

            return View(model);
        }

        public async Task<IActionResult> Create()
        {
            var categories = await _categoryService.GetAllAsync();
            var model = new StoreProductCreateVm
            {
                Categories = categories.Select(c => new CategorySelectItem { Id = c.Id, Name = c.Name }).ToList()
            };
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(StoreProductCreateVm model)
        {
            var storeId = await GetCurrentStoreIdAsync();
            if (storeId == null) return RedirectToAction("Register", "Shop");

            if (!ModelState.IsValid)
            {
                var cats = await _categoryService.GetAllAsync();
                model.Categories = cats.Select(c => new CategorySelectItem { Id = c.Id, Name = c.Name }).ToList();
                return View(model);
            }

            var product = new Product
            {
                Name = model.Name,
                Description = model.Description,
                CategoryId = model.CategoryId,
                Price = model.Price,
                Currency = model.Currency,
                Brand = model.Brand,
                Size = model.Size,
                Color = model.Color,
                Gender = model.Gender,
                Material = model.Material,
                ImageUrls = model.ImageUrls,
                IsAvailable = model.IsAvailable
            };

            await _productService.CreateAsync(product, storeId.Value);

            TempData["Success"] = "Product created.";
            return RedirectToAction("Index");
        }

        public async Task<IActionResult> Edit(int id)
        {
            var product = await _productService.GetByIdAsync(id);
            if (product == null) return NotFound();

            var storeId = await GetCurrentStoreIdAsync();
            if (product.StoreId != storeId) return Forbid();

            var categories = await _categoryService.GetAllAsync();
            var stock = product.Inventories.FirstOrDefault();

            var model = new StoreProductEditVm
            {
                Id = product.Id,
                Name = product.Name,
                Description = product.Description,
                CategoryId = product.CategoryId,
                Price = product.Price,
                Currency = product.Currency ?? "KWD",
                Brand = product.Brand,
                Size = product.Size,
                Color = product.Color,
                Gender = product.Gender,
                Material = product.Material,
                ImageUrls = product.ImageUrls,
                IsAvailable = product.IsAvailable,
                StockQuantity = stock?.QuantityInStock ?? 0,
                Categories = categories.Select(c => new CategorySelectItem { Id = c.Id, Name = c.Name }).ToList()
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(StoreProductEditVm model)
        {
            var storeId = await GetCurrentStoreIdAsync();

            if (!ModelState.IsValid)
            {
                var cats = await _categoryService.GetAllAsync();
                model.Categories = cats.Select(c => new CategorySelectItem { Id = c.Id, Name = c.Name }).ToList();
                return View(model);
            }

            var product = await _productService.GetByIdAsync(model.Id);
            if (product == null) return NotFound();
            if (product.StoreId != storeId) return Forbid();

            product.Name = model.Name;
            product.Description = model.Description;
            product.CategoryId = model.CategoryId;
            product.Price = model.Price;
            product.Currency = model.Currency;
            product.Brand = model.Brand;
            product.Size = model.Size;
            product.Color = model.Color;
            product.Gender = model.Gender;
            product.Material = model.Material;
            product.ImageUrls = model.ImageUrls;
            product.IsAvailable = model.IsAvailable;

            await _productService.UpdateAsync(product);

            TempData["Success"] = "Product updated.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var storeId = await GetCurrentStoreIdAsync();
            var product = await _productService.GetByIdAsync(id);
            if (product == null || product.StoreId != storeId) return NotFound();

            await _productService.DeleteAsync(id);
            TempData["Success"] = "Product removed.";
            return RedirectToAction("Index");
        }
    }
}
