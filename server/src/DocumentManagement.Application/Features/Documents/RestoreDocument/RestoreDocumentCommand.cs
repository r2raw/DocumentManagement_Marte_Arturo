using DocumentManagement.Application.Abstractions.Persistence;
using MediatR;

namespace DocumentManagement.Application.Features.Documents.RestoreDocument;

public sealed record RestoreDocumentCommand(Guid Id) : IRequest<bool>;

public sealed class RestoreDocumentHandler(IDocumentRepository documents, IUnitOfWork unitOfWork)
    : IRequestHandler<RestoreDocumentCommand, bool>
{
    public async Task<bool> Handle(RestoreDocumentCommand request, CancellationToken ct)
    {
        if (!await documents.RestoreDocumentAsync(request.Id, ct))
            return false;

        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }
}
