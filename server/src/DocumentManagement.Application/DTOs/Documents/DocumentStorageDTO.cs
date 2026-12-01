using DocumentManagement.Domain.Enums;
using DocumentManagement.Domain.ValueObject;

namespace DocumentManagement.Application.DTOs.Documents
{
    public sealed record DocumentStorageDTO(
        Guid Id,
        string FileName,
        MimeType MimeType,
        string StorageKey,
        StorageProvider StorageProvider
        );
}
