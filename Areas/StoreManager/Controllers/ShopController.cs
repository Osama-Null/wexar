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
    public class ShopController : Controller
    {
        private readonly IStoreService _storeService;
        private readonly UserManager<ApplicationUser> _userManager;

        public ShopController(IStoreService storeService, UserManager<ApplicationUser> userManager)
        {
            _storeService = storeService;
            _userManager = userManager;
        }

        public IActionResult Register()
        {
            return View(new ShopRegisterVm());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(ShopRegisterVm model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account", new { area = "" });

            var store = new Store
            {
                Name = model.Name,
                Description = model.Description,
                LogoUrl = model.LogoUrl,
                WebsiteUrl = model.WebsiteUrl,
                IsActive = true,
                IsApproved = false
            };

            await _storeService.CreateAsync(store, user.Id);

            TempData["Success"] = "Store registered! Awaiting admin approval.";
            return RedirectToAction("Index", "Dashboard");
        }

        public async Task<IActionResult> Edit()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account", new { area = "" });

            var stores = await _storeService.GetStoresByUserAsync(user.Id);
            var store = stores.FirstOrDefault();
            if (store == null) return RedirectToAction("Register");

            var model = new ShopEditVm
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
        public async Task<IActionResult> Edit(ShopEditVm model)
        {
            if (!ModelState.IsValid) return View(model);

            var store = await _storeService.GetByIdAsync(model.Id);
            if (store == null) return NotFound();

            store.Name = model.Name;
            store.Description = model.Description;
            store.LogoUrl = model.LogoUrl;
            store.WebsiteUrl = model.WebsiteUrl;

            await _storeService.UpdateAsync(store);

            TempData["Success"] = "Store updated.";
            return RedirectToAction("Index", "Dashboard");
        }
    }
}
