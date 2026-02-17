using Microsoft.AspNetCore.Authorization;

namespace OvensHug.Authorization
{
    /// <summary>
    /// Authorization requirement for user management operations.
    /// Used with resource-based authorization where the resource is the target ApplicationUser.
    /// </summary>
    public class UserManagementRequirement : IAuthorizationRequirement
    {
        public string Action { get; }

        public UserManagementRequirement(string action)
        {
            Action = action;
        }

        public static class Actions
        {
            public const string View = "View";
            public const string Update = "Update";
            public const string Deactivate = "Deactivate";
            public const string ForceReset = "ForceReset";
            public const string ChangeRole = "ChangeRole";
        }
    }
}
