using Core.Constants;

namespace WebApi.Roles
{
    // Used in [Authorize(Roles = UserRoles.Merchant)]
    public static class UserRoles
    {
        public const string PlatformOwner = RoleNames.PlatformOwner;

        // Store administrator only: everything of the store except following up orders.
        public const string Merchant = RoleNames.Merchant;

        // Any account of the store, administrator or employee: the orders page only
        // (list, details, status changes, delivery and comments).
        public const string StoreUser = RoleNames.Merchant + "," + RoleNames.MerchantStaff;
    }
}
