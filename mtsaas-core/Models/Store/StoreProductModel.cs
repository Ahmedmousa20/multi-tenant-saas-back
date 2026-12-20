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

        // Quantity packages: Quantity pieces for Price in total, ordered by quantity
        public List<StorePriceTierModel> PriceTiers { get; set; } = new List<StorePriceTierModel>();

        // Colour, size...: the choices of the product, in display order (empty = none)
        public List<StoreProductOptionModel> Options { get; set; } = new List<StoreProductOptionModel>();

        // The combinations on sale (active variants only). No stock here either.
        public List<StoreProductVariantModel> Variants { get; set; } = new List<StoreProductVariantModel>();
    }

    public class StoreProductOptionModel
    {
        public string Name { get; set; } = string.Empty;
        public List<StoreProductOptionValueModel> Values { get; set; } = new List<StoreProductOptionValueModel>();
    }

    public class StoreProductOptionValueModel
    {
        public string Value { get; set; } = string.Empty;
        public string? ColorHex { get; set; }

        // Addresses of the photos of this value; the first one is its main photo (shown as the swatch)
        public List<string> Images { get; set; } = new List<string>();
    }

    public class StoreProductVariantModel
    {
        public int Id { get; set; }

        // One value per option, in the order of the options
        public List<string> Values { get; set; } = new List<string>();

        // The price of one piece of this variant
        public decimal Price { get; set; }

        public string? ImageUrl { get; set; }
    }

    public class StorePriceTierModel
    {
        public int Quantity { get; set; }
        public decimal Price { get; set; }
    }
}
