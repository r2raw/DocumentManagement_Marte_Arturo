using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Application.Abstractions.Storage;
using MediatR;

namespace DocumentManagement.Application.Features.Documents.GetDocument;

public sealed record GetDocumentQuery(Guid Id) : IRequest<DocumentPreview?>;

public sealed record DocumentPreview(Stream Content, string ContentType);

public sealed class GetDocumentQueryHandler(
    IDocumentRepository documents,
    IFileStorageService storage) : IRequestHandler<GetDocumentQuery, DocumentPreview?>
{
    public async Task<DocumentPreview?> Handle(GetDocumentQuery request, CancellationToken ct)
    {
        var document = await documents.GetActiveDocumentAsync(request.Id, ct);
        if (document is null)
            return null;

        try
        {
            var content = await storage.DownloadAsync(document.StorageKey, document.StorageProvider, ct);
            return new DocumentPreview(content, document.MimeType.Value);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }
}
