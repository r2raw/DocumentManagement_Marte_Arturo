using System.Data;
using DocumentManagement.Application;
using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Domain.Entity;
using DocumentManagement.Domain.Enums;
using DocumentManagement.Domain.ValueObject;
using DocumentManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DocumentManagement.Infrastructure.Tests;

public sealed partial class ArchivedDocumentCleanupTests
{
    [SqlServerFact]
    public async Task Repository_filters_searches_sorts_and_pages_against_sql_server()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.Open();
        var now = DateTimeOffset.Parse("2026-12-01T10:00:00Z");
        var first = Add("Report 01.png", 5, now, StorageProvider.Cloud);
        var second = Add("Report 02.png", 10, now);
        var third = Add("Report 03.png", 10, now.AddMinutes(1));
        Add("Report 100%.png", 8, now);
        Add("資料.png", 8, now);
        var oldArchive = Add("Report archive old.png", 1, now);
        var newArchive = Add("Report archive new.png", 1, now.AddMinutes(-1));
        oldArchive.Archive();
        newArchive.Archive();
        db.Entry(oldArchive).Property(d => d.UpdatedAtUtc).CurrentValue = now;
        db.Entry(newArchive).Property(d => d.UpdatedAtUtc).CurrentValue = now.AddMinutes(2);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var repository = new DocumentRepository(db);

        Assert.True(await repository.FileNameExistsAsync(oldArchive.FileName));
        Assert.Null(await repository.GetActiveDocumentAsync(oldArchive.Id));
        Assert.Null(await repository.GetActiveDocumentAsync(Guid.Empty));
        var stored = await repository.GetDocumentStorageAsync(first.Id);
        Assert.NotNull(stored);
        Assert.Equal(StorageProvider.Cloud, stored.StorageProvider);
        Assert.Equal(MimeType.Png, stored.MimeType);
        Assert.Equal(first.StorageKey, stored.StorageKey);

        var byName = await repository.GetPaginatedDocuments(" Report ", 2, 1, "FileName", false);
        Assert.Equal(4, byName.Total);
        Assert.Equal(new[] { second.Id, third.Id }, byName.Items.Select(x => x.Id));
        var descending = await repository.GetPaginatedDocuments("Report 0", 100, 0, "fileName", true);
        Assert.Equal(new[] { third.Id, second.Id, first.Id }, descending.Items.Select(x => x.Id));
        Assert.Equal(4, (await repository.GetPaginatedDocuments("Report", 10, int.MaxValue, null, false)).Total);
        Assert.Empty((await repository.GetPaginatedDocuments("Report", 10, int.MaxValue, null, false)).Items);
        Assert.Equal(5, (await repository.GetPaginatedDocuments(" ", 100, 0, null, false)).Total);
        Assert.Equal("Report 100%.png", Assert.Single(
            (await repository.GetPaginatedDocuments("100%", 10, 0, null, false)).Items).FileName);
        Assert.Equal("資料.png", Assert.Single((await repository.GetPaginatedDocuments("資料", 10, 0, null, false)).Items).FileName);
        Assert.Empty((await repository.GetPaginatedDocuments("no match", 10, 0, null, false)).Items);

        var tied = await repository.GetPaginatedDocuments("Report 0", 10, 0, "filesize", true);
        var repeated = await repository.GetPaginatedDocuments("Report 0", 1, 1, "filesize", true);
        Assert.Equal(10, tied.Items[0].FileSize);
        Assert.Equal(10, tied.Items[1].FileSize);
        Assert.Equal(first.Id, tied.Items[2].Id);
        Assert.Equal(tied.Items[1].Id, Assert.Single(repeated.Items).Id);
        Assert.Equal(first.Id, (await repository.GetPaginatedDocuments("Report 0", 10, 0, "filesize", false)).Items[0].Id);
        Assert.Equal(third.Id, (await repository.GetPaginatedDocuments("Report 0", 10, 0, "unknown field", false)).Items[0].Id);
        Assert.Equal(third.Id, (await repository.GetPaginatedDocuments("Report 0", 10, 0, "createdAtUtc", true)).Items[0].Id);
        Assert.Equal(third.Id, (await repository.GetPaginatedDocuments("Report 0", 10, 0, "createdAtUtc", false)).Items[^1].Id);

        var archive = await repository.GetPaginatedDocuments("Report", 10, 0, null, false, archived: true);
        Assert.Equal(2, archive.Total);
        Assert.Equal(new[] { newArchive.Id, oldArchive.Id }, archive.Items.Select(x => x.Id));
        Assert.Equal(now.AddMinutes(2), archive.Items[0].ArchivedAtUtc);
        Assert.Equal(oldArchive.Id, (await repository.GetPaginatedDocuments(null, 10, 0, "archivedAtUtc", false, archived: true)).Items[0].Id);
        Assert.Equal(newArchive.Id, (await repository.GetPaginatedDocuments(null, 10, 0, "archivedAtUtc", true, archived: true)).Items[0].Id);

