using Core.Constants;
using Core.Exceptions;
using Core.Models.Auth;
using Core.Models.Auth.Login;
using Core.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Services.Error;
using Services.JwtSetting;

namespace Services.Authentication.Auth
{
    // One login for both areas. The host decides who may log in:
    // the platform host accepts the platform owner only, a tenant host accepts the accounts of that tenant only.
    public class AuthService : IAuthService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ICreateToken _createToken;
        private readonly ITenantContext _tenantContext;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public AuthService(
            UserManager<ApplicationUser> userManager,
            ICreateToken createToken,
            ITenantContext tenantContext,
            IHttpContextAccessor httpContextAccessor)
        {
            _userManager = userManager;
            _createToken = createToken;
            _tenantContext = tenantContext;
            _httpContextAccessor = httpContextAccessor;
        }

        public async Task<AuthModel> LoginAsync(LoginModel model)
        {
            var user = await _userManager.FindByNameAsync(model.UserName);

            if (user == null)
                throw new AuthenticationException(ErrorMessages.UserNameOrPasswordInvalid);

            var isAuthenticated = await _userManager.CheckPasswordAsync(user, model.Password);

            if (!isAuthenticated)
                throw new AuthenticationException(ErrorMessages.UserNameOrPasswordInvalid);

            // An account of another host gets the same answer as a wrong password,
            // so nobody can find out on which store a user name exists.
            if (!await UserBelongsToCurrentHost(user))
                throw new AuthenticationException(ErrorMessages.UserNameOrPasswordInvalid);

            if (!user.IsActive)
                throw new ForbiddenException(ErrorMessages.UserNotActive);

            // The tenant was deactivated by the platform owner (unpaid subscription).
            if (_tenantContext.HostType == HostType.Tenant && !_tenantContext.IsTenantActive)
                throw new ForbiddenException(ErrorMessages.SubscriptionSuspended);

            user.LastLoginDate = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);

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
                    return user.TenantId == null
                        && await _userManager.IsInRoleAsync(user, RoleNames.PlatformOwner);

                case HostType.Tenant:
                    return user.TenantId != null
                        && user.TenantId == _tenantContext.TenantId;

                default:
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
