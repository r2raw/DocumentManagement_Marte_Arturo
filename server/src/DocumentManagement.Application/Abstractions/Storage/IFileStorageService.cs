using DocumentManagement.Domain.Enums;

namespace DocumentManagement.Application.Abstractions.Storage
{
    public interface IFileStorageService
    {
        Task<FileStorageResult> UploadAsync(
            Stream content,
            string contentType,
            CancellationToken ct = default);

        Task<Stream> DownloadAsync(
            string storageKey,
            StorageProvider provider,
            CancellationToken ct = default);

        Task DeleteAsync(
    string storageKey,
    StorageProvider provider,
    CancellationToken ct = default);
    }
}