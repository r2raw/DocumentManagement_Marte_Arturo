using DocumentManagement.Domain.Enums;

namespace DocumentManagement.Application.Abstractions.Storage
{
    public sealed record FileStorageResult(
        string StorageKey,
        StorageProvider Provider
    );
}