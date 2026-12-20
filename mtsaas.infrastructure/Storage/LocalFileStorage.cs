using Core.Storage;

namespace Infrastructure.Storage
{
    // Files in a folder on the server (development, or a single server without R2). Served by the API under /uploads.
    public class LocalFileStorage : IFileStorage
    {
        private readonly string _rootPath;

        public LocalFileStorage(string rootPath)
        {
            _rootPath = Path.GetFullPath(rootPath);
        }

        public async Task SaveAsync(string key, byte[] content, string contentType, CancellationToken cancellationToken = default)
        {
            var path = GetPath(key);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllBytesAsync(path, content, cancellationToken);
        }

        public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(File.Exists(GetPath(key)));
        }

        public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
        {
            try
            {
                var path = GetPath(key);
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

            return Task.CompletedTask;
        }

        // The key is built by the upload service, but it must still stay inside the root folder.
        private string GetPath(string key)
        {
            var path = Path.GetFullPath(Path.Combine(_rootPath, key));
            if (!path.StartsWith(_rootPath + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidOperationException("Invalid storage key.");

            return path;
        }
    }
}
