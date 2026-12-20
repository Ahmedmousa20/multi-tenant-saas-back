namespace Core.Storage
{
    // The "Storage" section of appsettings. In production the R2 keys come from environment variables
    // (Storage__R2__AccessKeyId, ...), never from a file in the repository.
    public class StorageOptions
    {
        public const string SectionName = "Storage";
        public const string LocalProvider = "Local";
        public const string R2Provider = "R2";

        // "Local" or "R2"
        public string Provider { get; set; } = LocalProvider;

        // The public address files are served from, without a trailing slash.
        // Local: empty (files are served by the API under /uploads).
        // R2: the bucket's custom domain, e.g. https://media.mosatec.com (or its https://pub-....r2.dev address).
        public string PublicBaseUrl { get; set; } = string.Empty;

        public R2Options R2 { get; set; } = new R2Options();

        public bool UsesR2 => string.Equals(Provider, R2Provider, StringComparison.OrdinalIgnoreCase);
    }

    public class R2Options
    {
        // Cloudflare dashboard > R2 > Overview: "Account ID"
        public string AccountId { get; set; } = string.Empty;
        public string AccessKeyId { get; set; } = string.Empty;
        public string SecretAccessKey { get; set; } = string.Empty;
        public string BucketName { get; set; } = string.Empty;
    }
}
