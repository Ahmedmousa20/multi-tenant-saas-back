namespace Core.FilterParamsModels.Merchant
{
    public class OrderFilterParams : BaseFilterParams
    {
        public int? OrderNumber { get; set; }
        public string? CustomerName { get; set; }
        public string? Phone { get; set; }
        public string? Status { get; set; }
        public string? Search { get; set; }
        public int? ProductId { get; set; }
        public string? Governorate { get; set; }
        public string? Address { get; set; }
        public DateOnly? ShippingDate { get; set; }
        public int? ShippingWeekday { get; set; }
        public DateOnly? FollowUpFrom { get; set; }
        public DateOnly? FollowUpTo { get; set; }

        // Days of the configured time zone (App:TimeZone). Both ends are included.
        public DateOnly? DateFrom { get; set; }
        public DateOnly? DateTo { get; set; }

        // The "Today" tab
        public bool? TodayOnly { get; set; }
    }
}
