using Core.SharedModels.Response;
using Microsoft.AspNetCore.Http.Features;
using Services.Error;

namespace WebApi.Security
{
    // 1) CSRF protection. The session lives in cookies, so a page on another site (or another store subdomain,
    //    which counts as the same site for SameSite=Lax) must not be able to send a request in the user's name.
    //    A browser always says which page sent a POST/PUT/PATCH/DELETE in "Origin" (or "Referer"):
    //    it must be this same host, or one listed in "Security:AllowedOrigins".
    //    Tools without a browser (curl, mobile apps) send neither header and have no cookies of the user, so they pass.
    // 2) The body size limit: small for everything, bigger for the image upload.
    public class RequestOriginMiddleware : IMiddleware
    {
        private static readonly string[] UploadPaths = { "/api/fileupload" };

        private readonly HashSet<string> _allowedOrigins;
        private readonly long _maxBodyBytes;
        private readonly long _maxUploadBodyBytes;
        private readonly ILogger<RequestOriginMiddleware> _logger;

        public RequestOriginMiddleware(IConfiguration configuration, ILogger<RequestOriginMiddleware> logger)
        {
            _logger = logger;
            _maxBodyBytes = ApiProtectionExtensions.GetMaxBodyBytes(configuration);
            _maxUploadBodyBytes = ApiProtectionExtensions.GetMaxUploadBodyBytes(configuration);
            _allowedOrigins = new HashSet<string>(
                (configuration.GetSection("Security:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>())
                    .Select(origin => origin.Trim().TrimEnd('/')),
                StringComparer.OrdinalIgnoreCase);
        }

        public async Task InvokeAsync(HttpContext context, RequestDelegate next)
        {
            ApplyBodyLimit(context);

            if (IsStateChanging(context.Request.Method) && context.Request.Path.StartsWithSegments("/api") && !IsSameOrigin(context))
            {
                _logger.LogWarning("Request refused: origin {Origin} on host {Host} ({Path})",
                    context.Request.Headers.Origin.ToString(), context.Request.Host.Value, context.Request.Path.Value);

                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(ApiResponse<object>.Fail(
                    ErrorMessages.RequestOriginRejected, ErrorMessages.GetDefaultMessage(ErrorMessages.RequestOriginRejected)));
                return;
            }

            await next(context);
        }

        private void ApplyBodyLimit(HttpContext context)
        {
            var isUpload = UploadPaths.Any(path => context.Request.Path.StartsWithSegments(path, StringComparison.OrdinalIgnoreCase));

            var feature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if (feature != null && !feature.IsReadOnly)
                feature.MaxRequestBodySize = isUpload ? _maxUploadBodyBytes : _maxBodyBytes;
        }

        private static bool IsStateChanging(string method)
            => HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);

        private bool IsSameOrigin(HttpContext context)
        {
            var origin = context.Request.Headers.Origin.ToString();

            if (string.IsNullOrEmpty(origin))
            {
                // Some browsers leave Origin out: the Referer says the same thing
                var referer = context.Request.Headers.Referer.ToString();
                if (string.IsNullOrEmpty(referer))
                    return true;

                if (!Uri.TryCreate(referer, UriKind.Absolute, out var refererUri))
                    return false;

                origin = refererUri.GetLeftPart(UriPartial.Authority);
            }

            if (origin == "null" || !Uri.TryCreate(origin, UriKind.Absolute, out var originUri))
                return false;

            if (string.Equals(originUri.Authority, context.Request.Host.Value, StringComparison.OrdinalIgnoreCase))
                return true;

            return _allowedOrigins.Contains(originUri.GetLeftPart(UriPartial.Authority));
        }
    }
}
