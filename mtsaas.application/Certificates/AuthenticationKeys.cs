using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using System.Security.Cryptography;

namespace Services.Certificates
{
    // Locates the RSA key pair used to sign and validate the JWT tokens.
    // The keys live outside wwwroot (so they can never be served as static files)
    // and are generated on first run when they do not exist.
    public static class AuthenticationKeys
    {
        private const string PrivateKeyFileName = "private_key.pem";
        private const string PublicKeyFileName = "public_key.pem";
        private static readonly object _lock = new();

        public static (string PrivateKeyPath, string PublicKeyPath) EnsureKeys(IWebHostEnvironment webHostEnvironment, IConfiguration configuration)
        {
            var keysPath = configuration["JWT:KeysPath"];
            if (string.IsNullOrWhiteSpace(keysPath))
                keysPath = "Keys";

            var folder = Path.IsPathRooted(keysPath)
                ? keysPath
                : Path.Combine(webHostEnvironment.ContentRootPath, keysPath);

            var privateKeyPath = Path.Combine(folder, PrivateKeyFileName);
            var publicKeyPath = Path.Combine(folder, PublicKeyFileName);

            lock (_lock)
            {
                if (!File.Exists(privateKeyPath) || !File.Exists(publicKeyPath))
                {
                    Directory.CreateDirectory(folder);

                    using var rsa = RSA.Create(2048);
                    File.WriteAllText(privateKeyPath, rsa.ExportRSAPrivateKeyPem());
                    File.WriteAllText(publicKeyPath, rsa.ExportSubjectPublicKeyInfoPem());
                }
            }

            return (privateKeyPath, publicKeyPath);
        }
    }
}
