using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;

namespace Services.Certificates
{
    // Private key: signs the tokens. Registered as a singleton, the key is read once.
    public class SigningAudienceCertificate : IDisposable
    {
        private readonly RSA rsa;
        private readonly SigningCredentials _signingCredentials;

        public SigningAudienceCertificate(IWebHostEnvironment webHostEnvironment, IConfiguration configuration)
        {
            rsa = RSA.Create();

            var privateKeyPath = AuthenticationKeys.EnsureKeys(webHostEnvironment, configuration).PrivateKeyPath;
            string privateKey = File.ReadAllText(privateKeyPath);
            rsa.ImportFromPem(privateKey.ToCharArray());

            _signingCredentials = new SigningCredentials(
                key: new RsaSecurityKey(rsa),
                algorithm: SecurityAlgorithms.RsaSha256);
        }

        public SigningCredentials GetAudienceSigningKey()
        {
            return _signingCredentials;
        }

        public void Dispose()
        {
            rsa?.Dispose();
        }
    }
}
