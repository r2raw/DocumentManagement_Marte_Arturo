using DocumentManagement.Application;
using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Application.Abstractions.Storage;
using DocumentManagement.Application.Features.Documents.PurgeArchivedDocuments;
using DocumentManagement.Domain.Entity;
using DocumentManagement.Domain.Enums;
using DocumentManagement.Domain.ValueObject;
using DocumentManagement.Infrastructure.Persistence;
using DocumentManagement.Infrastructure.Storage;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace DocumentManagement.Infrastructure.Tests;

public sealed partial class ArchivedDocumentCleanupTests
{
    [Fact]
    public async Task Disabled_worker_finishes_without_resolving_cleanup_dependencies()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = "Server=unused;Database=unused",
            [$"{LocalStorageOptions.SectionName}:RootPath"] = "unused",
            ["ArchivedDocumentCleanup:Enabled"] = "false",
            ["ArchivedDocumentCleanup:RetentionSeconds"] = "60",
            ["ArchivedDocumentCleanup:CheckIntervalSeconds"] = "10",
            ["ArchivedDocumentCleanup:BatchSize"] = "100"
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);
        var resolved = false;
        services.AddScoped<ISender>(_ =>
        {
            resolved = true;
            throw new InvalidOperationException("Cleanup was started while disabled.");
        });

        await using var provider = services.BuildServiceProvider();
        var worker = Assert.IsAssignableFrom<BackgroundService>(provider.GetRequiredService<IHostedService>());
        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(resolved);
    }

    [SqlServerFact]
    public async Task Purge_selects_expired_archives_routes_storage_and_resumes_interrupted_claims()
    {
        var now = DateTimeOffset.UtcNow;
        var clock = new TestClock(now);
        var cutoff = now.AddMinutes(-1);
        await using var database = await TestDatabase.CreateAsync();
        using var root = new TemporaryDirectory();
        var local = new LocalFileStorageService(OptionsFactory.Create(new LocalStorageOptions { RootPath = root.Path }));
        var cloud = new TestCloudStorage();
        var storage = new FallbackFileStorageService(cloud, local, NullLogger<FallbackFileStorageService>.Instance);

        await using var db = database.Open();
        var active = await SeedAsync(db, local, "active");
        var recent = await SeedAsync(db, local, "recent", now);
        var expired = await SeedAsync(db, local, "expired", cutoff);
        var restored = await SeedAsync(db, local, "restored", cutoff);
        restored.Restore();
        var rearchived = await SeedAsync(db, local, "rearchived", cutoff);
        rearchived.Restore();
        rearchived.Archive();
        var cloudFile = await SeedAsync(db, cloud, "cloud", cutoff);
        var failed = await SeedAsync(db, cloud, "failed", cutoff);
        cloud.FailingKey = failed.StorageKey;
        var missing = await SeedAsync(db, local, "missing", cutoff);
        await local.DeleteAsync(missing.StorageKey, StorageProvider.Local);
        var interrupted = await SeedAsync(db, local, "interrupted", cutoff);
        // The previous worker removed the file but stopped before committing database deletion.
        await local.DeleteAsync(interrupted.StorageKey, StorageProvider.Local);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await using (var previous = database.Open())
        {
            var claimed = await new DocumentRepository(previous).TryClaimArchivedDocumentAsync(
                interrupted.Id, cutoff, now, now.AddMinutes(5), CancellationToken.None);
            Assert.NotNull(claimed);
        }

        using var services = new ServiceCollection().AddLogging().AddApplication().BuildServiceProvider();
        var publisher = services.GetRequiredService<IPublisher>();
        var handler = new PurgeArchivedDocumentsHandler(new DocumentRepository(db), new UnitOfWork(db, publisher),
            storage, clock, NullLogger<PurgeArchivedDocumentsHandler>.Instance);
        var first = await handler.Handle(new(cutoff, 100), CancellationToken.None);
        Assert.Equal(new PurgeArchivedDocumentsResult(3, 1), first.Value);
        Assert.False(File.Exists(System.IO.Path.Combine(root.Path, expired.StorageKey)));
        Assert.Contains(cloudFile.StorageKey, cloud.DeletedKeys);
        Assert.Equal(6, await db.Set<Document>().CountAsync());
        foreach (var document in new[] { active, recent, restored, rearchived })
        {
            Assert.True(await db.Set<Document>().AnyAsync(d => d.Id == document.Id));
            Assert.True(File.Exists(System.IO.Path.Combine(root.Path, document.StorageKey)));
        }

        cloud.FailingKey = null;
        clock.Now = now.AddMinutes(6);
        var retry = await handler.Handle(new(cutoff, 100), CancellationToken.None);
        Assert.Equal(new PurgeArchivedDocumentsResult(2, 0), retry.Value);
        Assert.Contains(failed.StorageKey, cloud.DeletedKeys);
        Assert.Equal(4, await db.Set<Document>().CountAsync());
    }

    [SqlServerFact]
    public async Task Claim_and_restore_are_fenced_across_database_contexts()
    {
        var now = DateTimeOffset.UtcNow;
        var cutoff = now.AddMinutes(-1);
        await using var database = await TestDatabase.CreateAsync();
        using var services = new ServiceCollection().AddLogging().AddApplication().BuildServiceProvider();
        await using var restoreDb = database.Open();
        await using var purgeDb = database.Open();
        await using var secondDb = database.Open();
        var storage = new TestCloudStorage();
        var restored = await SeedAsync(restoreDb, storage, "restore-first", cutoff);
        var claimed = await SeedAsync(restoreDb, storage, "claim-first", cutoff);
        await restoreDb.SaveChangesAsync();
        restoreDb.ChangeTracker.Clear();

        var restore = new DocumentRepository(restoreDb);
        var purge = new DocumentRepository(purgeDb);
        var secondWorker = new DocumentRepository(secondDb);
        var unitOfWork = new UnitOfWork(restoreDb, services.GetRequiredService<IPublisher>());
        Assert.True(await restore.RestoreDocumentAsync(restored.Id));
        await unitOfWork.SaveChangesAsync();
        Assert.Null(await purge.TryClaimArchivedDocumentAsync(restored.Id, cutoff, now, now.AddMinutes(5), default));

        Assert.True(await restore.RestoreDocumentAsync(claimed.Id));
        var originalClaim = await purge.TryClaimArchivedDocumentAsync(claimed.Id, cutoff, now, now.AddMinutes(5), default);
        Assert.NotNull(originalClaim);
        Assert.Null(await secondWorker.TryClaimArchivedDocumentAsync(claimed.Id, cutoff, now, now.AddMinutes(5), default));
        await Assert.ThrowsAsync<PersistenceConcurrencyException>(() => unitOfWork.SaveChangesAsync());
        Assert.False(await secondWorker.RestoreDocumentAsync(claimed.Id));

        var later = now.AddMinutes(6);
        Assert.NotNull(await secondWorker.TryClaimArchivedDocumentAsync(claimed.Id, cutoff, later, later.AddMinutes(5), default));
        Assert.False(await new DocumentRepository(secondDb).RestoreDocumentAsync(claimed.Id));
        purge.Remove(originalClaim);
        var purgeUnitOfWork = new UnitOfWork(purgeDb, services.GetRequiredService<IPublisher>());
        await Assert.ThrowsAsync<PersistenceConcurrencyException>(() => purgeUnitOfWork.SaveChangesAsync());
    }

    private static async Task<Document> SeedAsync(
        DataContext db, IFileStorageService storage, string name, DateTimeOffset? archivedAt = null)
    {
        using var content = new MemoryStream([1, 2, 3]);
        var file = await storage.UploadAsync(content, MimeType.Png.Value);
        var document = Document.Create(name, name, MimeType.Png, file.StorageKey, 3, file.Provider);
        if (archivedAt.HasValue)
            document.Archive();
        var entry = db.Add(document);
        if (archivedAt.HasValue)
            entry.Property(d => d.UpdatedAtUtc).CurrentValue = archivedAt.Value;

        return document;
    }

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class TestCloudStorage : IFileStorageService
    {
        public List<string> DeletedKeys { get; } = [];
        public string? FailingKey { get; set; }

        public Task<FileStorageResult> UploadAsync(Stream content, string contentType, CancellationToken ct = default) =>
            Task.FromResult(new FileStorageResult(Guid.NewGuid().ToString("N"), StorageProvider.Cloud));

        public Task<Stream> DownloadAsync(string storageKey, StorageProvider provider, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task DeleteAsync(string storageKey, StorageProvider provider, CancellationToken ct = default)
        {
            Assert.Equal(StorageProvider.Cloud, provider);
            if (storageKey == FailingKey)
                throw new IOException("Simulated cloud storage failure.");
            DeletedKeys.Add(storageKey);
            return Task.CompletedTask;
        }
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("document-purge-test-").FullName;
        public void Dispose() => Directory.Delete(Path, recursive: true);
    }

    private sealed class TestDatabase(DbContextOptions<DataContext> options) : IAsyncDisposable
    {
        public DataContext Open() => new(options);

        public static async Task<TestDatabase> CreateAsync()
        {
            var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(SqlServerFact.Variable))
            {
                // Always replace the supplied catalog with a unique, disposable database.
                InitialCatalog = $"DocumentPurgeTest_{Guid.NewGuid():N}",
                AttachDBFilename = string.Empty
            };
            var database = new TestDatabase(new DbContextOptionsBuilder<DataContext>()
                .UseSqlServer(connection.ConnectionString).Options);
            await using var db = database.Open();
            await db.Database.MigrateAsync();
            return database;
        }

        public async ValueTask DisposeAsync()
        {
            await using var db = Open();
            await db.Database.EnsureDeletedAsync();
        }
    }
}

public sealed class SqlServerFact : FactAttribute
{
    public const string Variable = "DOCUMENT_PURGE_TEST_SQLSERVER";

    public SqlServerFact()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)))
            Skip = $"Set {Variable} to a disposable SQL Server instance to run this test.";
    }
}
