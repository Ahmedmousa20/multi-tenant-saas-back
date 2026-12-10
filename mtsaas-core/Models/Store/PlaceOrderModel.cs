using System.ComponentModel.DataAnnotations;

namespace Core.Models.Store
{
    // The order form of the storefront. The customer has no account.
    public class PlaceOrderModel
    {
        public const int MaxQuantity = 100;

        [Range(1, int.MaxValue)]
        public int ProductId { get; set; }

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
    }

    // Shown on the confirmation page
    public class OrderConfirmationModel
    {
        public int OrderNumber { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TotalAmount { get; set; }
    }
}
