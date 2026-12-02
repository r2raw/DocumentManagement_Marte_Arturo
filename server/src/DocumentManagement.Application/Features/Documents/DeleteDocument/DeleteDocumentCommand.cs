using DocumentManagement.Domain.Common;
using MediatR;

namespace DocumentManagement.Application.Features.Documents.DeleteDocument
{
    public sealed record DeleteDocumentCommand(Guid id) : IRequest<Result<DeleteDocumentResult>>;


    public sealed record DeleteDocumentResult(Guid Id);

}
