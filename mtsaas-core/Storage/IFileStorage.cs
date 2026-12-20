namespace Core.Storage
{
    // Where uploaded files live. The key is a relative path such as "{tenant_id}/{file_name}".
    // Storage:Provider picks the implementation: "Local" (a folder on the server, for development) or "R2" (Cloudflare R2).
    public interface IFileStorage
    {
        Task SaveAsync(string key, byte[] content, string contentType, CancellationToken cancellationToken = default);

        Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default);

        // A missing file is not an error.
        Task DeleteAsync(string key, CancellationToken cancellationToken = default);
    }
}
