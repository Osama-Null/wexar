using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wexar.Authorization;
using Wexar.Data;
using Wexar.Models;
using Wexar.ViewModels.Admin;

namespace Wexar.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Policy = Policies.ManageAll)]
    public class DeliveryController : Controller
    {
        private readonly ApplicationDbContext _context;

        public DeliveryController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var methods = await _context.DeliveryMethods
                .OrderBy(d => d.Fee)
                .Select(d => new AdminDeliveryListVm
                {
                    Id = d.Id, Name = d.Name, Description = d.Description,
                    Fee = d.Fee, IsActive = d.IsActive
                }).ToListAsync();

            return View(methods);
        }

        public IActionResult Create()
        {
            return View(new AdminDeliveryEditVm());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AdminDeliveryEditVm model)
        {
            if (!ModelState.IsValid) return View(model);

            _context.DeliveryMethods.Add(new DeliveryMethod
            {
                Name = model.Name,
                Description = model.Description,
                Fee = model.Fee,
                IsActive = model.IsActive
            });
            await _context.SaveChangesAsync();

            TempData["Success"] = "Delivery method created.";
            return RedirectToAction("Index");
        }

        public async Task<IActionResult> Edit(int id)
        {
            var method = await _context.DeliveryMethods.FindAsync(id);
            if (method == null) return NotFound();

            return View(new AdminDeliveryEditVm
            {
                Id = method.Id, Name = method.Name, Description = method.Description,
                Fee = method.Fee, IsActive = method.IsActive
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(AdminDeliveryEditVm model)
        {
            if (!ModelState.IsValid) return View(model);

            var method = await _context.DeliveryMethods.FindAsync(model.Id);
            if (method == null) return NotFound();

            method.Name = model.Name;
            method.Description = model.Description;
            method.Fee = model.Fee;
            method.IsActive = model.IsActive;
            await _context.SaveChangesAsync();

            TempData["Success"] = "Delivery method updated.";
            return RedirectToAction("Index");
        }
    }
}
