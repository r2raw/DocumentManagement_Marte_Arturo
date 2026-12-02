using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Application.DTOs.Documents;
using DocumentManagement.Application.DTOs.Pagination;
using DocumentManagement.Domain.Common;
using MediatR;

namespace DocumentManagement.Application.Features.Documents.PaginatedDocument
{
    public sealed class PaginatedDocumentQueryHandler : IRequestHandler<PaginatedDocumentQuery, Result<PagedResult<DocumentListItemDTO>>>
    {

        private readonly IDocumentRepository _documents;
        public PaginatedDocumentQueryHandler(IDocumentRepository documents)
        {
            _documents = documents;
        }

        public async Task<Result<PagedResult<DocumentListItemDTO>>> Handle(PaginatedDocumentQuery request, CancellationToken ct)
        {
            var (items, total) = await _documents.GetPaginatedDocuments(
                request.Search, request.Take, request.Skip, request.SortBy, request.SortDesc, ct, request.Archived);

            return new PagedResult<DocumentListItemDTO>(items, total);
        }
    }
}
