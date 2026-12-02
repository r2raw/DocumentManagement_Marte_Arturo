using DocumentManagement.Domain.ValueObject;

namespace DocumentManagement.Application.DTOs.Documents
{
    public sealed record DocumentListItemDTO(
        Guid Id,
        string FileName,
        int FileSize,
        string MimeType,
        DateTimeOffset CreatedAtUtc,
        DateTimeOffset? ArchivedAtUtc = null
        );
}
