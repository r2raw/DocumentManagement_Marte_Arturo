using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Application.Abstractions.Storage;
using DocumentManagement.Domain.Entity;
using DocumentManagement.Domain.ValueObject;
using MediatR;

namespace DocumentManagement.Application.Features.Documents.UploadDocument
{
    public sealed class UploadDocumentHandler
        : IRequestHandler<UploadDocumentCommand, UploadDocumentResult>
    {
        private readonly IDocumentRepository _documents;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IFileStorageService _fileStorage;

        public UploadDocumentHandler(
            IDocumentRepository documents,
            IUnitOfWork unitOfWork,
            IFileStorageService fileStorage)
        {
            _documents = documents;
            _unitOfWork = unitOfWork;
            _fileStorage = fileStorage;
        }

        public async Task<UploadDocumentResult> Handle(
            UploadDocumentCommand request,
            CancellationToken ct)
        {
            // Normalize the original filename.
            var originalFileName = Path.GetFileName(
                request.OriginalFileName.Replace('\\', '/'));

            // Validate the declared MIME type.
            var mimeType = MimeType.Create(request.ContentType);

            // Buffer the file with an enforced size limit.
            await using var content = await ReadFileAsync(
                request.Content, ct);

            var fileSize = checked((int)content.Length);

            // Generate a unique display filename.
            var fileName = await GenerateUniqueFileNameAsync(
                originalFileName, ct);

            // Upload the physical file.
            var storageResult = await _fileStorage.UploadAsync(
                content,
                mimeType.Value,
                ct
            );

            try
            {
                // Create the domain entity.
                var document = Document.Create(
                    fileName,
                    originalFileName,
                    mimeType,
                    storageResult.StorageKey,
                    fileSize,
                    storageResult.Provider
                );

                await _documents.AddAsync(document, ct);

                await _unitOfWork.SaveChangesAsync();

                return new UploadDocumentResult(document.Id);
            }
            catch
            {
                // Compensate for a failed metadata operation.
                await _fileStorage.DeleteAsync(
                    storageResult.StorageKey,
                    storageResult.Provider,
                    CancellationToken.None
                );

                throw;
            }
        }

        private async Task<string> GenerateUniqueFileNameAsync(
            string fileName,
            CancellationToken ct = default)
        {
            var name = Path.GetFileNameWithoutExtension(fileName);
            var extension = Path.GetExtension(fileName);

            var candidate = fileName;
            var counter = 1;

            while (await _documents.FileNameExistsAsync(candidate, ct))
            {
                var suffix = $" ({counter++})";

                var availableLength =
                    Document.MaxFileNameLength
                    - extension.Length
                    - suffix.Length;

                if (availableLength <= 0)
                    throw new ArgumentException(
                        "File extension is too long.");

                var truncatedName = name.Length > availableLength
                    ? name[..availableLength]
                    : name;

                candidate = $"{truncatedName}{suffix}{extension}";
            }

            return candidate;
        }

        private static async Task<MemoryStream> ReadFileAsync(
            Stream source,
            CancellationToken ct)
        {
            var result = new MemoryStream();

            try
            {
                var buffer = new byte[81920];
                int bytesRead;

                while ((bytesRead = await source.ReadAsync(
                    buffer.AsMemory(), ct)) > 0)
                {
                    if (result.Length + bytesRead > Document.MaxFileSize)
                        throw new InvalidDataException(
                            "File size exceeds the maximum allowed size.");

                    await result.WriteAsync(
                        buffer.AsMemory(0, bytesRead), ct);
                }

                if (result.Length == 0)
                    throw new InvalidDataException(
                        "File cannot be empty.");

                result.Position = 0;

                return result;
            }
            catch
            {
                await result.DisposeAsync();
                throw;
            }
        }
    }
}