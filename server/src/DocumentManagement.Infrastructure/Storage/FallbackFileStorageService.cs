using DocumentManagement.Application.Abstractions.Storage;
using DocumentManagement.Application.Common;
using DocumentManagement.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace DocumentManagement.Infrastructure.Storage
{
    public sealed class FallbackFileStorageService
        : IFileStorageService
    {
        private readonly IFileStorageService _primary;
        private readonly LocalFileStorageService _fallback;
        private readonly ILogger<FallbackFileStorageService> _logger;

        public FallbackFileStorageService(
            IFileStorageService primary,
            LocalFileStorageService fallback,
            ILogger<FallbackFileStorageService> logger)
        {
            _primary = primary;
            _fallback = fallback;
            _logger = logger;
        }

        public async Task<FileStorageResult> UploadAsync(
            Stream content,
            string contentType,
            CancellationToken ct = default)
        {
            if (!content.CanSeek)
                throw new ArgumentException(
                    "Fallback storage requires a seekable stream.");

            var originalPosition = content.Position;

            try
            {
                return await _primary.UploadAsync(
                    content,
                    contentType,
                    ct
                );
            }
            catch (StorageUnavailableException ex)
                when (!ct.IsCancellationRequested)
            {
                _logger.LogWarning(
                    ex,
                    "Cloud storage unavailable. Using local storage.");

                // Reset the stream before attempting another upload.
                content.Position = originalPosition;

                return await _fallback.UploadAsync(
                    content,
                    contentType,
                    ct
                );
            }
        }

        public Task<Stream> DownloadAsync(
            string storageKey,
            StorageProvider provider,
            CancellationToken ct = default)
        {
            return ResolveProvider(provider)
                .DownloadAsync(storageKey, provider, ct);
        }

        public Task DeleteAsync(
            string storageKey,
            StorageProvider provider,
            CancellationToken ct = default)
        {
            return ResolveProvider(provider)
                .DeleteAsync(storageKey, provider, ct);
        }

        private IFileStorageService ResolveProvider(
            StorageProvider provider)
        {
            return provider switch
            {
                StorageProvider.Cloud => _primary,
                StorageProvider.Local => _fallback,

                _ => throw new ArgumentOutOfRangeException(
                    nameof(provider))
            };
        }
    }
}