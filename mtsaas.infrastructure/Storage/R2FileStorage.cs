using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Core.Storage;
using System.Net;

namespace Infrastructure.Storage
{
    // Cloudflare R2 through its S3-compatible API. Downloads (egress) are free; files are read by the browser
    // straight from Storage:PublicBaseUrl, so the API only writes, checks and deletes.
    public sealed class R2FileStorage : IFileStorage, IDisposable
    {
        // File names are random and never reused, so browsers and Cloudflare's cache can keep a file for a year.
        private const string CacheControl = "public, max-age=31536000, immutable";

        private readonly AmazonS3Client _client;
        private readonly string _bucketName;

        public R2FileStorage(R2Options options)
        {
            if (string.IsNullOrWhiteSpace(options.AccountId)
                || string.IsNullOrWhiteSpace(options.AccessKeyId)
                || string.IsNullOrWhiteSpace(options.SecretAccessKey)
                || string.IsNullOrWhiteSpace(options.BucketName))
            {
                throw new InvalidOperationException(
                    "Storage:Provider is R2 but Storage:R2 is incomplete (AccountId, AccessKeyId, SecretAccessKey, BucketName).");
            }

            _bucketName = options.BucketName.Trim();

            var config = new AmazonS3Config
            {
                ServiceURL = $"https://{options.AccountId.Trim()}.r2.cloudflarestorage.com",
                AuthenticationRegion = "auto",
                ForcePathStyle = true,
                // R2 does not support every checksum the AWS SDK adds by default.
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            };

            _client = new AmazonS3Client(new BasicAWSCredentials(options.AccessKeyId.Trim(), options.SecretAccessKey.Trim()), config);
        }

        public async Task SaveAsync(string key, byte[] content, string contentType, CancellationToken cancellationToken = default)
        {
            using var stream = new MemoryStream(content, writable: false);

            var request = new PutObjectRequest
            {
                BucketName = _bucketName,
                Key = key,
                InputStream = stream,
                ContentType = contentType,
                // R2 does not support streaming (chunked) payload signing.
                DisablePayloadSigning = true,
                DisableDefaultChecksumValidation = true,
            };
            request.Headers.CacheControl = CacheControl;

            await _client.PutObjectAsync(request, cancellationToken);
        }

        public async Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
        {
            try
            {
                await _client.GetObjectMetadataAsync(_bucketName, key, cancellationToken);
                return true;
            }
            catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                return false;
            }
        }

        public async Task DeleteAsync(string key, CancellationToken cancellationToken = default)
        {
            // S3 answers success for a key that does not exist.
            await _client.DeleteObjectAsync(_bucketName, key, cancellationToken);
        }

        public void Dispose()
        {
            _client.Dispose();
        }
    }
}
