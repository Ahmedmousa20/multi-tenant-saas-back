using Core.Constants;

namespace WebApi.Roles
{
    // Used in [Authorize(Roles = UserRoles.Merchant)]
    public static class UserRoles
    {
        public const string PlatformOwner = RoleNames.PlatformOwner;
        public const string Merchant = RoleNames.Merchant;
    }
}
