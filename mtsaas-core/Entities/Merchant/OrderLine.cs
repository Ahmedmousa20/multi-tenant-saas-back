using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Entities.Merchant
{
    [Table("order_lines")]
    public class OrderLine : TenantEntityBase
    {
        public int OrderId { get; set; }
        public Order? Order { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        // Copied from the product when the order is placed, so later product edits do not change old orders.
        [StringLength(200)]
        [Required]
        public string ProductName { get; set; } = string.Empty;

        [Column(TypeName = "numeric(10,2)")]
        public decimal UnitPrice { get; set; }

        public int Quantity { get; set; }

        public int? DeliveredQuantity { get; set; }

        [StringLength(500)]
        public string? Specifications { get; set; }
    }
}
