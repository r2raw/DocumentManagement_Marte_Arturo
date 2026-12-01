using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Domain.Common;
using MediatR;


namespace DocumentManagement.Application.Features.Documents.DeleteDocument
{
    public sealed class DeleteDocumentHandler : IRequestHandler<DeleteDocumentCommand, Result<DeleteDocumentResult>>
    {
        private readonly IDocumentRepository _documents;
        private readonly IUnitOfWork _unitOfWork;
        public DeleteDocumentHandler(IDocumentRepository documents, IUnitOfWork unitOfWork)
        {
            _documents = documents;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<DeleteDocumentResult>> Handle(DeleteDocumentCommand request, CancellationToken ct)
        {
            if (!await _documents.DeleteDocumentAsync(request.id, ct))
                return Error.NotFound("Document", request.id);

            await _unitOfWork.SaveChangesAsync(ct);
            return new DeleteDocumentResult(request.id);
        }

    }
}
