using Core.Models.Auth;
using Core.Models.Auth.Login;

namespace Services.Authentication.Auth
{
    public interface IAuthService
    {
        Task<AuthModel> LoginAsync(LoginModel model);
        Task LogoutAsync();
        Task<AuthModel> ChangeCredentialsAsync(ChangeCredentialsModel model);
    }
}
