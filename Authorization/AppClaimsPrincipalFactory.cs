using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Wexar.Data;
using Wexar.Models;

namespace Wexar.Authorization
{
    public class AppClaimsPrincipalFactory : UserClaimsPrincipalFactory<ApplicationUser, ApplicationRole>
    {
        private readonly ApplicationDbContext _context;

        public AppClaimsPrincipalFactory(
            UserManager<ApplicationUser> userManager,
            RoleManager<ApplicationRole> roleManager,
            IOptions<IdentityOptions> options,
            ApplicationDbContext context)
            : base(userManager, roleManager, options)
        {
            _context = context;
        }

        protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
        {
            var identity = await base.GenerateClaimsAsync(user);

            var roles = await UserManager.GetRolesAsync(user);
            var roleIds = await _context.Roles
                .Where(r => roles.Contains(r.Name!))
                .Select(r => r.Id)
                .ToListAsync();

            var permissions = await _context.RolePermissions
                .Where(rp => roleIds.Contains(rp.RoleId))
                .Include(rp => rp.Permission)
                .Select(rp => rp.Permission.Name)
                .Distinct()
                .ToListAsync();

            foreach (var permission in permissions)
            {
                identity.AddClaim(new Claim("Permission", permission));
            }

            var storeUsers = await _context.Set<StoreUser>()
                .Where(su => su.UserId == user.Id && su.IsActive)
                .Select(su => new { su.StoreId, su.StoreRole })
                .ToListAsync();

            foreach (var su in storeUsers)
            {
                identity.AddClaim(new Claim("StoreId", su.StoreId.ToString()));
                identity.AddClaim(new Claim("StoreRole", su.StoreRole.ToString()));
            }

            return identity;
        }
    }
}
