using System.ComponentModel.DataAnnotations;

namespace Wexar.ViewModels.Admin
{
    public class AdminDeliveryListVm
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public decimal Fee { get; set; }
        public bool IsActive { get; set; }
    }

    public class AdminDeliveryEditVm
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Name { get; set; } = null!;

        [StringLength(500)]
        public string? Description { get; set; }

        [Required]
        public decimal Fee { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
