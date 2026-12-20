using Core.Constants;
using Core.Exceptions;
using Core.Models.Auth;
using Core.Models.Auth.Login;
using Core.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Services.Error;
using Services.JwtSetting;
using Services.Modules.Merchant.ActivityLogs;
using Services.Tenancy;

namespace Services.Authentication.Auth
{
    // One login for everyone, on the platform (admin) host: the platform owner, and merchants with their staff.
    // The store of a merchant account comes from the account. Storefronts (/store/{slug}) are public only: no login there.
    public class AuthService : IAuthService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ICreateToken _createToken;
        private readonly ITenantContext _tenantContext;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IActivityLogService _activityLog;
        private readonly ITenantResolver _tenantResolver;

        public AuthService(
            UserManager<ApplicationUser> userManager,
            ICreateToken createToken,
            ITenantContext tenantContext,
            IHttpContextAccessor httpContextAccessor,
            IActivityLogService activityLog,
            ITenantResolver tenantResolver)
        {
            _tenantResolver = tenantResolver;
            _userManager = userManager;
            _createToken = createToken;
            _tenantContext = tenantContext;
            _httpContextAccessor = httpContextAccessor;
            _activityLog = activityLog;
        }

        public async Task<AuthModel> LoginAsync(LoginModel model)
        {
            var user = await _userManager.FindByNameAsync(model.UserName);

            if (user == null)
                throw new AuthenticationException(ErrorMessages.UserNameOrPasswordInvalid);

            // 5 wrong passwords in a row lock the account for 15 minutes (Identity lockout, Program.cs),
            // so a bot cannot keep guessing the password of one account.
            if (!user.LockoutEnabled)
                await _userManager.SetLockoutEnabledAsync(user, true);

            if (await _userManager.IsLockedOutAsync(user))
                throw new TooManyRequestsException(ErrorMessages.AccountLocked);

            var isAuthenticated = await _userManager.CheckPasswordAsync(user, model.Password);

            if (!isAuthenticated)
            {
                await _userManager.AccessFailedAsync(user);
                if (await _userManager.IsLockedOutAsync(user))
                    throw new TooManyRequestsException(ErrorMessages.AccountLocked);

                throw new AuthenticationException(ErrorMessages.UserNameOrPasswordInvalid);
            }

            await _userManager.ResetAccessFailedCountAsync(user);

            // An account of another host gets the same answer as a wrong password,
            // so nobody can find out on which store a user name exists.
            if (!await UserBelongsToCurrentHost(user))
                throw new AuthenticationException(ErrorMessages.UserNameOrPasswordInvalid);

            if (!user.IsActive)
                throw new ForbiddenException(ErrorMessages.UserNotActive);

            // The tenant was deactivated by the platform owner (unpaid subscription).
            if (user.TenantId != null && !_tenantContext.IsTenantActive)
                throw new ForbiddenException(ErrorMessages.SubscriptionSuspended);

            user.LastLoginDate = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);
            await _activityLog.LogLoginAsync(user);

            await GenerateAuthCookies(user);
            return await GenerateAuthResponse(user);
        }

        public Task LogoutAsync()
        {
            _createToken.ClearAuthCookies(null);
            return Task.CompletedTask;
        }

        public async Task<AuthModel> ChangeCredentialsAsync(ChangeCredentialsModel model)
        {
            var userId = _httpContextAccessor.HttpContext?.User.FindFirst("uid")?.Value;
            if (string.IsNullOrEmpty(userId))
                throw new AuthenticationException(ErrorMessages.Auth_AccessDenied);

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                throw new NotFoundException(ErrorMessages.UserNotFound);

            var newUserName = model.NewUserName?.Trim();
            var changeUserName = !string.IsNullOrEmpty(newUserName)
                && !string.Equals(newUserName, user.UserName, StringComparison.OrdinalIgnoreCase);
            var changePassword = !string.IsNullOrEmpty(model.NewPassword);

            if (!changeUserName && !changePassword)
                throw new BusinessValidationException(ErrorMessages.NothingToChange);

            if (!await _userManager.CheckPasswordAsync(user, model.CurrentPassword))
                throw new AuthenticationException(ErrorMessages.UserNameOrPasswordInvalid);

            if (changeUserName)
            {
                var existingUser = await _userManager.FindByNameAsync(newUserName!);
                if (existingUser != null)
                    throw new ConflictException(ErrorMessages.UserNameAlreadyExists);

                var userNameResult = await _userManager.SetUserNameAsync(user, newUserName);
                if (!userNameResult.Succeeded)
                    throw new BusinessValidationException(ErrorMessages.InvalidUserName);
            }

            if (changePassword)
            {
                var passwordResult = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword!);
                if (!passwordResult.Succeeded)
                    throw new BusinessValidationException(ErrorMessages.WeakPassword);
            }

            // Both changes renew the security stamp, which ends every other session of this account.
            user.UserUpdateVersion = Guid.NewGuid().ToString();
            await _userManager.UpdateAsync(user);

            // The current session continues with fresh tokens.
            await GenerateAuthCookies(user);
            return await GenerateAuthResponse(user);
        }

        #region Private Helper Methods

        private async Task<bool> UserBelongsToCurrentHost(ApplicationUser user)
        {
            switch (_tenantContext.HostType)
            {
                case HostType.Platform:
                    var isOwner = await _userManager.IsInRoleAsync(user, RoleNames.PlatformOwner);
                    if (user.TenantId == null)
                        return isOwner;

                    // A merchant or staff account: from here on the request works on its store
                    return !isOwner && await _tenantResolver.UseUserTenantAsync(user.TenantId.Value);

                default:
                    // Store subdomains (and unknown hosts) have no login
                    return false;
            }
        }

        private async Task GenerateAuthCookies(ApplicationUser user)
        {
            var accessToken = await _createToken.CreateJwtToken(user);
            var jti = Guid.NewGuid().ToString();
            var refreshToken = _createToken.GenerateRefreshToken(jti, user);
            var userDataToken = await _createToken.CreateUserDataToken(user);

            _createToken.SetTokenCookies(accessToken, refreshToken, jti, userDataToken);
        }

        private async Task<AuthModel> GenerateAuthResponse(ApplicationUser user)
        {
            var roleNames = await _userManager.GetRolesAsync(user);

            return new AuthModel
            {
                IsAuthenticated = true,
                UserName = user.UserName,
                RoleName = roleNames.FirstOrDefault(),
                TenantId = user.TenantId,
                BrandName = _tenantContext.BrandName
            };
        }

        #endregion
    }
}
