namespace Core.Models.Store
{
    // What the front end needs to know about the host it was opened on.
    public class StoreInfoModel
    {
        // "platform" (owner area) or "tenant" (a merchant storefront).
        public string HostType { get; set; } = string.Empty;
        public string? BrandName { get; set; }
        public bool IsActive { get; set; }

        // Public key of the order form CAPTCHA (Cloudflare Turnstile). null = no CAPTCHA.
        public string? CaptchaSiteKey { get; set; }

        // The merchant's cover image for the home page; null = the default cover
        public string? HeroImageUrl { get; set; }
    }
}
