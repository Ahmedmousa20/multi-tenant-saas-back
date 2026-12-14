using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Core.Constants;

namespace Core.Entities.Merchant
{
    [Table("orders")]
    public class Order : TenantEntityBase
    {
        // The number the customer and the merchant see. It is a sequence per tenant.
        public int OrderNumber { get; set; }

        [StringLength(150)]
        [Required]
        public string CustomerName { get; set; } = string.Empty;

        [StringLength(20)]
        [Required]
        public string Phone { get; set; } = string.Empty;

        [StringLength(100)]
        [Required]
        public string Governorate { get; set; } = string.Empty;

        [StringLength(100)]
        [Required]
        public string City { get; set; } = string.Empty;

        [StringLength(500)]
        [Required]
        public string Address { get; set; } = string.Empty;

        [StringLength(1000)]
        public string? Notes { get; set; }

        // One of OrderStatuses
        [StringLength(20)]
        [Required]
        public string Status { get; set; } = OrderStatuses.New;

        [Column(TypeName = "numeric(12,2)")]
        public decimal TotalAmount { get; set; }

        [Column(TypeName = "numeric(12,2)")]
        public decimal ShippingFee { get; set; }

        [Column(TypeName = "numeric(12,2)")]
        public decimal CarrierShippingCost { get; set; }

        [Column(TypeName = "numeric(12,2)")]
        public decimal? CollectedAmount { get; set; }

        public DateTime? ShippedAt { get; set; }
        public DayOfWeek? ShippingDay { get; set; }
        public DateOnly? FollowUpDate { get; set; }

        // true while the quantities of this order are taken out of the stock.
        // It is what guarantees that a delivery decreases the stock exactly once.
        public bool StockDeducted { get; set; }

        public List<OrderLine> Lines { get; set; } = new List<OrderLine>();
        public List<OrderComment> Comments { get; set; } = new List<OrderComment>();
    }
}
