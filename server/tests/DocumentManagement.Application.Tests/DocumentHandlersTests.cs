using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Application.Abstractions.Storage;
using DocumentManagement.Application.Common;
using DocumentManagement.Application.DTOs.Documents;
using DocumentManagement.Application.Features.Documents.DeleteDocument;
using DocumentManagement.Application.Features.Documents.DownloadDocument;
using DocumentManagement.Application.Features.Documents.GetDocument;
using DocumentManagement.Application.Features.Documents.PaginatedDocument;
using DocumentManagement.Application.Features.Documents.PurgeArchivedDocuments;
using DocumentManagement.Application.Features.Documents.RestoreDocument;
using DocumentManagement.Domain.Entity;
using DocumentManagement.Domain.Enums;
using DocumentManagement.Domain.ValueObject;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace DocumentManagement.Application.Tests;

public sealed class DocumentHandlersTests : IDisposable
{
    private readonly IDocumentRepository documents = Substitute.For<IDocumentRepository>();
    private readonly IUnitOfWork unit = Substitute.For<IUnitOfWork>();
    private readonly IFileStorageService storage = Substitute.For<IFileStorageService>();
    private readonly CancellationTokenSource cancellation = new();
    private CancellationToken Ct => cancellation.Token;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Page_handler_passes_query_and_preserves_filtered_total(bool archived)
    {
        var item = new DocumentListItemDTO(Guid.NewGuid(), "report", 12, "audio/mpeg", DateTimeOffset.UtcNow);
        documents.GetPaginatedDocuments("report", 50, 100, "fileSize", true, Ct, archived)
            .Returns((new List<DocumentListItemDTO> { item }, 101));
        var result = await new PaginatedDocumentQueryHandler(documents).Handle(
            new("report", 50, 100, "fileSize", true, archived), Ct);
        Assert.True(result.IsSuccess);
        Assert.Equal(101, result.Value!.TotalCount);
        Assert.Equal(item, Assert.Single(result.Value.Items));
        await documents.Received(1).GetPaginatedDocuments("report", 50, 100, "fileSize", true, Ct, archived);
    }

    [Theory]
    [InlineData(StorageProvider.Local)]
    [InlineData(StorageProvider.Cloud)]
    public async Task Preview_and_download_preserve_stream_and_route_to_persisted_provider(StorageProvider provider)
    {
        var document = CreateDocument(provider);
        documents.GetActiveDocumentAsync(document.Id, Ct).Returns(document);
        documents.GetDocumentStorageAsync(document.Id, Ct).Returns(
            new DocumentStorageDTO(document.Id, document.FileName, document.MimeType, document.StorageKey, provider));
        using var previewStream = new MemoryStream([1]);
        using var downloadStream = new MemoryStream([2]);
        storage.DownloadAsync(document.StorageKey, provider, Ct).Returns(previewStream, downloadStream);

        var preview = await new GetDocumentQueryHandler(documents, storage).Handle(new(document.Id), Ct);
        var download = await new DownloadDocumentHandler(documents, storage).Handle(new(document.Id), Ct);
        Assert.NotNull(preview);
        Assert.Same(previewStream, preview.Content);
        Assert.Equal("image/png", preview.ContentType);
        Assert.True(preview.Content.CanRead);
        Assert.True(download.IsSuccess);
        Assert.Same(downloadStream, download.Value!.Content);
        Assert.Equal(document.FileName, download.Value.FileName);
        Assert.Equal("image/png", download.Value.ContentType);
        Assert.True(download.Value.Content.CanRead);
        Assert.Empty(unit.ReceivedCalls());
    }

    [Fact]
    public async Task Missing_metadata_stops_before_storage()
    {
        Assert.Null(await new GetDocumentQueryHandler(documents, storage).Handle(new(Guid.Empty), Ct));
        var rejected = await Assert.ThrowsAsync<DocumentNotFoundException>(() =>
            new DownloadDocumentHandler(documents, storage).Handle(new(Guid.Empty), Ct));
        Assert.Equal(404, rejected.StatusCode);
        Assert.Equal("Not Found", rejected.Title);
        Assert.Empty(storage.ReceivedCalls());
    }

    [Fact]
    public async Task Preview_returns_null_for_missing_file_and_propagates_other_storage_errors()
    {
        var document = CreateDocument(StorageProvider.Local);
        documents.GetActiveDocumentAsync(document.Id, Ct).Returns(document);
        var failure = new StorageUnavailableException("Unavailable");
        storage.DownloadAsync(document.StorageKey, document.StorageProvider, Ct).Returns(
            Task.FromException<Stream>(new FileNotFoundException()), Task.FromException<Stream>(failure));
        var handler = new GetDocumentQueryHandler(documents, storage);
        Assert.Null(await handler.Handle(new(document.Id), Ct));
        Assert.Same(failure, await Assert.ThrowsAsync<StorageUnavailableException>(() => handler.Handle(new(document.Id), Ct)));
    }

