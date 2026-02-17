using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wexar.Authorization;
using Wexar.Models;
using Wexar.Services;
using Wexar.ViewModels.Admin;

namespace Wexar.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Policy = Policies.ManageAll)]
    public class CategoriesController : Controller
    {
        private readonly ICategoryService _categoryService;

        public CategoriesController(ICategoryService categoryService)
        {
            _categoryService = categoryService;
        }

        public async Task<IActionResult> Index()
        {
            var categories = await _categoryService.GetAllAsync();
            var model = categories.Select(c => new AdminCategoryListVm
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description,
                ParentCategoryName = c.ParentCategory?.Name,
                ProductCount = c.Products.Count,
                CreatedAt = c.CreatedAt
            }).ToList();

            return View(model);
        }

        public async Task<IActionResult> Create()
        {
            var categories = await _categoryService.GetAllAsync();
            var model = new AdminCategoryEditVm
            {
                AvailableParents = categories.Select(c => new CategorySelectVm { Id = c.Id, Name = c.Name }).ToList()
            };
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AdminCategoryEditVm model)
        {
            if (!ModelState.IsValid)
            {
                var cats = await _categoryService.GetAllAsync();
                model.AvailableParents = cats.Select(c => new CategorySelectVm { Id = c.Id, Name = c.Name }).ToList();
                return View(model);
            }

            await _categoryService.CreateAsync(new Category
            {
                Name = model.Name,
                Description = model.Description,
                ParentCategoryId = model.ParentCategoryId
            });

            TempData["Success"] = "Category created.";
            return RedirectToAction("Index");
        }

        public async Task<IActionResult> Edit(int id)
        {
            var category = await _categoryService.GetByIdAsync(id);
            if (category == null) return NotFound();

            var categories = await _categoryService.GetAllAsync();
            var model = new AdminCategoryEditVm
            {
                Id = category.Id,
                Name = category.Name,
                Description = category.Description,
                ParentCategoryId = category.ParentCategoryId,
                AvailableParents = categories.Where(c => c.Id != id).Select(c => new CategorySelectVm { Id = c.Id, Name = c.Name }).ToList()
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(AdminCategoryEditVm model)
        {
            if (!ModelState.IsValid)
            {
                var cats = await _categoryService.GetAllAsync();
                model.AvailableParents = cats.Where(c => c.Id != model.Id).Select(c => new CategorySelectVm { Id = c.Id, Name = c.Name }).ToList();
                return View(model);
            }

            var category = await _categoryService.GetByIdAsync(model.Id);
            if (category == null) return NotFound();

            category.Name = model.Name;
            category.Description = model.Description;
            category.ParentCategoryId = model.ParentCategoryId;
            await _categoryService.UpdateAsync(category);

            TempData["Success"] = "Category updated.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await _categoryService.DeleteAsync(id);
            TempData[result ? "Success" : "Error"] = result ? "Category deleted." : "Cannot delete category with products or subcategories.";
            return RedirectToAction("Index");
        }
    }
}
