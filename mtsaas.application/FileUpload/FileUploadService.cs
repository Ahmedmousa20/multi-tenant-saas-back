using Core.Exceptions;
using Core.Models.FileUpload;
using Core.Storage;
using Core.Tenancy;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Services.Error;
using System.Text.RegularExpressions;

namespace Services.FileUpload
{
    public class FileUploadService : IFileUploadService
    {
        private const int DefaultMaxFileSizeMb = 10;
        private const int DefaultMaxVideoSizeMb = 20;
        private const int DefaultMaxVideoSeconds = 60;

        private const string WebpExtension = ".webp";
        private const string WebpMimeType = "image/webp";
        private const string Mp4Extension = ".mp4";
        private const string Mp4MimeType = "video/mp4";

        // The accepted image types. Whatever the type, the stored file is WebP.
        private static readonly Dictionary<string, string> AllowedImageTypes = new Dictionary<string, string>
        {
            { "image/jpeg", ".jpg" },
            { "image/jpg", ".jpg" },
            { "image/png", ".png" },
            { "image/webp", ".webp" },
        };

        // The only shapes of a file name this service creates: 32 hex characters + extension.
        // jpg and png are images uploaded before the WebP conversion.
        private static readonly Regex StoredImageNameRegex = new Regex("^[a-f0-9]{32}\\.(jpg|png|webp)$", RegexOptions.Compiled);
        private static readonly Regex StoredFileNameRegex = new Regex("^[a-f0-9]{32}\\.(jpg|png|webp|mp4)$", RegexOptions.Compiled);

        private readonly ITenantContext _tenantContext;
        private readonly IFileStorage _storage;
        private readonly ILogger<FileUploadService> _logger;
        private readonly long _maxFileSizeBytes;
        private readonly long _maxVideoSizeBytes;
        private readonly int _maxVideoSeconds;
        private readonly ImageOptimizer.Settings _imageSettings;

        public FileUploadService(ITenantContext tenantContext, IFileStorage storage, IConfiguration configuration, ILogger<FileUploadService> logger)
        {
            _tenantContext = tenantContext;
            _storage = storage;
            _logger = logger;

            _maxFileSizeBytes = (configuration.GetValue<int?>("Uploads:MaxFileSizeMb") ?? DefaultMaxFileSizeMb) * 1024L * 1024L;
            _maxVideoSizeBytes = (configuration.GetValue<int?>("Uploads:MaxVideoSizeMb") ?? DefaultMaxVideoSizeMb) * 1024L * 1024L;
            _maxVideoSeconds = configuration.GetValue<int?>("Uploads:MaxVideoSeconds") ?? DefaultMaxVideoSeconds;

            _imageSettings = new ImageOptimizer.Settings
            {
                MaxDimension = configuration.GetValue<int?>("Uploads:MaxImageDimension") ?? 1600,
                Quality = configuration.GetValue<int?>("Uploads:ImageQuality") ?? 80,
                TargetKb = configuration.GetValue<int?>("Uploads:TargetImageKb") ?? 150,
            };
        }

        public async Task<UploadedFileModel> Upload(FileUploadModel model)
        {
            try
            {
                var tenantId = GetTenantId();

                if (model == null || string.IsNullOrWhiteSpace(model.Stream))
                    throw new BusinessValidationException(ErrorMessages.FileInvalid);

                var mimeType = (model.MimeType ?? string.Empty).Trim().ToLowerInvariant();
                var bytes = DecodeBase64(model.Stream);

                if (bytes.Length == 0)
                    throw new BusinessValidationException(ErrorMessages.FileInvalid);

                var (content, extension, contentType) = mimeType == Mp4MimeType
                    ? (CheckVideo(bytes), Mp4Extension, Mp4MimeType)
                    : (ConvertImage(bytes, mimeType), WebpExtension, WebpMimeType);

                var fileName = Guid.NewGuid().ToString("N") + extension;
                await _storage.SaveAsync(UploadPaths.GetKey(tenantId, fileName), content, contentType);

                return new UploadedFileModel
                {
                    FileName = fileName,
                    Url = UploadPaths.GetUrl(tenantId, fileName)
                };
            }
            catch (CustomException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ExternalServiceException(ErrorMessages.ServiceUnavailable, ex);
            }
        }

        public async Task<bool> ImageExists(string fileName)
        {
            if (string.IsNullOrEmpty(fileName) || !StoredImageNameRegex.IsMatch(fileName)) return false;

            try
            {
                return await _storage.ExistsAsync(UploadPaths.GetKey(GetTenantId(), fileName));
            }
            catch (CustomException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ExternalServiceException(ErrorMessages.ServiceUnavailable, ex);
            }
        }

        public async Task Remove(string fileName)
        {
            if (string.IsNullOrEmpty(fileName) || !StoredFileNameRegex.IsMatch(fileName)) return;

            try
            {
                await _storage.DeleteAsync(UploadPaths.GetKey(GetTenantId(), fileName));
            }
            catch (Exception ex) when (ex is not CustomException)
            {
                // The database no longer points to the file. A file left in the storage is harmless.
                _logger.LogWarning(ex, "Could not delete the uploaded file {FileName}", fileName);
            }
        }

        #region Private Helper Methods

        private byte[] ConvertImage(byte[] bytes, string mimeType)
        {
            if (!AllowedImageTypes.TryGetValue(mimeType, out var extension))
                throw new BusinessValidationException(ErrorMessages.FileTypeNotAllowed);

            if (bytes.Length > _maxFileSizeBytes)
                throw new BusinessValidationException(ErrorMessages.FileTooLarge);

            // The declared type must match the real content of the file.
            if (!HasImageSignature(bytes, extension))
                throw new BusinessValidationException(ErrorMessages.FileTypeNotAllowed);

            return ImageOptimizer.ToWebp(bytes, _imageSettings)
                ?? throw new BusinessValidationException(ErrorMessages.FileInvalid);
        }

        private byte[] CheckVideo(byte[] bytes)
        {
            if (bytes.Length > _maxVideoSizeBytes)
                throw new BusinessValidationException(ErrorMessages.FileTooLarge);

            if (!VideoInspector.IsMp4(bytes))
                throw new BusinessValidationException(ErrorMessages.FileTypeNotAllowed);

            var seconds = VideoInspector.GetMp4DurationSeconds(bytes)
                ?? throw new BusinessValidationException(ErrorMessages.FileInvalid);

            if (seconds > _maxVideoSeconds)
                throw new BusinessValidationException(ErrorMessages.VideoTooLong);

            return bytes;
        }

        private int GetTenantId()
        {
            return _tenantContext.TenantId ?? throw new ForbiddenException(ErrorMessages.TenantRequired);
        }

        private static byte[] DecodeBase64(string stream)
        {
            var base64 = stream.Trim();

            // "data:image/png;base64,...." -> the part after the comma
            if (base64.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                var commaIndex = base64.IndexOf(',');
                if (commaIndex < 0)
                    throw new BusinessValidationException(ErrorMessages.FileInvalid);

                base64 = base64.Substring(commaIndex + 1);
            }

            try
            {
                return Convert.FromBase64String(base64);
            }
            catch (FormatException)
            {
                throw new BusinessValidationException(ErrorMessages.FileInvalid);
            }
        }

        private static bool HasImageSignature(byte[] bytes, string extension)
        {
            switch (extension)
            {
                case ".jpg":
                    return bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
                case ".png":
                    return bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47;
                case ".webp":
                    // "RIFF" .... "WEBP"
                    return bytes.Length > 12
                        && bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46
                        && bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50;
                default:
                    return false;
            }
        }

        #endregion
    }
}
