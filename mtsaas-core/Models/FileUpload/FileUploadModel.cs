using System.ComponentModel.DataAnnotations;

namespace Core.Models.FileUpload
{
    public class FileUploadModel
    {
        [StringLength(260)]
        public string? Name { get; set; }

        [StringLength(100)]
        public string? MimeType { get; set; }

        // The file content as base64 (a data URL is accepted too).
        public string? Stream { get; set; }
    }

    public class UploadedFileModel
    {
        public string FileName { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
    }
}
