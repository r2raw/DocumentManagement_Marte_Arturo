

using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Application.Abstractions.Storage;
using DocumentManagement.Application.Common;
using DocumentManagement.Application.DTOs.Documents;
using DocumentManagement.Domain.Common;
using MediatR;

namespace DocumentManagement.Application.Features.Documents.DownloadDocument
{
    public sealed class DownloadDocumentHandler : IRequestHandler<DownloadDocumentQuery, Result<DownloadDocumentResultDTO>>
        {
        private readonly IDocumentRepository _documents;
        private readonly IFileStorageService _fileStorageService;
        public DownloadDocumentHandler(IDocumentRepository documents, IFileStorageService fileStorageService) 
        {
            _documents = documents;
            _fileStorageService = fileStorageService;
        }

        public async Task<Result<DownloadDocumentResultDTO>> Handle(DownloadDocumentQuery request, CancellationToken ct)
        {
            var document = await _documents.GetDocumentStorageAsync(request.id, ct);

            if (document == null) 
            {
                throw new DocumentNotFoundException();
            }

            var content = await _fileStorageService.DownloadAsync(
                document.StorageKey,
                document.StorageProvider, ct
                );

            return Result<DownloadDocumentResultDTO>.Success(
            new DownloadDocumentResultDTO(
                content,
                document.FileName,
                document.MimeType.Value
            ));
        }
    }
}
