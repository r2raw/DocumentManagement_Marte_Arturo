using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Application.Abstractions.Storage;
using DocumentManagement.Application.Features.Documents.UploadDocument;
using DocumentManagement.Domain.Entity;
using DocumentManagement.Domain.Enums;
using NSubstitute;

namespace DocumentManagement.Application.Tests;

public sealed class UploadTests
{
    private readonly IDocumentRepository documents = Substitute.For<IDocumentRepository>();
    private readonly IUnitOfWork unit = Substitute.For<IUnitOfWork>();
    private readonly IFileStorageService storage = Substitute.For<IFileStorageService>();

    [Theory]
    [InlineData("image/png", StorageProvider.Local, "archive.v2.png")]
    [InlineData("video/mp4", StorageProvider.Cloud, "clip.mp4")]
    [InlineData("audio/mpeg", StorageProvider.Local, "audio")]
    public async Task Persists_normalized_name_actual_size_and_upload_provider(string mime, StorageProvider provider, string name)
    {
        using var content = new MemoryStream([10, 20, 30]);
        content.Position = 1;
        using var cancellation = new CancellationTokenSource();
        var ct = cancellation.Token;
        storage.UploadAsync(Arg.Any<Stream>(), mime, ct).Returns(async call =>
        {
            using var actual = new MemoryStream();
            await call.Arg<Stream>().CopyToAsync(actual, ct);
            Assert.Equal(new byte[] { 20, 30 }, actual.ToArray());
            return new FileStorageResult("stored", provider);
        });
        Document? saved = null;
        await documents.AddAsync(Arg.Do<Document>(item => saved = item), ct);
        var handler = new UploadDocumentHandler(documents, unit, storage);
        var result = await handler.Handle(new($"folder\\{name}", mime, 500, content), ct);

        Assert.NotNull(saved);
        Assert.Equal(saved.Id, result.Id);
        Assert.Equal(name, saved.OriginalFileName);
        Assert.Equal(name, saved.FileName);
        Assert.Equal(2, saved.FileSize);
        Assert.Equal(mime, saved.MimeType.Value);
        Assert.Equal(provider, saved.StorageProvider);
        Assert.Equal("stored", saved.StorageKey);
        await unit.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("report.v2.png", "report.v2 (2).png")]
    [InlineData("report", "report (2)")]
    public async Task Duplicate_names_take_first_available_suffix(string name, string expected)
    {
        var first = Path.GetFileNameWithoutExtension(name) + " (1)" + Path.GetExtension(name);
        documents.FileNameExistsAsync(name).Returns(true);
        documents.FileNameExistsAsync(first).Returns(true);
        storage.UploadAsync(Arg.Any<Stream>(), "image/png").Returns(new FileStorageResult("key", StorageProvider.Local));
        using var content = new MemoryStream([1]);
        await new UploadDocumentHandler(documents, unit, storage).Handle(new(name, "image/png", 1, content), default);
        await documents.Received(1).AddAsync(Arg.Is<Document>(d => d.FileName == expected && d.OriginalFileName == name));
        await documents.Received(1).FileNameExistsAsync(expected);
    }

    [Fact]
    public async Task Duplicate_suffix_preserves_extension_and_maximum_length()
    {
        var name = new string('a', Document.MaxFileNameLength - 4) + ".png";
        documents.FileNameExistsAsync(name).Returns(true);
        storage.UploadAsync(Arg.Any<Stream>(), "image/png").Returns(new FileStorageResult("key", StorageProvider.Local));
        using var content = new MemoryStream([1]);
        await new UploadDocumentHandler(documents, unit, storage).Handle(new(name, "image/png", 1, content), default);
        await documents.Received(1).AddAsync(Arg.Is<Document>(d =>
            d.FileName.Length == Document.MaxFileNameLength && d.FileName.EndsWith(" (1).png")));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(Document.MaxFileSize + 1)]
    public async Task Rejects_actual_stream_size_before_storage(int size)
    {
        using var content = new MemoryStream(new byte[size]);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new UploadDocumentHandler(documents, unit, storage).Handle(new("file.png", "image/png", 1, content), default));
        Assert.Empty(storage.ReceivedCalls());
        Assert.Empty(unit.ReceivedCalls());
    }

    [Fact]
    public async Task Accepts_exact_maximum_stream_size()
    {
        using var content = new MemoryStream(new byte[Document.MaxFileSize]);
        storage.UploadAsync(Arg.Any<Stream>(), "image/png").Returns(new FileStorageResult("key", StorageProvider.Local));
        await new UploadDocumentHandler(documents, unit, storage).Handle(new("file.png", "image/png", content.Length, content), default);
        await documents.Received(1).AddAsync(Arg.Is<Document>(d => d.FileSize == Document.MaxFileSize));
    }

    [Theory]
    [InlineData("mime")]
    [InlineData("disposed")]
    [InlineData("cancelled")]
    [InlineData("lookup")]
    [InlineData("upload")]
    public async Task Failures_before_upload_completion_do_not_persist_or_compensate(string failure)
    {
        using var content = new MemoryStream([1]);
        using var cancellation = new CancellationTokenSource();
        if (failure == "disposed") content.Dispose();
        if (failure == "cancelled") cancellation.Cancel();
        if (failure == "lookup") documents.FileNameExistsAsync("file.png", cancellation.Token)
            .Returns(Task.FromException<bool>(new IOException("lookup failed")));
        if (failure == "upload") storage.UploadAsync(Arg.Any<Stream>(), "image/png", cancellation.Token)
            .Returns(Task.FromException<FileStorageResult>(new IOException("upload failed")));
        var mime = failure == "mime" ? "application/pdf" : "image/png";
        var exception = await Record.ExceptionAsync(() =>
            new UploadDocumentHandler(documents, unit, storage).Handle(new("file.png", mime, 1, content), cancellation.Token));
        switch (failure)
        {
            case "mime": Assert.IsType<ArgumentException>(exception); break;
            case "disposed": Assert.IsType<ObjectDisposedException>(exception); break;
            case "cancelled": Assert.IsAssignableFrom<OperationCanceledException>(exception); break;
            default: Assert.IsType<IOException>(exception); break;
        }
        await documents.DidNotReceiveWithAnyArgs().AddAsync(default!);
        await storage.DidNotReceiveWithAnyArgs().DeleteAsync(default!, default);
        Assert.Empty(unit.ReceivedCalls());
    }

    [Theory]
    [InlineData("insert")]
    [InlineData("save")]
    [InlineData("metadata")]
    public async Task Compensates_on_the_recorded_provider_after_post_upload_failure(string stage)
    {
        storage.UploadAsync(Arg.Any<Stream>(), "image/png")
            .Returns(new FileStorageResult("cloud/key", stage == "metadata" ? (StorageProvider)0 : StorageProvider.Cloud));
        var failure = new IOException("metadata write failed");
        if (stage == "insert") documents.AddAsync(Arg.Any<Document>()).Returns(Task.FromException(failure));
        if (stage == "save") unit.SaveChangesAsync().Returns(Task.FromException<int>(failure));
        using var content = new MemoryStream([1]);
        var exception = await Record.ExceptionAsync(() =>
            new UploadDocumentHandler(documents, unit, storage).Handle(new("file.png", "image/png", 1, content), default));
        if (stage == "metadata") Assert.IsType<ArgumentOutOfRangeException>(exception);
        else Assert.Same(failure, exception);
        await storage.Received(1).DeleteAsync("cloud/key",
            stage == "metadata" ? (StorageProvider)0 : StorageProvider.Cloud, CancellationToken.None);
    }
}
