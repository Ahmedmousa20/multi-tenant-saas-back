using Core.Models.FileUpload;

namespace Services.FileUpload
{
    // Uploaded files are kept in IFileStorage (Cloudflare R2, or a local folder in development),
    // one folder per tenant: {tenant_id}/{file_name}
    public interface IFileUploadService
    {
        // Saves an image (stored as WebP) or a short MP4 video for the current tenant
        // and returns the stored file name and its public URL.
        Task<UploadedFileModel> Upload(FileUploadModel model);

        // true when the image was uploaded by the current tenant. Videos are not images.
        Task<bool> ImageExists(string fileName);

        // Deletes a file of the current tenant. A missing file is not an error.
        Task Remove(string fileName);
    }
}
