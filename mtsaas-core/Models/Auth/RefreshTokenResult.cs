namespace Core.Models.Auth
{
    public class RefreshTokenResult
    {
        public bool Success { get; set; }
        public string? NewAccessToken { get; set; }
        public string? ErrorMessageKey { get; set; }
        public string? ErrorMessage { get; set; }
    }

    public class TokenCookieModel
    {
        public string? AccessToken { get; set; }
        public string? RefreshToken { get; set; }
        public string? RefreshJti { get; set; }
    }
}
