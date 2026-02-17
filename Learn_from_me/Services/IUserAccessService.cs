using System.Security.Claims;
using OvensHug.DTOs.ResponseDTOs;
using OvensHug.Models;

namespace OvensHug.Services
{
    public interface IUserAccessService
    {
        Task<bool> CanManageAsync(ApplicationUser actor, ApplicationUser target, string action);
        Task<bool> CanManageAsync(ClaimsPrincipal actor, ApplicationUser target, string action);
        Task EnsureCanManageAsync(ClaimsPrincipal actor, ApplicationUser target, string action);
        Task<UserAccessStatusDTO> GetAccessStatusAsync(string userId);
        Task ClearLockoutAfterPasswordResetAsync(ApplicationUser user);
        Task SetActiveStatusAsync(ApplicationUser target, bool isActive, ClaimsPrincipal actor);
        Task SetForcePasswordResetAsync(ApplicationUser target, bool force, ClaimsPrincipal actor);
        bool IsPrivilegedRole(IList<string> roles);
    }
}
