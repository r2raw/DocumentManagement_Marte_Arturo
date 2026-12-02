using DocumentManagement.Application.Abstractions.Storage;
using DocumentManagement.Application.Common;
using DocumentManagement.Domain.Enums;

namespace DocumentManagement.Infrastructure.Storage;

internal sealed class CloudFileStorageService : IFileStorageService
{
    public Task<FileStorageResult> UploadAsync(Stream content, string contentType, CancellationToken ct = default) =>
        Unavailable<FileStorageResult>(ct);

    public Task<Stream> DownloadAsync(string storageKey, StorageProvider provider, CancellationToken ct = default) =>
        Unavailable<Stream>(ct);

    public Task DeleteAsync(string storageKey, StorageProvider provider, CancellationToken ct = default) =>
        Unavailable<object>(ct);

    private static Task<T> Unavailable<T>(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromException<T>(new StorageUnavailableException("Cloud file storage is not configured."));
    }
}
