using Core.Exceptions;
using Core.Models.Auth;
using Core.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Services.Certificates;
using Services.Error;
using Infrastructure.Interfaces.Platform;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Services.JwtSetting
{
    public class CreateToken : ICreateToken
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly JWT _jwt;
        private readonly SigningAudienceCertificate _signingAudienceCertificate;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ITenantContext _tenantContext;
        private readonly ITenantRepository _tenantRepository;

        public CreateToken(
            UserManager<ApplicationUser> userManager,
            IOptions<JWT> jwt,
            SigningAudienceCertificate signingAudienceCertificate,
            IHttpContextAccessor httpContextAccessor,
            ITenantContext tenantContext,
            ITenantRepository tenantRepository)
        {
            _tenantRepository = tenantRepository;
            _userManager = userManager;
            _jwt = jwt.Value;
            _signingAudienceCertificate = signingAudienceCertificate;
            _httpContextAccessor = httpContextAccessor;
            _tenantContext = tenantContext;
        }

        public async Task<string> CreateJwtToken(ApplicationUser user)
        {
            var roleNames = await _userManager.GetRolesAsync(user);

            var claims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim("uid", user.Id),
                new Claim("stamp", user.SecurityStamp ?? string.Empty), // Critical: embed current stamp
            };

            // The tenant the account belongs to. Checked against the request host on every request.
            if (user.TenantId.HasValue)
            {
                claims.Add(new Claim("tenant_id", user.TenantId.Value.ToString()));
            }

            claims.AddRange(roleNames.Select(roleName => new Claim("roles", roleName)));

            var jwtSecurityToken = new JwtSecurityToken(
                issuer: _jwt.Issuer,
                audience: _jwt.Audience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(_jwt.AccessTokenExpirationMinutes),
                signingCredentials: _signingAudienceCertificate.GetAudienceSigningKey());

            return new JwtSecurityTokenHandler().WriteToken(jwtSecurityToken);
        }

        public async Task<string> CreateUserDataToken(ApplicationUser user)
        {
            var roleNames = await _userManager.GetRolesAsync(user);

            // The store of the account, for the brand name and the storefront link of the dashboard.
            // The request context has it after login; a token refresh loads it.
            string? brandName = null, subdomain = null;
            if (user.TenantId != null)
            {
                if (_tenantContext.TenantId == user.TenantId)
                {
                    brandName = _tenantContext.BrandName;
                    subdomain = _tenantContext.Subdomain;
                }
                else if (await _tenantRepository.GetByIdAsync(user.TenantId.Value) is { } tenant)
                {
                    brandName = tenant.BrandName;
                    subdomain = tenant.Subdomain;
                }
            }

            var claims = new List<Claim>
            {
                new Claim("version", user.UserUpdateVersion),
                new Claim("is_active", user.IsActive.ToString().ToLower()),
                new Claim("user_name", user.UserName ?? string.Empty),
                new Claim("role_name", roleNames.FirstOrDefault() ?? string.Empty),
                new Claim("tenant_id", user.TenantId?.ToString() ?? string.Empty),
                new Claim("brand_name", brandName ?? string.Empty),
                new Claim("subdomain", subdomain ?? string.Empty),
            };

            claims.AddRange(roleNames.Select(roleName => new Claim("roles", roleName)));

            var token = new JwtSecurityToken(
                claims: claims,
                signingCredentials: _signingAudienceCertificate.GetAudienceSigningKey()
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        public string GenerateRefreshToken(string jti, ApplicationUser user)
        {
            var claims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Jti, jti),
                new Claim("uid", user.Id),
                new Claim("stamp", user.SecurityStamp ?? string.Empty), // Critical: embed current stamp
            };

            var token = new JwtSecurityToken(
                issuer: _jwt.Issuer,
                audience: _jwt.Audience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(_jwt.RefreshTokenExpirationMinutes),
                signingCredentials: _signingAudienceCertificate.GetAudienceSigningKey()
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        public async Task<RefreshTokenResult> RefreshTokenValidationAsync()
        {
            try
            {
                var tokenCookies = GetTokenFromCookies();
                var refreshToken = tokenCookies?.RefreshToken;
                var cookieJti = tokenCookies?.RefreshJti;

                if (string.IsNullOrEmpty(refreshToken) || string.IsNullOrEmpty(cookieJti))
                {
                    return Failed(ErrorMessages.NoRefreshTokenFound, "No refresh token found");
                }

                var principal = GetPrincipalFromRefreshToken(refreshToken);
                if (principal == null)
                {
                    return Failed(ErrorMessages.InvalidRefreshToken, "Invalid refresh token");
                }

                var tokenJti = principal.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
                if (tokenJti != cookieJti)
                {
                    return Failed(ErrorMessages.InvalidRefreshToken, "Reuse of refresh token is not allowed");
                }

                var userId = principal.FindFirst("uid")?.Value;
                var tokenStamp = principal.FindFirst("stamp")?.Value;

                if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(tokenStamp))
                {
                    return Failed(ErrorMessages.InvalidRefreshToken, "Invalid refresh token: missing claims");
                }

                var user = await _userManager.FindByIdAsync(userId);
                if (user == null || !user.IsActive)
                {
                    return Failed(ErrorMessages.InvalidRefreshToken, "User not found");
                }

                // The stamp changes when the user name or the password changes: older sessions end here.
                var currentStamp = user.SecurityStamp ?? string.Empty;
                if (tokenStamp != currentStamp)
                {
                    return Failed(ErrorMessages.RefreshTokenExpired, "Token invalid/expired due to security change");
                }

                var newJti = Guid.NewGuid().ToString();
                var newRefreshToken = GenerateRefreshToken(newJti, user);
                var newAccessToken = await CreateJwtToken(user);
                var newUserDataToken = await CreateUserDataToken(user);

                SetTokenCookies(newAccessToken, newRefreshToken, newJti, newUserDataToken);

                return new RefreshTokenResult
                {
                    Success = true,
                    NewAccessToken = newAccessToken
                };
            }
            catch (Exception ex)
            {
                throw new ExternalServiceException(ErrorMessages.Auth_ExternalError, ex);
            }
        }

        public void SetTokenCookies(string accessToken, string refreshToken, string jti, string userDataToken)
        {
            var context = _httpContextAccessor.HttpContext;
            if (context == null)
                return;

            var expires = DateTime.UtcNow.AddMinutes(_jwt.RefreshTokenExpirationMinutes);

            // The access cookie lives as long as the refresh cookie so the middleware can still read
            // the expired access token and renew it.
            var httpOnlyOptions = BuildCookieOptions(context, httpOnly: true, expires);
            var userDataOptions = BuildCookieOptions(context, httpOnly: false, expires); // Allow frontend access

            context.Response.Cookies.Append(CookieNames.AccessToken, accessToken, httpOnlyOptions);
            context.Response.Cookies.Append(CookieNames.RefreshToken, refreshToken, httpOnlyOptions);
            context.Response.Cookies.Append(CookieNames.RefreshJti, jti, httpOnlyOptions);
            context.Response.Cookies.Append(CookieNames.UserData, userDataToken, userDataOptions);
        }

        public void ClearAuthCookies(HttpContext? context)
        {
            context ??= _httpContextAccessor.HttpContext;
            if (context == null)
                return;

            var expired = DateTime.UtcNow.AddDays(-1);
            var httpOnlyOptions = BuildCookieOptions(context, httpOnly: true, expired);
            var userDataOptions = BuildCookieOptions(context, httpOnly: false, expired);

            context.Response.Cookies.Append(CookieNames.AccessToken, "", httpOnlyOptions);
            context.Response.Cookies.Append(CookieNames.RefreshToken, "", httpOnlyOptions);
            context.Response.Cookies.Append(CookieNames.RefreshJti, "", httpOnlyOptions);
            context.Response.Cookies.Append(CookieNames.UserData, "", userDataOptions);
        }

        #region Private Helper Methods

        // No Domain attribute: the cookie belongs to the exact host that set it,
        // so a merchant session is never sent to another merchant's subdomain.
        private static CookieOptions BuildCookieOptions(HttpContext context, bool httpOnly, DateTime expires)
        {
            return new CookieOptions
            {
                HttpOnly = httpOnly,
                Secure = context.Request.IsHttps,
                Path = "/",
                SameSite = SameSiteMode.Lax,
                Expires = expires
            };
        }

        private static RefreshTokenResult Failed(string messageKey, string message)
        {
            return new RefreshTokenResult
            {
                Success = false,
                ErrorMessageKey = messageKey,
                ErrorMessage = message
            };
        }

        private ClaimsPrincipal? GetPrincipalFromRefreshToken(string token)
        {
            var tokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = _jwt.Issuer,
                ValidateAudience = true,
                ValidAudience = _jwt.Audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = _signingAudienceCertificate.GetAudienceSigningKey().Key, // Use consistent key
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };

            var tokenHandler = new JwtSecurityTokenHandler { MapInboundClaims = false };
            try
            {
                var principal = tokenHandler.ValidateToken(token, tokenValidationParameters, out SecurityToken securityToken);
                if (securityToken is not JwtSecurityToken jwtSecurityToken ||
                    !jwtSecurityToken.Header.Alg.Equals(SecurityAlgorithms.RsaSha256, StringComparison.InvariantCultureIgnoreCase))
                {
                    return null;
                }

                return principal;
            }
            catch
            {
                return null;
            }
        }

        private TokenCookieModel? GetTokenFromCookies()
        {
            var context = _httpContextAccessor.HttpContext;
            if (context == null) return null;

            return new TokenCookieModel
            {
                AccessToken = context.Request.Cookies[CookieNames.AccessToken],
                RefreshToken = context.Request.Cookies[CookieNames.RefreshToken],
                RefreshJti = context.Request.Cookies[CookieNames.RefreshJti]
            };
        }

        #endregion
    }
}
