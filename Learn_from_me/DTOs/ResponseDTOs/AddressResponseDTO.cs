namespace OvensHug.DTOs.ResponseDTOs
{
    /// <summary>
    /// Response DTO for saved addresses.  Includes identifier and all fields.
    /// </summary>
    public class AddressResponseDTO
    {
        public int Id { get; set; }
        public string Governorate { get; set; } = null!;
        public string Area { get; set; } = null!;
        public string? Block { get; set; }
        public string? Street { get; set; }
        public string HouseNumber { get; set; } = null!;
        public string? AdditionalDetails { get; set; }
        public string? PhoneNumber { get; set; }
    }
}
