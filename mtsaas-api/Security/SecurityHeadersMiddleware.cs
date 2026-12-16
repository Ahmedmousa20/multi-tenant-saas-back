namespace WebApi.Security
{
    // Browser security headers on every response (the API and the Angular pages served from wwwroot).
    public class SecurityHeadersMiddleware : IMiddleware
    {
        // Angular's built index.html loads its CSS with onload="this.media='all'": that one handler is allowed by its hash.
        // Cloudflare Turnstile (the order form CAPTCHA) needs challenges.cloudflare.com.
        public const string DefaultContentSecurityPolicy =
            "default-src 'self'; " +
            "script-src 'self' https://challenges.cloudflare.com 'unsafe-hashes' 'sha256-MhtPZXr7+LpJUY5qtMutB+qWfQtMaPccfe7QXtCcEYc='; " +
            "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
            "font-src 'self' data: https://fonts.gstatic.com; " +
            "img-src 'self' data: blob: https:; " +
            "connect-src 'self'; " +
            "frame-src https://challenges.cloudflare.com; " +
            "frame-ancestors 'none'; " +
            "base-uri 'self'; " +
            "form-action 'self'; " +
            "object-src 'none'";

        private readonly string _contentSecurityPolicy;

        public SecurityHeadersMiddleware(IConfiguration configuration)
        {
            var configured = configuration["Security:ContentSecurityPolicy"];
            _contentSecurityPolicy = string.IsNullOrWhiteSpace(configured) ? DefaultContentSecurityPolicy : configured;
        }

        public Task InvokeAsync(HttpContext context, RequestDelegate next)
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers["X-Content-Type-Options"] = "nosniff";
                headers["X-Frame-Options"] = "DENY";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
                headers["Cross-Origin-Opener-Policy"] = "same-origin";

                // Swagger UI (development only) uses inline scripts
                if (!context.Request.Path.StartsWithSegments("/swagger"))
                    headers["Content-Security-Policy"] = _contentSecurityPolicy;

                // API answers (personal data) are never cached
                if (context.Request.Path.StartsWithSegments("/api"))
                    headers.CacheControl = "no-store";

                return Task.CompletedTask;
            });

            return next(context);
        }
    }
}
