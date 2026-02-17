namespace Wexar.ViewModels.Admin
{
    public class AdminOverviewVm
    {
        public int TotalUsers { get; set; }
        public int TotalStores { get; set; }
        public int ActiveStores { get; set; }
        public int TotalProducts { get; set; }
        public int TotalOrders { get; set; }
        public int PendingOrders { get; set; }
        public decimal TotalRevenue { get; set; }
        public List<RecentOrderVm> RecentOrders { get; set; } = new();
        public List<TopStoreVm> TopStores { get; set; } = new();
    }

    public class RecentOrderVm
    {
        public int Id { get; set; }
        public string CustomerName { get; set; } = null!;
        public string Status { get; set; } = null!;
        public decimal TotalAmount { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class TopStoreVm
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public int OrderCount { get; set; }
        public decimal Revenue { get; set; }
    }
}
