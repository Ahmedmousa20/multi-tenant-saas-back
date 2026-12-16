namespace Services.Security
{
    // Checks the CAPTCHA answer sent with the public order form.
    public interface ICaptchaVerifier
    {
        // true when the CAPTCHA is turned on ("Captcha:SecretKey" is set)
        bool IsEnabled { get; }

        // The public key the storefront needs to show the widget (null when turned off)
        string? SiteKey { get; }

        // true when the CAPTCHA is turned off, or the token is a valid answer
        Task<bool> VerifyAsync(string? token, CancellationToken cancellationToken = default);
    }
}
