namespace Core.Models.Auth
{
    public class JWT
    {
        public string Issuer { get; set; } = string.Empty;
        public string Audience { get; set; } = string.Empty;
        public int AccessTokenExpirationMinutes { get; set; } = 15;
        public int RefreshTokenExpirationMinutes { get; set; } = 10080; // 7 days

        // Folder that holds private_key.pem / public_key.pem.
        // Relative paths are resolved from the content root of the API project.
        public string KeysPath { get; set; } = "Keys";
    }
}
