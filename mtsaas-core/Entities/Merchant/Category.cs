using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Entities.Merchant
{
    [Table("categories")]
    public class Category : TenantEntityBase
    {
        [StringLength(150)]
        [Required]
        public string Name { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        // A sub category points to its main category. Only two levels: a main category has no parent,
        // and a sub category has no sub categories. Products go to a category that has no sub categories.
        public int? ParentId { get; set; }
        public Category? Parent { get; set; }
        public List<Category> Children { get; set; } = new List<Category>();
    }
}
