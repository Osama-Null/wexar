using System.ComponentModel.DataAnnotations;
using OvensHug.Models;

namespace OvensHug.DTOs.RequestDTOs
{
    public class RefundRequestDTO : IValidatableObject
    {
        /// <summary>
        /// Type of refund to issue.
        /// ProductRefund: refunds order.Subtotal only (excludes delivery fee)
        /// FullRefund: refunds order.TotalAmount (requires order not to be Delivered)
        /// CustomRefund: refunds a custom amount (Owner role only)
        /// </summary>
        [Required]
        public RefundType RefundType { get; set; }

        /// <summary>
        /// Custom refund amount. Required only for CustomRefund type.
        /// Must be between 0.001 and 999999.999 KWD.
        /// For delivered orders, cannot exceed remaining subtotal (no delivery fee refund).
        /// </summary>
        [Range(0.001, 999999.999)]
        public decimal? CustomAmount { get; set; }

        [MaxLength(500)]
        public string? Reason { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (RefundType == RefundType.CustomRefund)
            {
                if (!CustomAmount.HasValue)
                {
                    yield return new ValidationResult(
                        "CustomAmount is required for CustomRefund type.",
                        new[] { nameof(CustomAmount) });
                }
                else if (CustomAmount.Value <= 0)
                {
                    yield return new ValidationResult(
                        "CustomAmount must be greater than 0.",
                        new[] { nameof(CustomAmount) });
                }
            }
            else if (CustomAmount.HasValue)
            {
                yield return new ValidationResult(
                    "CustomAmount should only be provided for CustomRefund type.",
                    new[] { nameof(CustomAmount) });
            }
        }
    }
}
