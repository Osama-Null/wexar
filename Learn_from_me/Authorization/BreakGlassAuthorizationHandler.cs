using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace OvensHug.Authorization
{
    /// <summary>
    /// Global authorization handler that succeeds ALL requirements for BreakGlass users.
    /// BreakGlass access is intended for emergency administrative access and should be
    /// tightly controlled and audited.
    /// </summary>
    public sealed class BreakGlassAuthorizationHandler : IAuthorizationHandler
    {
        private readonly ILogger<BreakGlassAuthorizationHandler> _logger;

        public BreakGlassAuthorizationHandler(ILogger<BreakGlassAuthorizationHandler> logger)
        {
            _logger = logger;
        }

        public Task HandleAsync(AuthorizationHandlerContext context)
        {
            if (context.User?.Identity == null || !context.User.Identity.IsAuthenticated)
            {
                return Task.CompletedTask;
            }

            var isBreakGlassRole = context.User.IsInRole("BreakGlass");
            var hasBreakGlassClaim = context.User.HasClaim(c => c.Type == "breakglass" && c.Value == "true");

            if (isBreakGlassRole || hasBreakGlassClaim)
            {
                var userId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var userName = context.User.Identity.Name ?? "Unknown";

                _logger.LogInformation(
                    "BreakGlass bypass activated for user {UserId} ({UserName}). " +
                    "Succeeding {RequirementCount} pending requirements.",
                    userId,
                    userName,
                    context.PendingRequirements.Count());

                foreach (var requirement in context.PendingRequirements.ToList())
                {
                    context.Succeed(requirement);
                }
            }

            return Task.CompletedTask;
        }
    }
}
