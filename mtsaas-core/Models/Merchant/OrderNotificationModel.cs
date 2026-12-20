namespace Core.Models.Merchant
{
    // A new storefront order, pushed live to the store's dashboards
    public class OrderNotificationModel
    {
        public int OrderId { get; set; }
        public int OrderNumber { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal TotalAmount { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class NewOrdersCountModel
    {
        public int Count { get; set; }
    }
}
