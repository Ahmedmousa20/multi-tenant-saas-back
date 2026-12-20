using System.ComponentModel.DataAnnotations;

namespace Core.Models.Store
{
    // The order form of the storefront. The customer has no account.
    public class PlaceOrderModel
    {
        public const int MaxQuantity = 100;
        public const int MaxLines = 30;

        // The basket: one line per product and variant. When it is empty, product_id / variant_id / quantity
        // below are the one product ordered (the older single-product form).
        [MaxLength(MaxLines)]
        public List<PlaceOrderLineModel> Lines { get; set; } = new List<PlaceOrderLineModel>();

        [Range(0, int.MaxValue)]
        public int ProductId { get; set; }

        public int? VariantId { get; set; }

        [Range(1, MaxQuantity)]
        public int Quantity { get; set; } = 1;

        [StringLength(150, MinimumLength = 3)]
        [Required]
        public string CustomerName { get; set; } = string.Empty;

        // Egyptian mobile number: 01XXXXXXXXX (checked in the service after the digits are normalized)
        [StringLength(20)]
        [Required]
        public string Phone { get; set; } = string.Empty;

        // One of EgyptGovernorates
        [StringLength(100)]
        [Required]
        public string Governorate { get; set; } = string.Empty;

        [StringLength(100, MinimumLength = 2)]
        [Required]
        public string City { get; set; } = string.Empty;

        [StringLength(500, MinimumLength = 5)]
        [Required]
        public string Address { get; set; } = string.Empty;

        [StringLength(1000)]
        public string? Notes { get; set; }

        // Bot trap: a field hidden from people. Only bots fill it in; such an order is refused.
        [StringLength(200)]
        public string? Website { get; set; }

        // The answer of the CAPTCHA widget (Cloudflare Turnstile), when "Captcha" is configured
        [StringLength(2048)]
        public string? CaptchaToken { get; set; }
    }

    public class PlaceOrderLineModel
    {
        [Range(1, int.MaxValue)]
        public int ProductId { get; set; }

        // Required when the product has variants (colour / size)
        public int? VariantId { get; set; }

        [Range(1, PlaceOrderModel.MaxQuantity)]
        public int Quantity { get; set; } = 1;
    }

    // Shown on the confirmation page. product_name / quantity / unit_price describe the first line.
    public class OrderConfirmationModel
    {
        public int OrderNumber { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TotalAmount { get; set; }
        // Part of TotalAmount: the shipping the customer pays
        public decimal ShippingFee { get; set; }
        public List<OrderConfirmationLineModel> Lines { get; set; } = new List<OrderConfirmationLineModel>();
    }

    // The shipping fee of each governorate that has its own, and the fee of all the others
    public class StoreShippingFeesModel
    {
        public decimal DefaultFee { get; set; }
        // The store offers free shipping: the customer pays no shipping (the fees are then empty)
        public bool FreeShipping { get; set; }
        public List<Core.Models.Merchant.ShippingGovernorateFeeModel> Fees { get; set; } = new List<Core.Models.Merchant.ShippingGovernorateFeeModel>();
    }

    public class OrderConfirmationLineModel
    {
        public string ProductName { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
    }
}
