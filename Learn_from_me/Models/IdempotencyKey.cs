using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace OvensHug.Models
{
    /// <summary>
    /// Stores idempotency keys used to prevent duplicate order submissions.
    /// When a client includes an Idempotency-Key header on an order creation
    /// request, this table ensures the same order is not processed twice.  The
    /// key maps to the order identifier that was originally created.
    /// </summary>
    [Index(nameof(Key), IsUnique = true)]
    public class IdempotencyKey
    {
        public int Id { get; set; }  // small surrogate PK
        [Required, StringLength(200)]
        public string Key { get; set; } = null!;
        public int? OrderId { get; set; }
        public Order? Order { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