        Document Add(string name, int size, DateTimeOffset created, StorageProvider provider = StorageProvider.Local)
        {
            var document = Document.Create(name, name, MimeType.Png, Guid.NewGuid().ToString("N"), size, provider);
            db.Add(document).Property(d => d.CreatedAtUtc).CurrentValue = created;
            return document;
        }
    }

    [SqlServerFact]
    public async Task Unit_of_work_enforces_uniqueness_and_repository_persists_archive_and_restore()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var services = new ServiceCollection().AddLogging().AddApplication().BuildServiceProvider();
        var publisher = services.GetRequiredService<IPublisher>();
        await using var db = database.Open();
        var generic = new Repository<Document, Guid>(db);
        var repository = new DocumentRepository(db);
        var storage = new TestCloudStorage();
        var document = await SeedAsync(db, storage, "same.png");
        var next = Document.Create("second.png", "second.png", MimeType.Png, Guid.NewGuid().ToString("N"), 1, StorageProvider.Local);
        await generic.AddAsync(next);
        var unit = new UnitOfWork(db, publisher);
        Assert.Equal(2, await unit.SaveChangesAsync());
        db.ChangeTracker.Clear();
        Assert.Equal(next.Id, (await generic.GetByIdAsync(next.Id))?.Id);
        Assert.Null(await generic.GetByIdAsync(Guid.Empty));
        Assert.True(await repository.DeleteDocumentAsync(document.Id));
        await unit.SaveChangesAsync();
        Assert.False(await repository.DeleteDocumentAsync(document.Id));
        Assert.Null(await repository.GetActiveDocumentAsync(document.Id));
        Assert.Empty(storage.DeletedKeys);

        await using var competing = database.Open();
        await SeedAsync(competing, storage, document.FileName);
        await SeedAsync(competing, storage, "rolled back.png");
        await Assert.ThrowsAsync<DuplicateNameException>(() => new UnitOfWork(competing, publisher).SaveChangesAsync());
        Assert.False(await repository.FileNameExistsAsync("rolled back.png"));

        Assert.True(await repository.RestoreDocumentAsync(document.Id));
        await unit.SaveChangesAsync();
        Assert.False(await repository.RestoreDocumentAsync(document.Id));
        var restored = await repository.GetActiveDocumentAsync(document.Id);
        Assert.NotNull(restored);
        Assert.Equal(document.CreatedAtUtc, restored.CreatedAtUtc);
        Assert.Equal(TimeSpan.Zero, restored.UpdatedAtUtc!.Value.Offset);
    }

    [SqlServerFact]
    public async Task Concurrent_metadata_writes_allow_only_one_document_with_the_same_filename()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var services = new ServiceCollection().AddLogging().AddApplication().BuildServiceProvider();
        var publisher = services.GetRequiredService<IPublisher>();
        await using var first = database.Open();
        await using var second = database.Open();
        await SeedAsync(first, new TestCloudStorage(), "simultaneous.png");
        await SeedAsync(second, new TestCloudStorage(), "simultaneous.png");

        var failures = await Task.WhenAll(
            Record.ExceptionAsync(() => new UnitOfWork(first, publisher).SaveChangesAsync()),
            Record.ExceptionAsync(() => new UnitOfWork(second, publisher).SaveChangesAsync()));
        Assert.Single(failures, result => result is null);
        Assert.IsType<DuplicateNameException>(Assert.Single(failures.OfType<Exception>()));
        await using var read = database.Open();
        Assert.Equal(1, await read.Set<Document>().CountAsync());
    }

    [SqlServerFact]
    public async Task Expiration_query_is_inclusive_and_selects_only_a_deterministic_batch()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.Open();
        var storage = new TestCloudStorage();
        var now = DateTimeOffset.Parse("2026-12-01T10:00:00Z");
        var cutoff = now.AddMinutes(-1);
        var before = await SeedAsync(db, storage, "before", cutoff.AddTicks(-1));
        var exactly = await SeedAsync(db, storage, "exactly", cutoff);
        await SeedAsync(db, storage, "after", cutoff.AddTicks(1));
        await SeedAsync(db, storage, "future", now.AddDays(1));
        var noTimestamp = await SeedAsync(db, storage, "no timestamp", cutoff);
        db.Entry(noTimestamp).Property(d => d.UpdatedAtUtc).CurrentValue = null;
        await db.SaveChangesAsync();
        var repository = new DocumentRepository(db);
        Assert.Equal(before.Id, Assert.Single(await repository.GetExpiredArchivedDocumentIdsAsync(cutoff, now, 1, default)));
        Assert.Equal(new[] { before.Id, exactly.Id },
            await repository.GetExpiredArchivedDocumentIdsAsync(cutoff, now, 100, default));
    }
}
