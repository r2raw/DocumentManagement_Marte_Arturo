using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Application.Abstractions.Storage;
using DocumentManagement.Domain.Common;
using MediatR;
using Microsoft.Extensions.Logging;

namespace DocumentManagement.Application.Features.Documents.PurgeArchivedDocuments;

public sealed class PurgeArchivedDocumentsHandler(
    IDocumentRepository documents,
    IUnitOfWork unitOfWork,
    IFileStorageService storage,
    TimeProvider clock,
    ILogger<PurgeArchivedDocumentsHandler> logger)
    : IRequestHandler<PurgeArchivedDocumentsCommand, Result<PurgeArchivedDocumentsResult>>
{
    private static readonly TimeSpan ClaimDuration = TimeSpan.FromMinutes(5);

    public async Task<Result<PurgeArchivedDocumentsResult>> Handle(
        PurgeArchivedDocumentsCommand request, CancellationToken ct)
    {
        var ids = await documents.GetExpiredArchivedDocumentIdsAsync(
            request.CutoffUtc, clock.GetUtcNow(), request.BatchSize, ct);
        var purged = 0;
        var failed = 0;

        foreach (var id in ids)
        {
            ct.ThrowIfCancellationRequested();
            var now = clock.GetUtcNow();
            var document = await documents.TryClaimArchivedDocumentAsync(
                id, request.CutoffUtc, now, now + ClaimDuration, ct);
            if (document is null)
                continue;

            try
            {
                try
                {
                    await storage.DeleteAsync(document.StorageKey, document.StorageProvider, ct);
                }
                catch (FileNotFoundException)
                {
                    // The provider confirmed that the file is already absent.
                }

                documents.Remove(document);
                await unitOfWork.SaveChangesAsync(ct);
                purged++;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                failed++;
                logger.LogWarning(ex, "Could not purge archived document {DocumentId}. It can be retried.", id);
            }
            finally
            {
                documents.Detach(document);
            }
        }

        return new PurgeArchivedDocumentsResult(purged, failed);
    }
}
