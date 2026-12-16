using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Services.Security
{
    // Cloudflare Turnstile (free, no puzzle for real people): https://developers.cloudflare.com/turnstile/
    // Configuration:
    //   "Captcha": { "SiteKey": "<public key>", "SecretKey": "<secret key>" }
    // Both empty = turned off (the order form works without it, the other protections stay on).
    public class TurnstileCaptchaVerifier : ICaptchaVerifier
    {
        public const string HttpClientName = "turnstile";
        private const string VerifyUrl = "https://challenges.cloudflare.com/turnstile/v0/siteverify";

        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ILogger<TurnstileCaptchaVerifier> _logger;
        private readonly string? _secretKey;

        public TurnstileCaptchaVerifier(
            IHttpClientFactory httpClientFactory,
            IHttpContextAccessor httpContextAccessor,
            IConfiguration configuration,
            ILogger<TurnstileCaptchaVerifier> logger)
        {
            _httpClientFactory = httpClientFactory;
            _httpContextAccessor = httpContextAccessor;
            _logger = logger;
            _secretKey = NullIfEmpty(configuration["Captcha:SecretKey"]);
            SiteKey = _secretKey == null ? null : NullIfEmpty(configuration["Captcha:SiteKey"]);
        }

        public bool IsEnabled => _secretKey != null && SiteKey != null;

        public string? SiteKey { get; }

        public async Task<bool> VerifyAsync(string? token, CancellationToken cancellationToken = default)
        {
            if (!IsEnabled)
                return true;

            if (string.IsNullOrWhiteSpace(token) || token.Length > 2048)
                return false;

            var form = new Dictionary<string, string>
            {
                ["secret"] = _secretKey!,
                ["response"] = token,
            };

            var clientAddress = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
            if (clientAddress != null)
                form["remoteip"] = clientAddress;

            try
            {
                var client = _httpClientFactory.CreateClient(HttpClientName);
                using var response = await client.PostAsync(VerifyUrl, new FormUrlEncodedContent(form), cancellationToken);
                var result = await response.Content.ReadFromJsonAsync<TurnstileResult>(cancellationToken);

                if (result?.Success == true)
                    return true;

                _logger.LogWarning("CAPTCHA rejected: {Errors}", string.Join(",", result?.ErrorCodes ?? Array.Empty<string>()));
                return false;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
            {
                // Cloudflare could not be reached: the order is refused rather than let bots through.
                _logger.LogError(ex, "CAPTCHA verification failed");
                return false;
            }
        }

        private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private sealed class TurnstileResult
        {
            [JsonPropertyName("success")]
            public bool Success { get; set; }

            [JsonPropertyName("error-codes")]
            public string[]? ErrorCodes { get; set; }
        }
    }
}
