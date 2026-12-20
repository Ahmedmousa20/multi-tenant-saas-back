using Microsoft.Extensions.Configuration;

namespace Services.FileUpload
{
    public static class UploadPaths
    {
        // Public address of the local uploads folder (served as static files in Program.cs when Storage:Provider is Local).
        public const string RequestPath = "/uploads";

        // Where the browser loads files from: "/uploads" for local storage, or the R2 public address
        // (Storage:PublicBaseUrl, e.g. https://media.mosatec.com). Set once at startup by ConfigurePublicBaseUrl.
        public static string PublicBaseUrl { get; private set; } = RequestPath;

        public static void ConfigurePublicBaseUrl(string? publicBaseUrl)
        {
            PublicBaseUrl = string.IsNullOrWhiteSpace(publicBaseUrl) ? RequestPath : publicBaseUrl.Trim().TrimEnd('/');
        }

        // Uploads:RootPath can be absolute, or relative to the application folder.
        public static string GetRootPath(IConfiguration configuration, string contentRootPath)
        {
            var configured = configuration["Uploads:RootPath"];
            if (string.IsNullOrWhiteSpace(configured))
                configured = "uploads";

            return Path.IsPathRooted(configured) ? configured : Path.Combine(contentRootPath, configured);
        }

        // The same key is used in every storage: {tenant_id}/{file_name}
        public static string GetKey(int tenantId, string fileName)
        {
            return $"{tenantId}/{fileName}";
        }

        public static string GetUrl(int tenantId, string fileName)
        {
            return $"{PublicBaseUrl}/{GetKey(tenantId, fileName)}";
        }
    }
}
