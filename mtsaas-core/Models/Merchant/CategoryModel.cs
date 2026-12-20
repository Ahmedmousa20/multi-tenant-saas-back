using System.ComponentModel.DataAnnotations;

namespace Core.Models.Merchant
{
    public class CategoryModel : TransactionEntityBaseModel
    {
        [StringLength(150)]
        [Required]
        public string Name { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        // Read only: the main category of a sub category; null for a main category.
        // Sub categories are added, renamed and removed through SubCategories of their main category.
        public int? ParentId { get; set; }

        // The sub categories of a main category. null = leave them as they are;
        // a list = the full new list (rows without an id are added, missing rows are removed).
        public List<SubCategoryModel>? SubCategories { get; set; }

        // Read only
        public string? ParentName { get; set; }
        public int SubCategoriesCount { get; set; }
    }
}
