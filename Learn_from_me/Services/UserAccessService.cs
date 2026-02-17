using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using OvensHug.DTOs.ResponseDTOs;
using OvensHug.Models;

namespace OvensHug.Services
{
    public class UserAccessService : IUserAccessService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly ISecurityAuditService _auditService;
        private readonly ILogger<UserAccessService> _logger;

        private static readonly HashSet<string> PrivilegedRoles = new(StringComparer.OrdinalIgnoreCase)
        {
            "Owner", "Developer", "BreakGlass"
        };

        private static readonly Dictionary<string, int> RoleHierarchy = new(StringComparer.OrdinalIgnoreCase)
        {
            { "BreakGlass", 0 },
            { "Owner", 1 },
            { "Developer", 1 },
            { "Admin", 2 },
            { "Employee", 3 },
            { "DeliveryAgent", 3 },
            { "User", 4 }
        };

        public UserAccessService(
            UserManager<ApplicationUser> userManager,
            RoleManager<ApplicationRole> roleManager,
            ISecurityAuditService auditService,
            ILogger<UserAccessService> logger)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _auditService = auditService;
            _logger = logger;
        }

        public async Task<bool> CanManageAsync(ApplicationUser actor, ApplicationUser target, string action)
        {
            var actorRoles = await _userManager.GetRolesAsync(actor);
            var targetRoles = await _userManager.GetRolesAsync(target);

            return EvaluateAccessRules(actorRoles, targetRoles);
        }

        public async Task<bool> CanManageAsync(ClaimsPrincipal actor, ApplicationUser target, string action)
        {
            var actorUser = await _userManager.GetUserAsync(actor);
            if (actorUser == null)
            {
                return false;
            }

            var actorRoles = await _userManager.GetRolesAsync(actorUser);
            var targetRoles = await _userManager.GetRolesAsync(target);

            var result = EvaluateAccessRules(actorRoles, targetRoles);

            if (!result && actor.HasClaim("Permission", "CanManageUsers"))
            {
                return !IsPrivilegedRole(targetRoles);
            }

            return result;
        }

        private bool EvaluateAccessRules(IList<string> actorRoles, IList<string> targetRoles)
        {
            var actorLevel = GetHighestPrivilegeLevel(actorRoles);
            var targetLevel = GetHighestPrivilegeLevel(targetRoles);

            if (actorLevel == int.MaxValue)
            {
                return false;
            }

            if (targetRoles.Any(r => r.Equals("BreakGlass", StringComparison.OrdinalIgnoreCase)))
            {
                return actorRoles.Any(r => r.Equals("BreakGlass", StringComparison.OrdinalIgnoreCase));
            }

            if (targetRoles.Any(r => r.Equals("Owner", StringComparison.OrdinalIgnoreCase) ||
                                     r.Equals("Developer", StringComparison.OrdinalIgnoreCase)))
            {
                return actorRoles.Any(r => r.Equals("BreakGlass", StringComparison.OrdinalIgnoreCase));
            }

            if (actorRoles.Any(r => r.Equals("BreakGlass", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            if (actorRoles.Any(r => r.Equals("Owner", StringComparison.OrdinalIgnoreCase) ||
                                    r.Equals("Developer", StringComparison.OrdinalIgnoreCase)))
            {
                return targetLevel >= 2;
            }

            return false;
        }

        public async Task EnsureCanManageAsync(ClaimsPrincipal actor, ApplicationUser target, string action)
        {
            var canManage = await CanManageAsync(actor, target, action);
            if (!canManage)
            {
                var actorUserId = actor.FindFirstValue(ClaimTypes.NameIdentifier);
                var actorEmail = actor.FindFirstValue(ClaimTypes.Email);

                await _auditService.LogAsync(new SecurityAuditEvent
                {
                    ActorUserId = actorUserId,
                    ActorEmail = actorEmail,
                    TargetUserId = target.Id,
                    TargetEmail = target.Email,
                    Action = action,
                    Result = AuditResult.Denied,
                    Severity = AuditSeverity.High,
                    Controller = "Admin",
                    Category = "Admin"
                });

                throw new ForbiddenException($"You do not have permission to {action} this user.");
            }
        }

        public async Task<UserAccessStatusDTO> GetAccessStatusAsync(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                throw new KeyNotFoundException($"User with ID {userId} not found.");
            }

            var roles = await _userManager.GetRolesAsync(user);

            return new UserAccessStatusDTO
            {
                UserId = user.Id,
                Email = user.Email ?? string.Empty,
                IsActive = user.IsActive,
                IsLockedOut = await _userManager.IsLockedOutAsync(user),
                LockoutEnd = user.LockoutEnd,
                ForcePasswordReset = user.ForcePasswordReset,
                EmailConfirmed = user.EmailConfirmed,
                Roles = roles.ToList(),
                IsPrivileged = IsPrivilegedRole(roles),
                MfaEnabled = user.MfaEnabled
            };
        }

        public async Task ClearLockoutAfterPasswordResetAsync(ApplicationUser user)
        {
            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);
            user.ForcePasswordReset = false;
            await _userManager.UpdateAsync(user);

            _logger.LogInformation("Lockout cleared for user {UserId} after password reset", user.Id);
        }

        public async Task SetActiveStatusAsync(ApplicationUser target, bool isActive, ClaimsPrincipal actor)
        {
            await EnsureCanManageAsync(actor, target, isActive ? "activate" : "deactivate");

            var previousValue = target.IsActive;
            target.IsActive = isActive;
            await _userManager.UpdateAsync(target);

            var actorUserId = actor.FindFirstValue(ClaimTypes.NameIdentifier);
            var actorEmail = actor.FindFirstValue(ClaimTypes.Email);

            await _auditService.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = actorUserId,
                ActorEmail = actorEmail,
                TargetUserId = target.Id,
                TargetEmail = target.Email,
                Action = isActive ? "UserActivated" : "UserDeactivated",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Medium,
                Controller = "Admin",
                Category = "Admin",
                MetadataJson = System.Text.Json.JsonSerializer.Serialize(new
                {
                    PreviousValue = previousValue,
                    NewValue = isActive
                })
            });

            _logger.LogInformation(
                "User {TargetUserId} {Action} by {ActorUserId}",
                target.Id,
                isActive ? "activated" : "deactivated",
                actorUserId);
        }

        public async Task SetForcePasswordResetAsync(ApplicationUser target, bool force, ClaimsPrincipal actor)
        {
            await EnsureCanManageAsync(actor, target, "set force password reset");

            var previousValue = target.ForcePasswordReset;
            target.ForcePasswordReset = force;
            await _userManager.UpdateAsync(target);

            var actorUserId = actor.FindFirstValue(ClaimTypes.NameIdentifier);
            var actorEmail = actor.FindFirstValue(ClaimTypes.Email);

            await _auditService.LogAsync(new SecurityAuditEvent
            {
                ActorUserId = actorUserId,
                ActorEmail = actorEmail,
                TargetUserId = target.Id,
                TargetEmail = target.Email,
                Action = "ForcePasswordResetSet",
                Result = AuditResult.Success,
                Severity = AuditSeverity.Medium,
                Controller = "Admin",
                Category = "Admin",
                MetadataJson = System.Text.Json.JsonSerializer.Serialize(new
                {
                    PreviousValue = previousValue,
                    NewValue = force
                })
            });

            _logger.LogInformation(
                "Force password reset {Action} for user {TargetUserId} by {ActorUserId}",
                force ? "enabled" : "disabled",
                target.Id,
                actorUserId);
        }

        public bool IsPrivilegedRole(IList<string> roles)
        {
            return roles.Any(r => PrivilegedRoles.Contains(r));
        }

        private static int GetHighestPrivilegeLevel(IList<string> roles)
        {
            var minLevel = int.MaxValue;
            foreach (var role in roles)
            {
                if (RoleHierarchy.TryGetValue(role, out var level) && level < minLevel)
                {
                    minLevel = level;
                }
            }
            return minLevel;
        }
    }
}
