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
        public const string Unreachable = "unreachable";
        public const string Deferred = "deferred";
        public const string NoAnswer = "no_answer";
        public const string Refused = "refused";

        public static readonly IReadOnlyList<string> All = new List<string>
        {
            New, Confirmed, Shipped, Delivered, Returned, Cancelled, Unreachable, Deferred, NoAnswer, Refused
        };
    }
}
