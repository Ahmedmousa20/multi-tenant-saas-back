using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Entities.Merchant
{
    // One choice a product offers, such as "اللون" or "المقاس", with its values.
    // Kept in the products row (jsonb column "options"), in display order. At most two per product.
    public class ProductOption
    {
        public string Name { get; set; } = string.Empty;
        public List<ProductOptionValue> Values { get; set; } = new List<ProductOptionValue>();
    }

    public class ProductOptionValue
    {
        public string Value { get; set; } = string.Empty;

        // A colour swatch (#RRGGBB) for a colour value, shown as a circle on the storefront. Null for other values.
        public string? ColorHex { get; set; }

        // The photos of this value (a colour), taken from the product images. The first one is its main photo:
        // the storefront shows it as the swatch, and the gallery shows these photos when the value is chosen.
        public List<string> Images { get; set; } = new List<string>();
    }

    // One combination of option values ("أحمر / XL") with its own stock, and optionally its own price and photo.
    [Table("product_variants")]
    public class ProductVariant : TenantEntityBase
    {
        public const int MaxValueLength = 50;

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        // The value of the first option, and of the second one when the product has two
        [StringLength(MaxValueLength)]
        [Required]
        public string Value1 { get; set; } = string.Empty;

        [StringLength(MaxValueLength)]
        public string? Value2 { get; set; }

        // Null = the product price
        [Column(TypeName = "numeric(10,2)")]
        public decimal? Price { get; set; }

        // Merchant only. Never part of a public DTO.
        public int StockQuantity { get; set; }

        // One of the product images (its file name), shown when the customer picks this variant
        [StringLength(100)]
        public string? ImageFileName { get; set; }

        // false = not offered on the storefront
        public bool IsActive { get; set; } = true;

        public int SortOrder { get; set; }

        // "أحمر / XL": copied to the order line when the variant is ordered
        public string DisplayName => Value2 == null ? Value1 : $"{Value1} / {Value2}";
    }
}
