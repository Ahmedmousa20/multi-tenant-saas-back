using Core.Models.FileUpload;

namespace Services.FileUpload
{
    // Product images are stored on the server disk, one folder per tenant: {Uploads:RootPath}/{tenant_id}/{file_name}
    public interface IFileUploadService
    {
        // Saves an image for the current tenant and returns the stored file name and its public URL.
        Task<UploadedFileModel> Upload(FileUploadModel model);

        // true when the file is in the folder of the current tenant.
        bool Exists(string fileName);

        // Deletes a file of the current tenant. A missing file is not an error.
        void Remove(string fileName);
    }
}
