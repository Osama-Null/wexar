namespace Wexar.ViewModels.StoreManager
{
    public class StoreDashboardVm
    {
        public int StoreId { get; set; }
        public string StoreName { get; set; } = null!;
        public int TotalProducts { get; set; }
        public int TotalOrders { get; set; }
        public int PendingOrders { get; set; }
        public decimal Revenue { get; set; }
        public int LowStockCount { get; set; }
        public int StaffCount { get; set; }
    }
}
