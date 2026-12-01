using MediatR;

namespace DocumentManagement.Application.Features.Documents.UploadDocument
{
    public sealed record UploadDocumentCommand(
        string OriginalFileName,
        string ContentType,
        long FileSize,
        Stream Content
    ) : IRequest<UploadDocumentResult>;

    public sealed record UploadDocumentResult(Guid Id);
}