using DocumentManagement.Application.DTOs.Documents;
using DocumentManagement.Application.DTOs.Pagination;
using DocumentManagement.Domain.Common;
using MediatR;

namespace DocumentManagement.Application.Features.Documents.PaginatedDocument
{
    public sealed record PaginatedDocumentQuery(
        string? Search,
        int Take,
        int Skip,
        string? SortBy,
        bool SortDesc,
        bool Archived = false
        ) : IRequest<Result<PagedResult<DocumentListItemDTO>>>;
}
