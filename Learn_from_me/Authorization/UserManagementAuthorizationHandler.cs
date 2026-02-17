using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using OvensHug.Models;
using OvensHug.Services;
using System.Security.Claims;

namespace OvensHug.Authorization
{
    /// <summary>
    /// Resource-based authorization handler for user management operations.
    /// Uses IUserAccessService to determine if the actor can manage the target user.
    /// </summary>
    public class UserManagementAuthorizationHandler : AuthorizationHandler<UserManagementRequirement, ApplicationUser>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IUserAccessService _userAccessService;

        public UserManagementAuthorizationHandler(
            UserManager<ApplicationUser> userManager,
            IUserAccessService userAccessService)
        {
            _userManager = userManager;
            _userAccessService = userAccessService;
        }

        protected override async Task HandleRequirementAsync(
            AuthorizationHandlerContext context,
            UserManagementRequirement requirement,
            ApplicationUser targetUser)
        {
            if (context.User?.Identity == null || !context.User.Identity.IsAuthenticated)
            {
                return;
            }

            var actorId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(actorId))
            {
                return;
            }

            var actor = await _userManager.FindByIdAsync(actorId);
            if (actor == null)
            {
                return;
            }

            var canManage = await _userAccessService.CanManageAsync(actor, targetUser, requirement.Action);
            if (canManage)
            {
                context.Succeed(requirement);
            }
        }
    }
}
