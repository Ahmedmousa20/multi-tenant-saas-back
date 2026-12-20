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

        // The merchant's own product code. Unique in the store when set.
        [StringLength(64)]
        public string? Sku { get; set; }

        [Column(TypeName = "numeric(10,2)")]
        public decimal Price { get; set; }

        // What one piece costs the store. Merchant only, used by the profitability page.
        [Column(TypeName = "numeric(10,2)")]
        public decimal UnitCost { get; set; }

        public int CategoryId { get; set; }
        public Category? Category { get; set; }

        // Merchant only. Never part of a public DTO.
        public int StockQuantity { get; set; }

        // false = archived ("مؤرشف"): hidden from the storefront and from the product list of a new order.
        public bool IsActive { get; set; } = true;

        public List<ProductImage> Images { get; set; } = new List<ProductImage>();

        public List<ProductPriceTier> PriceTiers { get; set; } = new List<ProductPriceTier>();

        // Colour, size...: at most two options (jsonb). Empty = a product without choices.
        public List<ProductOption> Options { get; set; } = new List<ProductOption>();

        // The combinations of the option values. When there are variants, StockQuantity is their total.
        public List<ProductVariant> Variants { get; set; } = new List<ProductVariant>();
    }
}
