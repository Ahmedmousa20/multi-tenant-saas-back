using Core.Exceptions;
using Core.SharedModels.Response;
using Microsoft.EntityFrameworkCore;
using Services.Error;
using System.Net;

namespace Middlewares
{
    // Turns every exception into the response envelope { data, error: { message_key, message } }.
    public class GlobalExceptionHandlingMiddleware : IMiddleware
    {
        private readonly ILogger<GlobalExceptionHandlingMiddleware> _logger;

        public GlobalExceptionHandlingMiddleware(ILogger<GlobalExceptionHandlingMiddleware> logger)
        {
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context, RequestDelegate next)
        {
            try
            {
                context.Response.OnStarting(() =>
                {
                    context.Response.Headers.Remove("Server");
                    context.Response.Headers.Remove("X-Powered-By");
                    return Task.CompletedTask;
                });

                await next(context);
            }
            catch (Exception exception)
            {
                await HandleExceptionAsync(context, exception);
            }
        }

        private async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            var (statusCode, messageKey) = GetExceptionDetails(exception);

            // Expected business rejections (4xx raised on purpose) are logged briefly, everything else with the full exception.
            if (exception is CustomException && (int)statusCode < 500)
                _logger.LogWarning("Request rejected: {MessageKey} ({Path})", messageKey, context.Request.Path.Value);
            else
                _logger.LogError(exception, "Exception occurred: {MessageKey} - {Message}", messageKey, exception.Message);

            if (context.Response.HasStarted)
                return;

            context.Response.StatusCode = (int)statusCode;

            var defaultMessage = ErrorMessages.GetDefaultMessage(messageKey);
            var response = ApiResponse<string>.Fail(messageKey, defaultMessage);

            await context.Response.WriteAsJsonAsync(response);
        }

        private static (HttpStatusCode statusCode, string messageKey) GetExceptionDetails(Exception exception)
        {
            return exception switch
            {
                CustomException customEx => (customEx.StatusCode, customEx.Message),
                // Body over the size limit (Security/ApiProtectionExtensions.cs) or a broken request
                BadHttpRequestException badRequest when badRequest.StatusCode == StatusCodes.Status413PayloadTooLarge
                    => (HttpStatusCode.RequestEntityTooLarge, ErrorMessages.RequestTooLarge),
                BadHttpRequestException badRequest => ((HttpStatusCode)badRequest.StatusCode, ErrorMessages.BadRequest_InvalidArgument),
                ArgumentNullException => (HttpStatusCode.BadRequest, ErrorMessages.BadRequest_MissingParameter),
                ArgumentException => (HttpStatusCode.BadRequest, ErrorMessages.BadRequest_InvalidArgument),
                UnauthorizedAccessException => (HttpStatusCode.Unauthorized, ErrorMessages.Auth_AccessDenied),
                NotImplementedException => (HttpStatusCode.NotImplemented, ErrorMessages.Server_NotImplemented),
                TimeoutException => (HttpStatusCode.RequestTimeout, ErrorMessages.Server_Timeout),
                DbUpdateConcurrencyException => (HttpStatusCode.Conflict, ErrorMessages.RecordModifiedByAnotherUser),
                InvalidOperationException => (HttpStatusCode.BadRequest, ErrorMessages.Server_InvalidOperation),
                _ => (HttpStatusCode.InternalServerError, ErrorMessages.Server_InternalError)
            };
        }
    }
}
