using System.ComponentModel.DataAnnotations;

namespace Core.Models.Merchant
{
    // A sub category, edited inside its main category (add / rename / remove)
    public class SubCategoryModel
    {
        // null = a new sub category
        public int? Id { get; set; }

        [StringLength(150)]
        [Required]
        public string Name { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        // Read only: a sub category that has products cannot be removed
        public int ProductsCount { get; set; }

        // The categories under this one (third level). null = leave them as they are;
        // a list = the full new list. A third level category has no categories under it.
        public List<SubCategoryModel>? SubCategories { get; set; }
    }
}
