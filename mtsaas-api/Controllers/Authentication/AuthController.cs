using Core.Constants;
using Core.Models.Auth;
using Core.Models.Auth.Login;
using Core.SharedModels.Response;
using Services.Authentication.Auth;
using Services.Error;
using Services.JwtSetting;
using Microsoft.AspNetCore.RateLimiting;

namespace WebApi.Controllers.Authentication
{
    [Route("api/auth")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;
        private readonly ICreateToken _createToken;

        public AuthController(IAuthService authService, ICreateToken createToken)
        {
            _authService = authService;
            _createToken = createToken;
        }

        [HttpPost("login")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimitPolicies.Login)]
        public async Task<IActionResult> LoginAsync([FromBody] LoginModel model)
        {
            var result = await _authService.LoginAsync(model);
            var apiResponse = ApiResponse<AuthModel>.Success(result);
            return Ok(apiResponse);
        }

        [HttpGet("refresh")]
        [AllowAnonymous]
        public async Task<IActionResult> RefreshToken()
        {
            var refreshResult = await _createToken.RefreshTokenValidationAsync();
            if (refreshResult.Success)
            {
                var result = ApiResponse<string>.Success("Token refreshed successfully");
                return Ok(result);
            }
            else
            {
                throw new UnauthorizedAccessException(ErrorMessages.ForbiddenAccess);
            }
        }

        [HttpGet("logout")]
        [AllowAnonymous]
        public async Task<IActionResult> LogoutAsync()
        {
            await _authService.LogoutAsync();
            return Ok(ApiResponse<string>.Success("Logged out"));
        }

        // The logged-in user (merchant or platform owner) changes the user name, the password, or both.
        [HttpPost("change-credentials")]
        [Authorize]
        [EnableRateLimiting(RateLimitPolicies.Login)]
        public async Task<IActionResult> ChangeCredentialsAsync([FromBody] ChangeCredentialsModel model)
        {
            var result = await _authService.ChangeCredentialsAsync(model);
            var apiResponse = ApiResponse<AuthModel>.Success(result);
            return Ok(apiResponse);
        }
    }
}
