namespace Wexar.ViewModels.Admin
{
    public class AdminHealthVm
    {
        public bool DatabaseConnected { get; set; }
        public string DatabaseName { get; set; } = null!;
        public int UserCount { get; set; }
        public int StoreCount { get; set; }
        public int ProductCount { get; set; }
        public int OrderCount { get; set; }
        public int RoleCount { get; set; }
        public int PermissionCount { get; set; }
        public string RuntimeVersion { get; set; } = null!;
        public string Environment { get; set; } = null!;
        public DateTime ServerTime { get; set; }
    }
}
