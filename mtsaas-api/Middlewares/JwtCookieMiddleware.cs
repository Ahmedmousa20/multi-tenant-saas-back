using Services.JwtSetting;
using System.IdentityModel.Tokens.Jwt;

namespace Middlewares
{
    // Reads the access token from its HttpOnly cookie and hands it to the JWT bearer handler.
    // A token that is expired (or about to expire) is renewed first with the refresh token.
    public class JwtCookieMiddleware : IMiddleware
    {
        private const string LoginPath = "/api/auth/login";

        private readonly ICreateToken _createToken;

        public JwtCookieMiddleware(ICreateToken createToken)
        {
            _createToken = createToken;
        }

        public async Task InvokeAsync(HttpContext context, RequestDelegate next)
        {
            var accessToken = context.Request.Cookies[CookieNames.AccessToken];
            var isLogin = context.Request.Path.Equals(LoginPath, StringComparison.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(accessToken) && !isLogin)
            {
                if (IsTokenExpiredOrExpiring(accessToken))
                {
                    var refreshResult = await _createToken.RefreshTokenValidationAsync();
                    if (refreshResult.Success)
                    {
                        accessToken = refreshResult.NewAccessToken;
                    }
                    else
                    {
                        // The session is over. The request continues as anonymous:
                        // public endpoints still work, protected ones answer 401.
                        _createToken.ClearAuthCookies(context);
                        accessToken = null;
                    }
                }

                if (!string.IsNullOrEmpty(accessToken) && !context.Request.Headers.ContainsKey("Authorization"))
                {
                    context.Request.Headers.Append("Authorization", $"Bearer {accessToken}");
                }
            }

            await next(context);
        }

        private static bool IsTokenExpiredOrExpiring(string token)
        {
            try
            {
                var handler = new JwtSecurityTokenHandler();
                var jwtToken = handler.ReadJwtToken(token);
                return jwtToken.ValidTo <= DateTime.UtcNow.AddMinutes(5);
            }
            catch
            {
                return true;
            }
        }
    }
}
