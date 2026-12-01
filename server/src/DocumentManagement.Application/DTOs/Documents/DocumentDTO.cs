using DocumentManagement.Domain.ValueObject;

namespace DocumentManagement.Application.DTOs.Documents
{
    public sealed record DocumentDTO
    (
        Guid Id,
        string FileName,
        string OriginalFileName,
        MimeType MimeType,
        int FileSize,
        string StorageKey
    );
}
