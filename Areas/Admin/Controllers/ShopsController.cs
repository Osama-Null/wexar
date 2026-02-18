using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Wexar.Authorization;
using Wexar.Models;
using Wexar.Services;
using Wexar.ViewModels.Admin;

namespace Wexar.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Policy = Policies.ManageAll)]
    public class ShopsController : Controller
    {
        private readonly IStoreService _storeService;
        private readonly IProductService _productService;
        private readonly ICategoryService _categoryService;
        private readonly IFileUploadService _fileUploadService;
        private readonly IInventoryService _inventoryService;
        private readonly UserManager<ApplicationUser> _userManager;

        public ShopsController(
            IStoreService storeService,
            IProductService productService,
            ICategoryService categoryService,
            IFileUploadService fileUploadService,
            IInventoryService inventoryService,
            UserManager<ApplicationUser> userManager)
        {
            _storeService = storeService;
            _productService = productService;
            _categoryService = categoryService;
            _fileUploadService = fileUploadService;
            _inventoryService = inventoryService;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var stores = await _storeService.GetAllStoresAsync(includeInactive: true);
            var model = stores.Select(s => new AdminShopListVm
            {
                Id = s.Id,
                Name = s.Name,
                LogoUrl = s.LogoUrl,
                IsActive = s.IsActive,
                IsApproved = s.IsApproved,
                ManagerName = s.Manager != null ? $"{s.Manager.FirstName} {s.Manager.LastName}" : "Unassigned",
                ProductCount = s.Products.Count,
                CreatedAt = s.CreatedAt
            }).ToList();

            return View(model);
        }

        public async Task<IActionResult> Details(int id)
        {
            var store = await _storeService.GetByIdAsync(id);
            if (store == null) return NotFound();

            var model = new AdminShopDetailsVm
            {
                Id = store.Id,
                Name = store.Name,
                Description = store.Description,
                LogoUrl = store.LogoUrl,
                WebsiteUrl = store.WebsiteUrl,
                IsActive = store.IsActive,
                IsApproved = store.IsApproved,
                ManagerName = store.Manager != null ? $"{store.Manager.FirstName} {store.Manager.LastName}" : "Unassigned",
                ManagerEmail = store.Manager?.Email,
                ProductCount = store.Products.Count,
                StaffCount = store.StoreUsers.Count,
                CreatedAt = store.CreatedAt,
                Products = store.Products.Select(p => new AdminShopProductVm
                {
                    Id = p.Id,
                    Name = p.Name,
                    CategoryName = p.Category?.Name,
                    Price = p.Price,
                    IsAvailable = p.IsAvailable
                }).ToList()
            };

            return View(model);
        }

        public async Task<IActionResult> Create()
        {
            var model = new AdminShopCreateVm();
            await PopulateCreateDropdowns(model);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AdminShopCreateVm model)
        {
            if (!ModelState.IsValid)
            {
                await PopulateCreateDropdowns(model);
                return View(model);
            }

            string? logoUrl = null;
            if (model.LogoFile != null)
            {
                try
                {
                    logoUrl = await _fileUploadService.UploadAsync(model.LogoFile, "logos");
                }
                catch (ArgumentException ex)
                {
                    ModelState.AddModelError("LogoFile", ex.Message);
                    await PopulateCreateDropdowns(model);
                    return View(model);
                }
            }

            var ownerUserId = model.ManagerUserId ?? _userManager.GetUserId(User)!;

            var store = new Store
            {
                Name = model.Name,
                Description = model.Description,
                LogoUrl = logoUrl,
                WebsiteUrl = model.WebsiteUrl,
                IsActive = true,
                IsApproved = model.IsApproved
            };

            await _storeService.CreateAsync(store, ownerUserId);

            if (model.Products != null)
            {
                foreach (var pVm in model.Products)
                {
                    var imageUrls = new List<string>();
                    if (pVm.ProductImages != null)
                    {
                        foreach (var img in pVm.ProductImages)
                        {
                            try
                            {
                                var url = await _fileUploadService.UploadAsync(img, "products");
                                imageUrls.Add(url);
                            }
                            catch (ArgumentException) { }
                        }
                    }

                    var product = new Product
                    {
                        Name = pVm.Name,
                        Description = pVm.Description,
                        CategoryId = pVm.CategoryId,
                        Price = pVm.Price,
                        Brand = pVm.Brand,
                        Size = pVm.Size,
                        Color = pVm.Color,
                        Gender = pVm.Gender,
                        Material = pVm.Material,
                        IsAvailable = true,
                        ImageUrls = imageUrls.Count > 0 ? System.Text.Json.JsonSerializer.Serialize(imageUrls) : null
                    };

                    await _productService.CreateAsync(product, store.Id);

                    if (pVm.InitialStock > 0)
                    {
                        var inventories = await _inventoryService.GetByStoreAsync(store.Id);
                        var inv = inventories.FirstOrDefault(i => i.ProductId == product.Id);
                        if (inv != null)
                            await _inventoryService.UpdateAsync(inv.Id, pVm.InitialStock, inv.ReorderLevel);
                    }
                }
            }

            TempData["Success"] = $"Shop '{store.Name}' created successfully with {model.Products?.Count ?? 0} product(s).";
            return RedirectToAction("Index");
        }

        public async Task<IActionResult> Edit(int id)
        {
            var store = await _storeService.GetByIdAsync(id);
            if (store == null) return NotFound();

            var model = new AdminShopEditVm
            {
                Id = store.Id,
                Name = store.Name,
                Description = store.Description,
                LogoUrl = store.LogoUrl,
                WebsiteUrl = store.WebsiteUrl,
                IsActive = store.IsActive,
                IsApproved = store.IsApproved
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(AdminShopEditVm model)
        {
            if (!ModelState.IsValid) return View(model);

            var store = await _storeService.GetByIdAsync(model.Id);
            if (store == null) return NotFound();

            if (model.LogoFile != null)
            {
                try
                {
                    if (!string.IsNullOrEmpty(store.LogoUrl) && store.LogoUrl.StartsWith("/uploads/"))
                        _fileUploadService.Delete(store.LogoUrl);

                    store.LogoUrl = await _fileUploadService.UploadAsync(model.LogoFile, "logos");
                }
                catch (ArgumentException ex)
                {
                    ModelState.AddModelError("LogoFile", ex.Message);
                    return View(model);
                }
            }

            store.Name = model.Name;
            store.Description = model.Description;
            store.WebsiteUrl = model.WebsiteUrl;
            store.IsActive = model.IsActive;
            store.IsApproved = model.IsApproved;

            await _storeService.UpdateAsync(store);
            TempData["Success"] = "Store updated successfully.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id)
        {
            await _storeService.ApproveAsync(id);
            TempData["Success"] = "Store approved.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            await _storeService.ToggleActiveAsync(id);
            TempData["Success"] = "Store status updated.";
            return RedirectToAction("Index");
        }

        private async Task PopulateCreateDropdowns(AdminShopCreateVm model)
        {
            var storeManagers = await _userManager.GetUsersInRoleAsync("StoreManager");
            var admins = await _userManager.GetUsersInRoleAsync("Admin");
            var allManagers = storeManagers.Union(admins).DistinctBy(u => u.Id).ToList();

            model.AvailableManagers = allManagers.Select(u => new ManagerSelectVm
            {
                UserId = u.Id,
                DisplayName = $"{u.FirstName} {u.LastName} ({u.Email})"
            }).ToList();

            var categories = await _categoryService.GetAllAsync();
            model.AvailableCategories = categories.Select(c => new CategorySelectVm
            {
                Id = c.Id,
                Name = c.Name
            }).ToList();
        }
    }
}
