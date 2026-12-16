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
