using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Entities.Merchant
{
    [Table("products")]
    public class Product : TenantEntityBase
    {
        [StringLength(200)]
        [Required]
        public string Name { get; set; } = string.Empty;

        [StringLength(4000)]
        public string? Description { get; set; }

        [Column(TypeName = "numeric(10,2)")]
        public decimal Price { get; set; }

        public int CategoryId { get; set; }
        public Category? Category { get; set; }

        // Merchant only. Never part of a public DTO.
        public int StockQuantity { get; set; }

        public bool IsActive { get; set; } = true;

        public List<ProductImage> Images { get; set; } = new List<ProductImage>();
    }
}
