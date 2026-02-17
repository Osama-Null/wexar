using System.ComponentModel.DataAnnotations;

namespace OvensHug.Models
{
    public class AuditLog
    {
        public int Id { get; set; }
        [Required, StringLength(50)]
        public string EntityName { get; set; } = null!;
        [Required, StringLength(100)]
        public string Action { get; set; } = null!;
        public DateTime Timestamp { get; set; }
        public string? UserId { get; set; }
        public ApplicationUser? User { get; set; }
    }
}
