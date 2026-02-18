using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace Wexar.ViewModels.Admin
{
    public class AdminShopListVm
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string? LogoUrl { get; set; }
        public bool IsActive { get; set; }
        public bool IsApproved { get; set; }
        public string? ManagerName { get; set; }
        public int ProductCount { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class AdminShopDetailsVm
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public string? LogoUrl { get; set; }
        public string? WebsiteUrl { get; set; }
        public bool IsActive { get; set; }
        public bool IsApproved { get; set; }
        public string? ManagerName { get; set; }
        public string? ManagerEmail { get; set; }
        public int ProductCount { get; set; }
        public int StaffCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<AdminShopProductVm> Products { get; set; } = new();
    }

    public class AdminShopEditVm
    {
        public int Id { get; set; }

        [Required]
        [StringLength(200)]
        public string Name { get; set; } = null!;

        [StringLength(1000)]
        public string? Description { get; set; }

        public string? LogoUrl { get; set; }

        [Display(Name = "Shop Logo")]
        public IFormFile? LogoFile { get; set; }

        [StringLength(500)]
        public string? WebsiteUrl { get; set; }

        public bool IsActive { get; set; }
        public bool IsApproved { get; set; }
    }

    public class AdminShopCreateVm
    {
        [Required]
        [StringLength(200)]
        [Display(Name = "Shop Name")]
        public string Name { get; set; } = null!;

        [StringLength(1000)]
        public string? Description { get; set; }

        [Display(Name = "Shop Logo")]
        public IFormFile? LogoFile { get; set; }

        [StringLength(500)]
        [Display(Name = "Website URL")]
        public string? WebsiteUrl { get; set; }

        [Display(Name = "Assign Manager")]
        public string? ManagerUserId { get; set; }

        [Display(Name = "Auto-approve")]
        public bool IsApproved { get; set; } = true;

        public List<AdminShopProductCreateVm> Products { get; set; } = new();
        public List<ManagerSelectVm> AvailableManagers { get; set; } = new();
        public List<CategorySelectVm> AvailableCategories { get; set; } = new();
    }

    public class AdminShopProductCreateVm
    {
        [Required]
        [StringLength(200)]
        public string Name { get; set; } = null!;

        [StringLength(2000)]
        public string? Description { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Please select a category.")]
        [Display(Name = "Category")]
        public int CategoryId { get; set; }

        [Required]
        [Range(0.001, double.MaxValue, ErrorMessage = "Price must be greater than zero.")]
        public decimal Price { get; set; }

        [StringLength(100)]
        public string? Brand { get; set; }

        [StringLength(50)]
        public string? Size { get; set; }

        [StringLength(50)]
        public string? Color { get; set; }

        [StringLength(20)]
        public string? Gender { get; set; }

        [StringLength(50)]
        public string? Material { get; set; }

        [Display(Name = "Initial Stock")]
        [Range(0, int.MaxValue)]
        public int InitialStock { get; set; } = 0;

        [Display(Name = "Product Images")]
        public List<IFormFile>? ProductImages { get; set; }
    }

    public class AdminShopProductVm
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string? CategoryName { get; set; }
        public decimal Price { get; set; }
        public bool IsAvailable { get; set; }
    }

    public class ManagerSelectVm
    {
        public string UserId { get; set; } = null!;
        public string DisplayName { get; set; } = null!;
    }

}