    [Theory]
    [InlineData(StorageProvider.Local)]
    [InlineData(StorageProvider.Cloud)]
    public async Task Download_propagates_provider_failures_without_persisting(StorageProvider provider)
    {
        var document = CreateDocument(provider);
        documents.GetDocumentStorageAsync(document.Id, Ct).Returns(
            new DocumentStorageDTO(document.Id, document.FileName, document.MimeType, document.StorageKey, provider));
        Exception failure = provider == StorageProvider.Local
            ? new FileNotFoundException()
            : new StorageUnavailableException("Unavailable");
        storage.DownloadAsync(document.StorageKey, provider, Ct).Returns(Task.FromException<Stream>(failure));
        var result = await Record.ExceptionAsync(() => new DownloadDocumentHandler(documents, storage).Handle(new(document.Id), Ct));
        Assert.Same(failure, result);
        await storage.Received(1).DownloadAsync(document.StorageKey, provider, Ct);
        Assert.Empty(unit.ReceivedCalls());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Archive_only_saves_successful_transitions_and_preserves_physical_file(bool changed)
    {
        var id = Guid.NewGuid();
        documents.DeleteDocumentAsync(id, Ct).Returns(changed);
        var result = await new DeleteDocumentHandler(documents, unit).Handle(new(id), Ct);
        Assert.Equal(changed, result.IsSuccess);
        if (changed) Assert.Equal(id, result.Value!.Id);
        else Assert.Equal("Document.NotFound", result.Error!.Code);
        await unit.Received(changed ? 1 : 0).SaveChangesAsync(Ct);
        Assert.Empty(storage.ReceivedCalls());
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public async Task Restore_saves_only_eligible_documents_and_handles_lost_claim(bool eligible, bool conflict, bool expected)
    {
        var id = Guid.NewGuid();
        documents.RestoreDocumentAsync(id, Ct).Returns(eligible);
        if (conflict)
            unit.SaveChangesAsync(Ct).Returns(Task.FromException<int>(new PersistenceConcurrencyException(new Exception())));
        Assert.Equal(expected, await new RestoreDocumentHandler(documents, unit).Handle(new(id), Ct));
        await unit.Received(eligible ? 1 : 0).SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task Unexpected_persistence_failures_propagate_for_archive_and_restore()
    {
        var id = Guid.NewGuid();
        var failure = new IOException("Database unavailable");
        documents.DeleteDocumentAsync(id, Ct).Returns(true);
        documents.RestoreDocumentAsync(id, Ct).Returns(true);
        unit.SaveChangesAsync(Ct).Returns(Task.FromException<int>(failure));
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => new DeleteDocumentHandler(documents, unit).Handle(new(id), Ct)));
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => new RestoreDocumentHandler(documents, unit).Handle(new(id), Ct)));
    }

    [Theory]
    [InlineData("none")]
    [InlineData("lost claim")]
    [InlineData("missing file")]
    [InlineData("storage")]
    [InlineData("database")]
    [InlineData("cancelled")]
    public async Task Purge_removes_only_after_storage_and_detaches_after_attempt(string scenario)
    {
        var now = DateTimeOffset.Parse("2026-12-01T10:00:00Z");
        var cutoff = now.AddMinutes(-1);
        var document = CreateDocument(StorageProvider.Cloud);
        IReadOnlyList<Guid> ids = scenario == "none" ? [] : [document.Id];
        documents.GetExpiredArchivedDocumentIdsAsync(cutoff, now, 3, Ct).Returns(ids);
        var hasClaim = scenario is not ("none" or "lost claim");
        documents.TryClaimArchivedDocumentAsync(document.Id, cutoff, now, now.AddMinutes(5), Ct)
            .Returns(hasClaim ? document : null);
        var delete = storage.DeleteAsync(document.StorageKey, document.StorageProvider, Ct);
        if (scenario == "missing file") delete.Returns(Task.FromException(new FileNotFoundException()));
        if (scenario == "storage") delete.Returns(Task.FromException(new UnauthorizedAccessException()));
        if (scenario == "cancelled") delete.Returns(_ =>
        {
            cancellation.Cancel();
            return Task.FromCanceled(Ct);
        });
        if (scenario == "database") unit.SaveChangesAsync(Ct).Returns(Task.FromException<int>(new IOException()));
        storage.ClearReceivedCalls();
        var handler = new PurgeArchivedDocumentsHandler(documents, unit, storage, new FixedClock(now),
            NullLogger<PurgeArchivedDocumentsHandler>.Instance);

        if (scenario == "cancelled")
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => handler.Handle(new(cutoff, 3), Ct));
        else
        {
            var result = await handler.Handle(new(cutoff, 3), Ct);
            Assert.Equal(new PurgeArchivedDocumentsResult(scenario == "missing file" ? 1 : 0,
                scenario is "storage" or "database" ? 1 : 0), result.Value);
        }

        var removed = scenario is "missing file" or "database";
        await storage.Received(hasClaim ? 1 : 0).DeleteAsync(document.StorageKey, document.StorageProvider, Ct);
        documents.Received(removed ? 1 : 0).Remove(document);
        documents.Received(hasClaim ? 1 : 0).Detach(document);
        await unit.Received(removed ? 1 : 0).SaveChangesAsync(Ct);
        if (removed)
        {
            Received.InOrder(() =>
            {
                _ = storage.DeleteAsync(document.StorageKey, document.StorageProvider, Ct);
                documents.Remove(document);
                _ = unit.SaveChangesAsync(Ct);
            });
        }
    }

    private static Document CreateDocument(StorageProvider provider) =>
        Document.Create("file.png", "file.png", MimeType.Png, Guid.NewGuid().ToString("N"), 1, provider);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    public void Dispose() => cancellation.Dispose();
}
