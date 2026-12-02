using DocumentManagement.Application.Abstractions.Storage;
using DocumentManagement.Domain.Entity;
using DocumentManagement.Domain.Enums;
using Microsoft.Extensions.Options;

namespace DocumentManagement.Infrastructure.Storage
{
    public sealed class LocalFileStorageService
        : IFileStorageService
    {
        private readonly string _rootPath;

        public LocalFileStorageService(
            IOptions<LocalStorageOptions> options)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(
                options.Value.RootPath);

            _rootPath = Path.GetFullPath(options.Value.RootPath);

            Directory.CreateDirectory(_rootPath);
        }

        public async Task<FileStorageResult> UploadAsync(
            Stream content,
            string contentType,
            CancellationToken ct = default)
        {
            var storageKey = Guid.NewGuid().ToString("N");
            var filePath = GetFilePath(storageKey);

            var fileCreated = false;

            try
            {
                await using (var fileStream = new FileStream(
                    filePath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 81920,
                    useAsync: true))
                {
                    fileCreated = true;

                    var buffer = new byte[81920];
                    long totalBytes = 0;

                    int bytesRead;

                    while ((bytesRead = await content.ReadAsync(
                        buffer.AsMemory(), ct)) > 0)
                    {
                        totalBytes += bytesRead;

                        if (totalBytes > Document.MaxFileSize)
                            throw new InvalidDataException(
                                "File exceeds the maximum size.");

                        await fileStream.WriteAsync(
                            buffer.AsMemory(0, bytesRead), ct);
                    }

                    if (totalBytes == 0)
                        throw new InvalidDataException(
                            "File cannot be empty.");
                }

                return new FileStorageResult(
                    storageKey,
                    StorageProvider.Local
                );
            }
            catch
            {
                if (fileCreated)
                    File.Delete(filePath);

                throw;
            }
        }

        public Task<Stream> DownloadAsync(
            string storageKey,
            StorageProvider provider,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            EnsureLocalProvider(provider);

            Stream stream = new FileStream(
                GetFilePath(storageKey),
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 81920,
                useAsync: true
            );

            return Task.FromResult(stream);
        }

        public Task DeleteAsync(
            string storageKey,
            StorageProvider provider,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            EnsureLocalProvider(provider);
            File.Delete(GetFilePath(storageKey));

            return Task.CompletedTask;
        }

        private string GetFilePath(string storageKey)
        {
            if (!Guid.TryParseExact(storageKey, "N", out _))
                throw new ArgumentException(
                    "Invalid storage key.", nameof(storageKey));

            return Path.Combine(_rootPath, storageKey);
        }

        private static void EnsureLocalProvider(
            StorageProvider provider)
        {
            if (provider != StorageProvider.Local)
                throw new InvalidOperationException(
                    "The document is not stored locally.");
        }
    }
}
