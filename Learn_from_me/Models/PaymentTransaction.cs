using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace OvensHug.Models
{
    public enum PaymentTransactionStatus
    {
        Initiated,
        Processing,
        Succeeded,
        Failed,
        Cancelled
    }

    public class PaymentTransaction
    {
        public int Id { get; set; }

        public int OrderId { get; set; }
        public Order Order { get; set; } = null!;

        [StringLength(100)]
        public string? ProviderTransactionId { get; set; }

        public int AttemptNumber { get; set; }

        [Precision(18, 3)]
        public decimal Amount { get; set; }

        public PaymentTransactionStatus Status { get; set; } = PaymentTransactionStatus.Initiated;

        [StringLength(50)]
        public string? FailureCode { get; set; }

        [StringLength(500)]
        public string? FailureMessage { get; set; }

        public string? GatewayResponse { get; set; }

        [StringLength(100)]
        public string? IdempotencyKey { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
    }
}
