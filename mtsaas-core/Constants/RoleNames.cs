namespace Core.Constants
{
    public static class RoleNames
    {
        public const string PlatformOwner = "PlatformOwner";
        // The store administrator ("مسؤول"): every store page, staff, settings and the activity log.
        public const string Merchant = "Merchant";

        // A store employee ("مستخدم"): orders, products and categories only.
        public const string MerchantStaff = "MerchantStaff";
    }

    public static class RoleIds
    {
        public const string PlatformOwner = "0b6f5c1e-7a52-4c0e-9a3b-1f2d8e4c6a01";
        public const string Merchant = "5d2a9f47-3c81-4e6b-b0d4-8a7e1c3f9b02";
        public const string MerchantStaff = "9e3c7a15-6b24-4f8d-a1c9-2d5e8f0b4c03";
    }
}
