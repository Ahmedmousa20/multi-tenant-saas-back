namespace Core.FilterParamsModels.Merchant
{
    public class OrderFilterParams : BaseFilterParams
    {
        public int? OrderNumber { get; set; }
        public string? CustomerName { get; set; }
        public string? Phone { get; set; }
        public string? Status { get; set; }

        // Days of the configured time zone (App:TimeZone). Both ends are included.
        public DateOnly? DateFrom { get; set; }
        public DateOnly? DateTo { get; set; }

        // The "Today" tab
        public bool? TodayOnly { get; set; }
    }
}
