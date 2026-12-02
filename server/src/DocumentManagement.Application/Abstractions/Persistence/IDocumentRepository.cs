using DocumentManagement.Application.DTOs.Documents;
using DocumentManagement.Domain.Entity;

namespace DocumentManagement.Application.Abstractions.Persistence
{
    public interface IDocumentRepository
    {
        Task AddAsync(Document document, CancellationToken ct = default!);

        Task<bool> FileNameExistsAsync(string fileName,CancellationToken ct = default);

        Task<(List<DocumentListItemDTO> Items, int Total)> GetPaginatedDocuments(
        string? search,
        int take,
        int skip,
        string? sortBy,
        bool sortDesc,
        CancellationToken cancellationToken = default,
        bool archived = false);

        Task<Document?> GetActiveDocumentAsync(Guid id, CancellationToken cancellationToken = default);

        Task<DocumentStorageDTO?> GetDocumentStorageAsync(Guid id,CancellationToken ct = default);

        Task<bool>  DeleteDocumentAsync(Guid id, CancellationToken cancellationToken = default);
        Task<bool> RestoreDocumentAsync(Guid id, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<Guid>> GetExpiredArchivedDocumentIdsAsync(
            DateTimeOffset cutoffUtc, DateTimeOffset nowUtc, int take, CancellationToken ct);

        Task<Document?> TryClaimArchivedDocumentAsync(
            Guid id, DateTimeOffset cutoffUtc, DateTimeOffset nowUtc, DateTimeOffset leaseUntilUtc, CancellationToken ct);

        void Remove(Document document);

        void Detach(Document document);
    }
}
