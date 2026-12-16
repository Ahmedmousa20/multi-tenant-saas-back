namespace Core.Constants
{
    // Names of the rate limiting policies registered in Program.cs
    public static class RateLimitPolicies
    {
        // The public "place order" end point
        public const string PublicOrders = "public-orders";

        // Login and change of password (per client address)
        public const string Login = "login";
    }
}
