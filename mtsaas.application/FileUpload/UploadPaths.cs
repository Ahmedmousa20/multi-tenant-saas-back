using Microsoft.Extensions.Configuration;

namespace Services.FileUpload
{
    public static class UploadPaths
    {
        // Public address of the uploads folder (served as static files in Program.cs).
        public const string RequestPath = "/uploads";

        // Uploads:RootPath can be absolute, or relative to the application folder.
        public static string GetRootPath(IConfiguration configuration, string contentRootPath)
        {
            var configured = configuration["Uploads:RootPath"];
            if (string.IsNullOrWhiteSpace(configured))
                configured = "uploads";

            return Path.IsPathRooted(configured) ? configured : Path.Combine(contentRootPath, configured);
        }

        public static string GetUrl(int tenantId, string fileName)
        {
            return $"{RequestPath}/{tenantId}/{fileName}";
        }
    }
}
