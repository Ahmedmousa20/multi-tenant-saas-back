using Core.SharedModels.Response;
using Microsoft.AspNetCore.Authorization.Policy;
using Services.Error;

// Middleware to handle forbidden / unauthorized responses with the response envelope
public class CustomAuthorizationMiddlewareResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _defaultHandler = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Forbidden)
        {
            var response = ApiResponse<object>.Fail(ErrorMessages.ForbiddenAccess, ErrorMessages.GetDefaultMessage(ErrorMessages.ForbiddenAccess));
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(response);
            return;
        }
        if (authorizeResult.Challenged)
        {
            var response = ApiResponse<object>.Fail(ErrorMessages.Auth_AccessDenied, ErrorMessages.GetDefaultMessage(ErrorMessages.Auth_AccessDenied));
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(response);
            return;
        }

        await _defaultHandler.HandleAsync(next, context, policy, authorizeResult);
    }
}
