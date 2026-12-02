using DocumentManagement.Domain.Common;
using MediatR;

namespace DocumentManagement.Application.Features.Documents.PurgeArchivedDocuments;

public sealed record PurgeArchivedDocumentsCommand(DateTimeOffset CutoffUtc, int BatchSize)
    : IRequest<Result<PurgeArchivedDocumentsResult>>;

public sealed record PurgeArchivedDocumentsResult(int Purged, int Failed);
