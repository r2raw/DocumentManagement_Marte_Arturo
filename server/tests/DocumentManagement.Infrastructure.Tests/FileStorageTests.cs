using DocumentManagement.Application.Abstractions.Storage;
using DocumentManagement.Application.Common;
using DocumentManagement.Domain.Entity;
using DocumentManagement.Domain.Enums;
using DocumentManagement.Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace DocumentManagement.Infrastructure.Tests;

public sealed class FileStorageTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("document-storage-test-").FullName;

    [Fact]
    public async Task Local_storage_round_trips_files_with_unique_keys_and_idempotent_deletion()
    {
        var directory = Path.Combine(root, "new-directory");
        var storage = new LocalFileStorageService(OptionsFactory.Create(new LocalStorageOptions { RootPath = directory }));
        Assert.True(Directory.Exists(directory));
        using var content = new NonSeekableStream([0, 1, 2, 3]);
        content.ReadByte();
        var first = await storage.UploadAsync(content, "image/png");
        using var other = new MemoryStream([5]);
        var second = await storage.UploadAsync(other, "image/png");
        Assert.Equal(StorageProvider.Local, first.Provider);
        Assert.True(Guid.TryParseExact(first.StorageKey, "N", out _));
        Assert.NotEqual(first.StorageKey, second.StorageKey);
        await using (var stream = await storage.DownloadAsync(first.StorageKey, first.Provider))
        {
            Assert.Equal(0, stream.Position);
            using var received = new MemoryStream();
            await stream.CopyToAsync(received);
            Assert.Equal(new byte[] { 1, 2, 3 }, received.ToArray());
        }
        await storage.DeleteAsync(first.StorageKey, first.Provider);
        await storage.DeleteAsync(first.StorageKey, first.Provider);
        await Assert.ThrowsAsync<FileNotFoundException>(() => storage.DownloadAsync(first.StorageKey, first.Provider));
        Assert.Single(Directory.GetFiles(directory));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(Document.MaxFileSize)]
    [InlineData(Document.MaxFileSize + 1)]
    public async Task Local_storage_enforces_size_and_removes_failed_uploads(int size)
    {
        var storage = Local();
        using var content = new MemoryStream(new byte[size]);
        if (size == Document.MaxFileSize)
        {
            var file = await storage.UploadAsync(content, "image/png");
            Assert.Equal(size, new FileInfo(Path.Combine(root, file.StorageKey)).Length);
        }
        else
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => storage.UploadAsync(content, "image/png"));
            Assert.Empty(Directory.EnumerateFiles(root));
        }
    }

    [Fact]
    public async Task Local_storage_cleans_up_partial_uploads_and_honors_cancellation()
    {
        var storage = Local();
        using var content = new FailingStream();
        await Assert.ThrowsAsync<IOException>(() => storage.UploadAsync(content, "image/png"));
        Assert.Empty(Directory.EnumerateFiles(root));
        using var source = new CancellationTokenSource();
        source.Cancel();
        using var valid = new MemoryStream([1]);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => storage.UploadAsync(valid, "image/png", source.Token));
        var saved = await storage.UploadAsync(valid, "image/png");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => storage.DownloadAsync(saved.StorageKey, saved.Provider, source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => storage.DeleteAsync(saved.StorageKey, saved.Provider, source.Token));
        Assert.True(File.Exists(Path.Combine(root, saved.StorageKey)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-guid")]
    public async Task Local_storage_rejects_noncanonical_keys(string key)
    {
        var storage = Local();
        await Assert.ThrowsAsync<ArgumentException>(() => storage.DownloadAsync(key, StorageProvider.Local));
        await Assert.ThrowsAsync<ArgumentException>(() => storage.DeleteAsync(key, StorageProvider.Local));
        Assert.Empty(Directory.EnumerateFiles(root));
    }

    [Fact]
    public async Task Local_storage_rejects_absolute_keys_and_mismatched_providers()
    {
        var storage = Local();
        var key = Path.Combine(root, Guid.NewGuid().ToString("N"));
        await Assert.ThrowsAsync<ArgumentException>(() => storage.DeleteAsync(key, StorageProvider.Local));
        await Assert.ThrowsAsync<ArgumentException>(() => storage.DownloadAsync(key, StorageProvider.Local));
        await Assert.ThrowsAsync<InvalidOperationException>(() => storage.DownloadAsync(Guid.NewGuid().ToString("N"), StorageProvider.Cloud));
        await Assert.ThrowsAsync<InvalidOperationException>(() => storage.DeleteAsync(Guid.NewGuid().ToString("N"), StorageProvider.Cloud));
    }

    [Fact]
    public void Local_storage_rejects_blank_configuration_or_directory_occupied_by_file()
    {
        Assert.Throws<ArgumentException>(() => new LocalFileStorageService(
            OptionsFactory.Create(new LocalStorageOptions { RootPath = " " })));
        var path = Path.Combine(root, "file");
        File.WriteAllText(path, "data");
        Assert.ThrowsAny<IOException>(() => new LocalFileStorageService(
            OptionsFactory.Create(new LocalStorageOptions { RootPath = path })));
    }

    [Fact]
    public async Task Fallback_rewinds_stream_and_uses_local_only_for_cloud_unavailability()
    {
        var cloud = new SimulatedCloud();
        var storage = Routed(cloud);
        using var first = new MemoryStream([7]);
        var uploaded = await storage.UploadAsync(first, "image/png");
        Assert.Equal(StorageProvider.Cloud, uploaded.Provider);
        Assert.Empty(Directory.EnumerateFiles(root));

        cloud.UploadFailure = new StorageUnavailableException("Unavailable");
        using var content = new MemoryStream([0, 1, 2]);
        content.Position = 1;
        var fallback = await storage.UploadAsync(content, "image/png");
        Assert.Equal(StorageProvider.Local, fallback.Provider);
        Assert.Equal(new byte[] { 1, 2 }, await File.ReadAllBytesAsync(Path.Combine(root, fallback.StorageKey)));

        cloud.UploadFailure = new IOException("Unexpected failure");
        using var other = new MemoryStream([1]);
        Assert.Same(cloud.UploadFailure, await Assert.ThrowsAsync<IOException>(() => storage.UploadAsync(other, "image/png")));
        Assert.Single(Directory.EnumerateFiles(root));
    }

    [Fact]
    public async Task Fallback_rejects_nonseekable_upload_and_does_not_retry_cancelled_cloud_requests()
    {
        using var cancellation = new CancellationTokenSource();
        var cloud = new SimulatedCloud { UploadFailure = new StorageUnavailableException("Unavailable") };
        var storage = Routed(cloud);
        using var nonSeekable = new NonSeekableStream([1]);
        await Assert.ThrowsAsync<ArgumentException>(() => storage.UploadAsync(nonSeekable, "image/png"));
        Assert.Equal(0, cloud.UploadCount);
        cancellation.Cancel();
        using var seekable = new MemoryStream([1]);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => storage.UploadAsync(seekable, "image/png", cancellation.Token));
        Assert.Equal(1, cloud.UploadCount);
        Assert.Empty(Directory.EnumerateFiles(root));
    }

    [Fact]
    public async Task Reads_and_deletes_route_by_provider_without_falling_back()
    {
        var cloud = new SimulatedCloud { ReadFailure = new StorageUnavailableException("Cloud unavailable") };
        var storage = Routed(cloud);
        using var content = new MemoryStream([1]);
        var local = await Local().UploadAsync(content, "image/png");
        await Assert.ThrowsAsync<StorageUnavailableException>(() => storage.DownloadAsync(local.StorageKey, StorageProvider.Cloud));
        await Assert.ThrowsAsync<StorageUnavailableException>(() => storage.DeleteAsync(local.StorageKey, StorageProvider.Cloud));
        Assert.True(File.Exists(Path.Combine(root, local.StorageKey)));
        Assert.Equal(local.StorageKey, cloud.LastReadKey);
        Assert.Equal(local.StorageKey, cloud.LastDeletedKey);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => storage.DeleteAsync(local.StorageKey, (StorageProvider)0));
        cloud.ReadFailure = null;
        await using var stream = await storage.DownloadAsync("cloud/key", StorageProvider.Cloud);
        Assert.Equal(42, stream.ReadByte());
        await storage.DeleteAsync("cloud/key", StorageProvider.Cloud);
        Assert.Equal("cloud/key", cloud.LastDeletedKey);
        await storage.DeleteAsync(local.StorageKey, StorageProvider.Local);
        Assert.Empty(Directory.EnumerateFiles(root));
    }

    private LocalFileStorageService Local() => new(OptionsFactory.Create(new LocalStorageOptions { RootPath = root }));

    private FallbackFileStorageService Routed(SimulatedCloud cloud) =>
        new(cloud, Local(), NullLogger<FallbackFileStorageService>.Instance);

    public void Dispose() => Directory.Delete(root, recursive: true);

    private sealed class NonSeekableStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }

    private sealed class FailingStream : MemoryStream
    {
        private bool read;
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (read) return ValueTask.FromException<int>(new IOException("Read interrupted"));
            read = true;
            buffer.Span[0] = 7;
            return ValueTask.FromResult(1);
        }
    }

    private sealed class SimulatedCloud : IFileStorageService
    {
        public Exception? UploadFailure { get; set; }
        public Exception? ReadFailure { get; set; }
        public string? LastReadKey { get; private set; }
        public string? LastDeletedKey { get; private set; }
        public int UploadCount { get; private set; }

        public async Task<FileStorageResult> UploadAsync(Stream content, string contentType, CancellationToken ct = default)
        {
            UploadCount++;
            await content.CopyToAsync(Stream.Null, ct);
            if (UploadFailure is not null) throw UploadFailure;
            return new FileStorageResult("cloud/key", StorageProvider.Cloud);
        }

        public Task<Stream> DownloadAsync(string storageKey, StorageProvider provider, CancellationToken ct = default)
        {
            Assert.Equal(StorageProvider.Cloud, provider);
            LastReadKey = storageKey;
            if (ReadFailure is not null) throw ReadFailure;
            return Task.FromResult<Stream>(new MemoryStream([42]));
        }

        public Task DeleteAsync(string storageKey, StorageProvider provider, CancellationToken ct = default)
        {
            Assert.Equal(StorageProvider.Cloud, provider);
            LastDeletedKey = storageKey;
            if (ReadFailure is not null) throw ReadFailure;
            return Task.CompletedTask;
        }
    }
}
