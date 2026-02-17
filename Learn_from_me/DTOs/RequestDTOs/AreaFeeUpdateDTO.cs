using System.ComponentModel.DataAnnotations;

namespace OvensHug.DTOs.RequestDTOs
{
    /// <summary>
    /// Request DTO for updating area-specific fee overrides.
    /// </summary>
    public class AreaFeeUpdateDTO
    {
        /// <summary>
        /// Area-specific fee override. Null = use zone default.
        /// </summary>
        [Range(0, 999.999, ErrorMessage = "AreaFee must be between 0 and 999.999")]
        public decimal? AreaFee { get; set; }

        /// <summary>
        /// Area-specific estimated delivery days override. Null = use zone default.
        /// </summary>
        [Range(0, 30, ErrorMessage = "AreaEstimatedDeliveryDays must be between 0 and 30")]
        public int? AreaEstimatedDeliveryDays { get; set; }
    }
}
