namespace Wexar.ViewModels.Public
{
    public class StoreCardVm
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public string? LogoUrl { get; set; }
        public int ProductCount { get; set; }
    }
}
