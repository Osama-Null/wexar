using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// Request DTO for creating a delivery zone.
    /// </summary>
    public class DeliveryZoneCreateDTO
    {
        /// <summary>
        /// The governorate this zone applies to. Must be one of Kuwait's 6 governorates.
        /// </summary>
        [Required]
        [MaxLength(50)]
        public string Governorate { get; set; } = null!;

        /// <summary>
        /// List of areas covered by this zone. Required in AREA_BASED mode.
        /// Each area must be unique and non-blank.
        /// </summary>
        public List<string> Areas { get; set; } = new();

        /// <summary>
        /// Delivery fee in KWD. Must be >= 0.
        /// </summary>
        [Required]
        [Range(0, 999.999)]
        public decimal DeliveryFee { get; set; }

        /// <summary>
        /// Estimated delivery time in days. Must be >= 0.
        /// </summary>
        [Required]
        [Range(0, 30)]
        public int EstimatedDeliveryDays { get; set; }
    }

    /// <summary>
    /// Request DTO for updating a delivery zone.
    /// </summary>
    public class DeliveryZoneUpdateDTO
    {
        /// <summary>
        /// The governorate this zone applies to. Must be one of Kuwait's 6 governorates.
        /// </summary>
        [Required]
        [MaxLength(50)]
        public string Governorate { get; set; } = null!;

        /// <summary>
        /// List of areas covered by this zone.
        /// </summary>
        public List<string> Areas { get; set; } = new();

        /// <summary>
        /// Delivery fee in KWD. Must be >= 0.
        /// </summary>
        [Required]
        [Range(0, 999.999)]
        public decimal DeliveryFee { get; set; }

        /// <summary>
        /// Estimated delivery time in days. Must be >= 0.
        /// </summary>
        [Required]
        [Range(0, 30)]
        public int EstimatedDeliveryDays { get; set; }

        /// <summary>
        /// Whether this zone is active. Inactive zones are not used for matching
        /// and do not appear in public endpoints. Null means no change.
        /// </summary>
        public bool? IsActive { get; set; }
    }

    /// <summary>
    /// Request DTO for updating delivery configuration.
    /// </summary>
    public class DeliveryConfigUpdateDTO
    {
        /// <summary>
        /// Fee calculation mode: "GLOBAL_FEE" or "AREA_BASED".
        /// </summary>
        [Required]
        public string Mode { get; set; } = null!;

        /// <summary>
        /// Global fee in KWD. Required when Mode = "GLOBAL_FEE".
        /// </summary>
        [Range(0, 999.999)]
        public decimal? GlobalFee { get; set; }

        /// <summary>
        /// Behavior when no zone match is found: "ERROR" or "USE_DEFAULT".
        /// </summary>
        [Required]
        public string OnNotFound { get; set; } = null!;

        /// <summary>
        /// Default fee in KWD. Required when OnNotFound = "USE_DEFAULT".
        /// </summary>
        [Range(0, 999.999)]
        public decimal? DefaultFee { get; set; }

        /// <summary>
        /// Default estimated delivery days for global/default fee.
        /// </summary>
        [Range(0, 30)]
        public int DefaultEstimatedDeliveryDays { get; set; } = 1;
    }
}
