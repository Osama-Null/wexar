using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    /// <summary>
    /// Represents a delivery pricing zone. A zone covers one governorate and
    /// optionally a set of areas within that governorate. In AREA_BASED mode,
    /// each (governorate, area) combination must belong to exactly one active zone.
    /// </summary>
    public class DeliveryZone
    {
        public int Id { get; set; }

        /// <summary>
        /// The governorate this zone applies to. Must be one of Kuwait's 6 governorates.
        /// Stored in canonical form (e.g., "Capital", "Hawalli").
        /// </summary>
        [Required]
        [MaxLength(50)]
        public string Governorate { get; set; } = null!;

        /// <summary>
        /// Delivery fee in KWD (3 decimal places).
        /// </summary>
        public decimal DeliveryFee { get; set; }

        /// <summary>
        /// Estimated delivery time in days (0 = same day).
        /// </summary>
        public int EstimatedDeliveryDays { get; set; }

        /// <summary>
        /// Whether this zone is active. Inactive zones are not used for matching
        /// but are kept for historical reference.
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// When the zone was created.
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// When the zone was last updated.
        /// </summary>
        public DateTime? UpdatedAt { get; set; }

        /// <summary>
        /// Areas covered by this zone. In GLOBAL_FEE mode, this may be empty.
        /// </summary>
        public ICollection<DeliveryZoneArea> Areas { get; set; } = new List<DeliveryZoneArea>();
    }

    /// <summary>
    /// Represents an area within a delivery zone. Each area belongs to exactly
    /// one zone and is used for matching in AREA_BASED mode.
    /// </summary>
    public class DeliveryZoneArea
    {
        public int Id { get; set; }

        public int DeliveryZoneId { get; set; }
        public DeliveryZone DeliveryZone { get; set; } = null!;

        /// <summary>
        /// The area name (e.g., "Salmiya", "Sharq"). Stored as provided but
        /// matched case-insensitively after trimming.
        /// </summary>
        [Required]
        [MaxLength(100)]
        public string AreaName { get; set; } = null!;

        /// <summary>
        /// Normalized area name for matching (lowercase, trimmed).
        /// </summary>
        [Required]
        [MaxLength(100)]
        public string AreaNameNormalized { get; set; } = null!;

        /// <summary>
        /// Optional area-specific delivery fee override.
        /// When set, this fee is used instead of the zone's fee in AREA_BASED mode.
        /// When null, the zone's DeliveryFee is used.
        /// </summary>
        public decimal? AreaFee { get; set; }

        /// <summary>
        /// Optional area-specific estimated delivery days override.
        /// When null, the zone's EstimatedDeliveryDays is used.
        /// </summary>
        public int? AreaEstimatedDeliveryDays { get; set; }
    }
}
