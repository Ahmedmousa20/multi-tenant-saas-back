using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Entities.Merchant
{
    // The file itself is on the server disk: uploads/{tenant_id}/{file_name}
    [Table("product_images")]
    public class ProductImage : TenantEntityBase
    {
        public int ProductId { get; set; }
        public Product? Product { get; set; }

        [StringLength(100)]
        [Required]
        public string FileName { get; set; } = string.Empty;

        public int SortOrder { get; set; }
    }
}
