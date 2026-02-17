namespace OvensHug.DTOs.Shared
{
    public class ShippingAddressDTO
    {
        public string Governorate { get; set; } = null!;
        public string Area { get; set; } = null!;
        public string? Block { get; set; }
        public string? Street { get; set; }
        public string HouseNumber { get; set; } = null!;
        public string? AdditionalDetails { get; set; }
    }
}
