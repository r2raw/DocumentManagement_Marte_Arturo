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
        CancellationToken cancellationToken = default);

        Task<DocumentDTO> GetDocument(Guid id, CancellationToken cancellationToken = default);
    }
}
