using System.ComponentModel.DataAnnotations;

namespace Wexar.ViewModels.StoreManager
{
    public class ShopRegisterVm
    {
        [Required]
        [StringLength(200)]
        [Display(Name = "Store Name")]
        public string Name { get; set; } = null!;

        [StringLength(1000)]
        public string? Description { get; set; }

        [StringLength(500)]
        [Display(Name = "Logo URL")]
        public string? LogoUrl { get; set; }

        [StringLength(500)]
        [Display(Name = "Website URL")]
        [Url]
        public string? WebsiteUrl { get; set; }
    }

    public class ShopEditVm
    {
        public int Id { get; set; }

        [Required]
        [StringLength(200)]
        [Display(Name = "Store Name")]
        public string Name { get; set; } = null!;

        [StringLength(1000)]
        public string? Description { get; set; }

        [StringLength(500)]
        [Display(Name = "Logo URL")]
        public string? LogoUrl { get; set; }

        [StringLength(500)]
        [Display(Name = "Website URL")]
        [Url]
        public string? WebsiteUrl { get; set; }

        public bool IsActive { get; set; }
        public bool IsApproved { get; set; }
    }
}
