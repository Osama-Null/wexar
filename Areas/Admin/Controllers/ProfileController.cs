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
    public class ProfileController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IFileUploadService _fileUploadService;

        public ProfileController(
            UserManager<ApplicationUser> userManager,
            IFileUploadService fileUploadService)
        {
            _userManager = userManager;
            _fileUploadService = fileUploadService;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account", new { area = "" });

            var roles = await _userManager.GetRolesAsync(user);
            var model = new AdminProfileVm
            {
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email!,
                ProfileImageUrl = user.ProfileImageUrl,
                Roles = roles.ToList(),
                MemberSince = user.CreatedAt
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(UpdateProfileVm model)
        {
            if (!ModelState.IsValid)
            {
                TempData["Error"] = "Please correct the errors.";
                return RedirectToAction("Index");
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account", new { area = "" });

            user.FirstName = model.FirstName;
            user.LastName = model.LastName;

            if (model.ProfileImage != null)
            {
                try
                {
                    if (!string.IsNullOrEmpty(user.ProfileImageUrl) && user.ProfileImageUrl.StartsWith("/uploads/"))
                        _fileUploadService.Delete(user.ProfileImageUrl);

                    user.ProfileImageUrl = await _fileUploadService.UploadAsync(model.ProfileImage, "profiles");
                }
                catch (ArgumentException ex)
                {
                    TempData["Error"] = ex.Message;
                    return RedirectToAction("Index");
                }
            }

            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                TempData["Error"] = string.Join(", ", result.Errors.Select(e => e.Description));
                return RedirectToAction("Index");
            }

            TempData["Success"] = "Profile updated successfully.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordVm model)
        {
            if (!ModelState.IsValid)
            {
                TempData["Error"] = "Please correct the errors.";
                return RedirectToAction("Index");
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account", new { area = "" });

            var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
            if (!result.Succeeded)
            {
                TempData["Error"] = string.Join(", ", result.Errors.Select(e => e.Description));
                return RedirectToAction("Index");
            }

            TempData["Success"] = "Password changed successfully.";
            return RedirectToAction("Index");
        }
    }
}
