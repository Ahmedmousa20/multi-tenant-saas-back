using System.ComponentModel.DataAnnotations;

namespace Core.Models.Merchant
{
    // Merchant area only (it contains the stock quantity). The storefront has its own DTOs.
    public class ProductModel : TransactionEntityBaseModel
    {
        [StringLength(200)]
        [Required]
        public string Name { get; set; } = string.Empty;

        [StringLength(4000)]
        public string? Description { get; set; }

        [StringLength(64)]
        public string? Sku { get; set; }

        [Range(0, 9999999)]
        public decimal Price { get; set; }

        // What one piece costs the store.
        [Range(0, 9999999)]
        public decimal UnitCost { get; set; }

        [Range(1, int.MaxValue)]
        public int CategoryId { get; set; }

        // Read only
        public string? CategoryName { get; set; }

        public int StockQuantity { get; set; }

        public bool IsActive { get; set; } = true;

        // In display order. The first image is the main one.
        public List<ProductImageModel> Images { get; set; } = new List<ProductImageModel>();

        // Quantity packages, by quantity.
        public List<ProductPriceTierModel> PriceTiers { get; set; } = new List<ProductPriceTierModel>();

        // Colour, size...: at most two, in display order
        public List<ProductOptionModel> Options { get; set; } = new List<ProductOptionModel>();

        // One per combination of option values. When there are variants, StockQuantity is their total (read only).
        public List<ProductVariantModel> Variants { get; set; } = new List<ProductVariantModel>();
    }

    public class ProductOptionModel
    {
        [StringLength(50)]
        public string Name { get; set; } = string.Empty;

        public List<ProductOptionValueModel> Values { get; set; } = new List<ProductOptionValueModel>();
    }

    public class ProductOptionValueModel
    {
        [StringLength(50)]
        public string Value { get; set; } = string.Empty;

        // #RRGGBB, for a colour
        [StringLength(7)]
        public string? ColorHex { get; set; }

        // File names of product images; the first one is the main photo of the value
        public List<string> Images { get; set; } = new List<string>();
    }

    public class ProductVariantModel
    {
        // Sent back for an existing variant, so its old orders keep pointing to it
        public int? Id { get; set; }

        // One value per option, in the order of the options
        public List<string> Values { get; set; } = new List<string>();

        // Null = the product price
        public decimal? Price { get; set; }

        public int StockQuantity { get; set; }

        // One of the product's images (its file name)
        [StringLength(100)]
        public string? ImageFileName { get; set; }

        // Read only
        public string? ImageUrl { get; set; }

        public bool IsActive { get; set; } = true;

        // Read only: "أحمر / XL"
        public string? Name { get; set; }
    }

    public class ProductCountsModel
    {
        public int Active { get; set; }
        public int Archived { get; set; }
    }

    public class ProductImageModel
    {
        public int? Id { get; set; }

        // The name returned by the upload end point.
        [StringLength(100)]
        [Required]
        public string FileName { get; set; } = string.Empty;

        // Read only
        public string? Url { get; set; }
    }
}
