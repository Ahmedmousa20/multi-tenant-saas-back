namespace Core.Constants
{
    // Stored in orders.status and sent in the API as is.
    public static class OrderStatuses
    {
        public const string New = "new";
        public const string Confirmed = "confirmed";
        public const string Shipped = "shipped";
        public const string Delivered = "delivered";
        public const string Returned = "returned";
        public const string Cancelled = "cancelled";

        public static readonly IReadOnlyList<string> All = new List<string>
        {
            New, Confirmed, Shipped, Delivered, Returned, Cancelled
        };
    }
}
