using DocumentManagement.Application.DTOs.Documents;
using DocumentManagement.Domain.Common;
using MediatR;

namespace DocumentManagement.Application.Features.Documents.DownloadDocument
{
    public sealed record DownloadDocumentQuery(Guid id) : IRequest<Result<DownloadDocumentResultDTO>>;
}
