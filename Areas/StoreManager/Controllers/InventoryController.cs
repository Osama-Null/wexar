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
    public class InventoryController : Controller
    {
        private readonly IInventoryService _inventoryService;
        private readonly IStoreService _storeService;
        private readonly UserManager<ApplicationUser> _userManager;

        public InventoryController(IInventoryService inventoryService, IStoreService storeService, UserManager<ApplicationUser> userManager)
        {
            _inventoryService = inventoryService;
            _storeService = storeService;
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

            var inventory = await _inventoryService.GetByStoreAsync(storeId.Value);
            var model = inventory.Select(si => new StoreInventoryListVm
            {
                Id = si.Id,
                ProductName = si.Product.Name,
                QuantityInStock = si.QuantityInStock,
                ReorderLevel = si.ReorderLevel,
                IsAvailable = si.IsAvailable,
                LastStockUpdate = si.LastStockUpdate
            }).ToList();

            return View(model);
        }

        public async Task<IActionResult> Adjust(int id)
        {
            var item = await _inventoryService.GetByIdAsync(id);
            if (item == null) return NotFound();

            var storeId = await GetCurrentStoreIdAsync();
            if (item.StoreId != storeId) return Forbid();

            var model = new InventoryAdjustVm
            {
                Id = item.Id,
                ProductName = item.Product.Name,
                CurrentQuantity = item.QuantityInStock,
                NewQuantity = item.QuantityInStock,
                ReorderLevel = item.ReorderLevel
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Adjust(InventoryAdjustVm model)
        {
            if (!ModelState.IsValid) return View(model);

            await _inventoryService.UpdateAsync(model.Id, model.NewQuantity, model.ReorderLevel);
            TempData["Success"] = "Inventory updated.";
            return RedirectToAction("Index");
        }
    }
}
