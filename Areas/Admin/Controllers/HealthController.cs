using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wexar.Authorization;
using Wexar.Data;
using Wexar.ViewModels.Admin;

namespace Wexar.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Policy = Policies.ManageAll)]
    public class HealthController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _env;

        public HealthController(ApplicationDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        public async Task<IActionResult> Index()
        {
            bool dbConnected;
            try
            {
                dbConnected = await _context.Database.CanConnectAsync();
            }
            catch
            {
                dbConnected = false;
            }

            var model = new AdminHealthVm
            {
                DatabaseConnected = dbConnected,
                DatabaseName = _context.Database.GetDbConnection().Database,
                UserCount = dbConnected ? await _context.Users.CountAsync() : 0,
                StoreCount = dbConnected ? await _context.Stores.CountAsync() : 0,
                ProductCount = dbConnected ? await _context.Products.CountAsync() : 0,
                OrderCount = dbConnected ? await _context.Orders.CountAsync() : 0,
                RoleCount = dbConnected ? await _context.Roles.CountAsync() : 0,
                PermissionCount = dbConnected ? await _context.Permissions.CountAsync() : 0,
                RuntimeVersion = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
                Environment = _env.EnvironmentName,
                ServerTime = DateTime.UtcNow
            };

            return View(model);
        }
    }
}
