using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    /// <summary>
    /// Delivery fee calculation mode.
    /// </summary>
    public enum DeliveryFeeMode
    {
        /// <summary>
        /// A single configured delivery fee applies to all addresses.
        /// DeliveryZones may still exist for display but do not affect pricing.
        /// </summary>
        GlobalFee = 0,

        /// <summary>
        /// Fee is determined by matching governorate only.
        /// All areas within a governorate share the same fee.
        /// </summary>
        GovernorateBased = 1,

        /// <summary>
        /// Fee is determined by matching (governorate + area) against zones.
        /// Individual areas can have their own fee override.
        /// </summary>
        AreaBased = 2
    }

    /// <summary>
    /// Behavior when no matching zone is found in AREA_BASED mode.
    /// </summary>
    public enum OnNotFoundBehavior
    {
        /// <summary>
        /// Return a 404 error with structured problem details.
        /// </summary>
        Error = 0,

        /// <summary>
        /// Return a configured default fee instead of an error.
        /// </summary>
        UseDefault = 1
    }

    /// <summary>
    /// System-wide delivery fee configuration. Only one record should exist.
    /// </summary>
    public class DeliveryConfig
    {
        public int Id { get; set; }

        /// <summary>
        /// The current delivery fee calculation mode.
        /// </summary>
        public DeliveryFeeMode Mode { get; set; } = DeliveryFeeMode.GlobalFee;

        /// <summary>
        /// The global delivery fee in KWD. Required when Mode = GlobalFee.
        /// </summary>
        public decimal GlobalFee { get; set; } = 1.500m;

        /// <summary>
        /// Behavior when no matching zone is found in AREA_BASED mode.
        /// </summary>
        public OnNotFoundBehavior OnNotFound { get; set; } = OnNotFoundBehavior.Error;

        /// <summary>
        /// Default delivery fee in KWD. Required when OnNotFound = UseDefault.
        /// </summary>
        public decimal DefaultFee { get; set; } = 2.000m;

        /// <summary>
        /// Default estimated delivery days when using global fee or default fee.
        /// </summary>
        public int DefaultEstimatedDeliveryDays { get; set; } = 1;

        /// <summary>
        /// When the configuration was last updated.
        /// </summary>
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
