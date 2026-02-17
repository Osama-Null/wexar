using Microsoft.AspNetCore.Authorization;

namespace OvensHug.Authorization
{
    /// <summary>
    /// Authorization requirement that checks whether the current user possesses a
    /// given permission.  Permissions are defined in the database and assigned
    /// to roles via the RolePermission entity.
    /// </summary>
    public class PermissionRequirement : IAuthorizationRequirement
    {
        public string PermissionName { get; }
        public PermissionRequirement(string permissionName)
        {
            PermissionName = permissionName;
        }
    }
}
