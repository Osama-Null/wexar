using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// Request payload for partially updating a saved address. All properties
    /// are optional. When a property is null the existing value will be
    /// retained on the entity. This allows clients to update only the
    /// fields they wish to change.
    /// </summary>
    public class AddressUpdateDTO
    {
        public string? Governorate { get; set; }
        public string? Area { get; set; }
        public string? Block { get; set; }
        public string? Street { get; set; }
        public string? HouseNumber { get; set; }
        public string? AdditionalDetails { get; set; }

        [Phone(ErrorMessage = "Invalid phone number format")]
        [StringLength(8, MinimumLength = 8, ErrorMessage = "Phone number must be exactly 8 digits")]
        [RegularExpression(@"^[965]\d{7}$", ErrorMessage = "Phone number must be 8 digits starting with 9, 6, or 5")]
        public string? PhoneNumber { get; set; }
    }
}