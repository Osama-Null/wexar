using System.ComponentModel.DataAnnotations;

namespace Wexar.ViewModels.StoreManager
{
    public class StoreStaffListVm
    {
        public string UserId { get; set; } = null!;
        public string FullName { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string StoreRole { get; set; } = null!;
        public bool IsActive { get; set; }
        public DateTime JoinedAt { get; set; }
    }

    public class StaffInviteVm
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = null!;

        [Required]
        [Display(Name = "Store Role")]
        public string StoreRole { get; set; } = "Employee";
    }

    public class StaffEditVm
    {
        public string UserId { get; set; } = null!;
        public string FullName { get; set; } = null!;

        [Required]
        [Display(Name = "Store Role")]
        public string StoreRole { get; set; } = null!;

        public bool IsActive { get; set; }
    }
}
