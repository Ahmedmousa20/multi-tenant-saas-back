using Core.Models.Auth;
using Microsoft.AspNetCore.Http;

namespace Services.JwtSetting
{
    public interface ICreateToken
    {
        Task<string> CreateJwtToken(ApplicationUser user);
        Task<string> CreateUserDataToken(ApplicationUser user);
        string GenerateRefreshToken(string jti, ApplicationUser user);
        Task<RefreshTokenResult> RefreshTokenValidationAsync();
        void SetTokenCookies(string accessToken, string refreshToken, string jti, string userDataToken);
        void ClearAuthCookies(HttpContext? context);
    }
}
