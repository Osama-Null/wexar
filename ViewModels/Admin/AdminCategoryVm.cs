using System.ComponentModel.DataAnnotations;

namespace Wexar.ViewModels.Admin
{
    public class AdminCategoryListVm
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public string? ParentCategoryName { get; set; }
        public int ProductCount { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class AdminCategoryEditVm
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Name { get; set; } = null!;

        [StringLength(500)]
        public string? Description { get; set; }

        [Display(Name = "Parent Category")]
        public int? ParentCategoryId { get; set; }

        public List<CategorySelectVm> AvailableParents { get; set; } = new();
    }

    public class CategorySelectVm
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
    }
}
