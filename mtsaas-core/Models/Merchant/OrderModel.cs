using System.ComponentModel.DataAnnotations;

namespace Core.Models.Merchant
{
    public class OrderModel : TransactionEntityBaseModel
    {
        public int OrderNumber { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Governorate { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string? Notes { get; set; }
        public string Status { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public List<OrderLineModel> Lines { get; set; } = new List<OrderLineModel>();
    }

    public class OrderLineModel
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public decimal UnitPrice { get; set; }
        public int Quantity { get; set; }
        public decimal LineTotal { get; set; }
    }

    public class OrderStatusModel
    {
        [StringLength(20)]
        [Required]
        public string Status { get; set; } = string.Empty;
    }

    public class DashboardModel
    {
        public int TodayOrdersCount { get; set; }
    }

    // Days are days of the configured time zone (App:TimeZone). Both ends are included.
    public class OrderReportFilterModel
    {
        public DateOnly? DateFrom { get; set; }
        public DateOnly? DateTo { get; set; }
        public int? CategoryId { get; set; }
    }

    public class OrderReportModel
    {
        public int OrdersCount { get; set; }
    }
}
