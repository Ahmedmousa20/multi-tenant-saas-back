using Core.Exceptions;
using Core.Models.FileUpload;
using Core.Tenancy;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Services.Error;
using System.Text.RegularExpressions;

namespace Services.FileUpload
{
    public class FileUploadService : IFileUploadService
    {
        private const int DefaultMaxFileSizeMb = 5;

        // The stored extension is decided here from the allowed type, never taken from the client file name.
        private static readonly Dictionary<string, string> AllowedTypes = new Dictionary<string, string>
        {
            { "image/jpeg", ".jpg" },
            { "image/jpg", ".jpg" },
            { "image/png", ".png" },
            { "image/webp", ".webp" },
        };

        // The only shape of a file name this service creates: 32 hex characters + extension.
        private static readonly Regex StoredFileNameRegex = new Regex("^[a-f0-9]{32}\\.(jpg|png|webp)$", RegexOptions.Compiled);

        private readonly ITenantContext _tenantContext;
        private readonly string _rootPath;
        private readonly long _maxFileSizeBytes;

        public FileUploadService(ITenantContext tenantContext, IConfiguration configuration, IHostEnvironment environment)
        {
            _tenantContext = tenantContext;
            _rootPath = UploadPaths.GetRootPath(configuration, environment.ContentRootPath);

            var maxFileSizeMb = configuration.GetValue<int?>("Uploads:MaxFileSizeMb") ?? DefaultMaxFileSizeMb;
            _maxFileSizeBytes = maxFileSizeMb * 1024L * 1024L;
        }

        public async Task<UploadedFileModel> Upload(FileUploadModel model)
        {
            try
            {
                var tenantId = GetTenantId();

                if (model == null || string.IsNullOrWhiteSpace(model.Stream))
                    throw new BusinessValidationException(ErrorMessages.FileInvalid);

                var mimeType = (model.MimeType ?? string.Empty).Trim().ToLowerInvariant();
                if (!AllowedTypes.TryGetValue(mimeType, out var extension))
                    throw new BusinessValidationException(ErrorMessages.FileTypeNotAllowed);

                var bytes = DecodeBase64(model.Stream);

                if (bytes.Length == 0)
                    throw new BusinessValidationException(ErrorMessages.FileInvalid);

                if (bytes.Length > _maxFileSizeBytes)
                    throw new BusinessValidationException(ErrorMessages.FileTooLarge);

                // The declared type must match the real content of the file.
                if (!HasSignature(bytes, extension))
                    throw new BusinessValidationException(ErrorMessages.FileTypeNotAllowed);

                var folder = GetTenantFolder(tenantId);
                Directory.CreateDirectory(folder);

                var fileName = Guid.NewGuid().ToString("N") + extension;
                await File.WriteAllBytesAsync(Path.Combine(folder, fileName), bytes);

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

        public bool Exists(string fileName)
        {
            if (!IsStoredFileName(fileName)) return false;

            return File.Exists(Path.Combine(GetTenantFolder(GetTenantId()), fileName));
        }

        public void Remove(string fileName)
        {
            if (!IsStoredFileName(fileName)) return;

            try
            {
                var path = Path.Combine(GetTenantFolder(GetTenantId()), fileName);
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (IOException)
            {
                // The database no longer points to the file. A file left on the disk is harmless.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        #region Private Helper Methods

        private int GetTenantId()
        {
            return _tenantContext.TenantId ?? throw new ForbiddenException(ErrorMessages.TenantRequired);
        }

        private string GetTenantFolder(int tenantId)
        {
            return Path.Combine(_rootPath, tenantId.ToString());
        }

        private static bool IsStoredFileName(string? fileName)
        {
            return !string.IsNullOrEmpty(fileName) && StoredFileNameRegex.IsMatch(fileName);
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

        private static bool HasSignature(byte[] bytes, string extension)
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
