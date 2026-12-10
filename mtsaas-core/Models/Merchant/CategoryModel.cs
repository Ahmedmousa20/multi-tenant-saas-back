using System.ComponentModel.DataAnnotations;

namespace Core.Models.Merchant
{
    public class CategoryModel : TransactionEntityBaseModel
    {
        [StringLength(150)]
        [Required]
        public string Name { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;
    }
}
