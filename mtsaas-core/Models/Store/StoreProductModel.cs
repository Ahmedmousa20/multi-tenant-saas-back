namespace Core.Models.Store
{
    // What the public storefront knows about a product.
    // There is no stock quantity here on purpose: it is merchant-only and must never reach a customer.
    public class StoreProductModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal Price { get; set; }
        public int CategoryId { get; set; }
        public string? CategoryName { get; set; }

        // The main image
        public string? ImageUrl { get; set; }

        // All the images in display order
        public List<string> Images { get; set; } = new List<string>();
    }
}
