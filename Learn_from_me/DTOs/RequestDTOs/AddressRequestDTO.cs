using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// Request payload for creating or updating a saved address.  Does not
    /// include the customer identifier since it is derived from the
    /// authenticated user.
    /// </summary>
    public class AddressRequestDTO
    {
        public string Governorate { get; set; } = null!;
        public string Area { get; set; } = null!;
        public string? Block { get; set; }
        public string? Street { get; set; }
        public string HouseNumber { get; set; } = null!;
        public string? AdditionalDetails { get; set; }

        [Phone(ErrorMessage = "Invalid phone number format")]
        [StringLength(8, MinimumLength = 8, ErrorMessage = "Phone number must be exactly 8 digits")]
        [RegularExpression(@"^[965]\d{7}$", ErrorMessage = "Phone number must be 8 digits starting with 9, 6, or 5")]
        public string? PhoneNumber { get; set; }
    }
}
