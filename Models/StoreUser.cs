using System.ComponentModel.DataAnnotations;

namespace Wexar.Models
{
    public class StoreUser
    {
        public int StoreId { get; set; }
        public Store Store { get; set; } = null!;

        public string UserId { get; set; } = null!;
        public ApplicationUser User { get; set; } = null!;

        public StoreRole StoreRole { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public enum StoreRole
    {
        Owner = 1,
        Manager = 2,
        Employee = 3
    }
}
