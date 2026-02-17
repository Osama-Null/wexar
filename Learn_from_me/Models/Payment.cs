using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    public class Payment
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public Order Order { get; set; } = null!;
        public DateTime PaymentDate { get; set; }
        [Required, StringLength(100)]
        public string TransactionId { get; set; } = null!;
        [Required, StringLength(50)]
        public string Status { get; set; } = null!;

        [StringLength(100)]
        public string? UpOrderId { get; set; }

        [StringLength(100)]
        public string? UpRefundOrderId { get; set; }

        public ICollection<Refund> Refunds { get; set; } = new List<Refund>();
    }
}
