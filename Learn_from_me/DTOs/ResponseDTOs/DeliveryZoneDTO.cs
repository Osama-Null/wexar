namespace OvensHug.DTOs.ResponseDTOs
{
    /// <summary>
    /// Response DTO for a delivery zone.
    /// </summary>
    public class DeliveryZoneDTO
    {
        public int Id { get; set; }
        public string Governorate { get; set; } = null!;
        
        /// <summary>
        /// Areas with optional fee overrides. Use this for detailed area info.
        /// </summary>
        public List<DeliveryAreaDTO> Areas { get; set; } = new();
        
        /// <summary>
        /// Default delivery fee for this zone (governorate).
        /// Individual areas may override this in AREA_BASED mode.
        /// </summary>
        public decimal DeliveryFee { get; set; }
        public int EstimatedDeliveryDays { get; set; }
        public bool IsActive { get; set; }
    }

    /// <summary>
    /// Response DTO for a delivery area within a zone.
    /// </summary>
    public class DeliveryAreaDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        
        /// <summary>
        /// Area-specific fee override. Null means use zone's default fee.
        /// </summary>
        public decimal? AreaFee { get; set; }
        
        /// <summary>
        /// Area-specific delivery days override. Null means use zone's default.
        /// </summary>
        public int? AreaEstimatedDeliveryDays { get; set; }
        
        /// <summary>
        /// The effective fee for this area (either AreaFee or zone's DeliveryFee).
        /// </summary>
        public decimal EffectiveFee { get; set; }
        
        /// <summary>
        /// The effective delivery days for this area.
        /// </summary>
        public int EffectiveDeliveryDays { get; set; }
    }

    /// <summary>
    /// Response DTO for delivery fee calculation.
    /// </summary>
    public class DeliveryFeeCalculationDTO
    {
        /// <summary>
        /// The calculation mode used.
        /// </summary>
        public string Mode { get; set; } = null!;

        /// <summary>
        /// The calculated delivery fee in KWD.
        /// </summary>
        public decimal DeliveryFee { get; set; }

        /// <summary>
        /// Estimated delivery time in days.
        /// </summary>
        public int EstimatedDeliveryDays { get; set; }

        /// <summary>
        /// The ID of the matched zone (null when using global fee or default fee).
        /// </summary>
        public int? MatchedZoneId { get; set; }
    }

    /// <summary>
    /// Response DTO for delivery configuration.
    /// </summary>
    public class DeliveryConfigDTO
    {
        /// <summary>
        /// Current fee calculation mode.
        /// </summary>
        public string Mode { get; set; } = null!;

        /// <summary>
        /// Global fee in KWD (used when Mode = GLOBAL_FEE).
        /// </summary>
        public decimal GlobalFee { get; set; }

        /// <summary>
        /// Behavior when no zone match is found in AREA_BASED mode.
        /// </summary>
        public string OnNotFound { get; set; } = null!;

        /// <summary>
        /// Default fee in KWD (used when OnNotFound = USE_DEFAULT).
        /// </summary>
        public decimal DefaultFee { get; set; }

        /// <summary>
        /// Default estimated delivery days for global/default fee.
        /// </summary>
        public int DefaultEstimatedDeliveryDays { get; set; }

        /// <summary>
        /// When the configuration was last updated.
        /// </summary>
        public DateTime UpdatedAt { get; set; }
    }
}
