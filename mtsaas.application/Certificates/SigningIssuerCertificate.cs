using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;

namespace Services.Certificates
{
    // Public key: validates the tokens on every request.
    public class SigningIssuerCertificate : IDisposable
    {
        private readonly RSA rsa;
        private readonly string _publicKeyPath;

        public SigningIssuerCertificate(IWebHostEnvironment webHostEnvironment, IConfiguration configuration)
        {
            rsa = RSA.Create();
            _publicKeyPath = AuthenticationKeys.EnsureKeys(webHostEnvironment, configuration).PublicKeyPath;
        }

        public RsaSecurityKey GetIssuerSigningKey()
        {
            string publicKey = File.ReadAllText(_publicKeyPath);
            rsa.ImportFromPem(publicKey.ToCharArray());

            return new RsaSecurityKey(rsa);
        }

        public void Dispose()
        {
            rsa?.Dispose();
        }
    }
}
