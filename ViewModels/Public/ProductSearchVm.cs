namespace Wexar.ViewModels.Public
{
    public class ProductSearchVm
    {
        public string? Query { get; set; }
        public int? CategoryId { get; set; }
        public int? StoreId { get; set; }
        public decimal? MinPrice { get; set; }
        public decimal? MaxPrice { get; set; }
        public string? Gender { get; set; }
        public string? SortBy { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 12;
    }
}
