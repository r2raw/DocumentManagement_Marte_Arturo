using DocumentManagement.Domain.DomainEvent;
using DocumentManagement.Domain.Entity;
using DocumentManagement.Domain.Enums;
using DocumentManagement.Domain.ValueObject;

namespace DocumentManagement.Domain.Tests;

public sealed class DocumentTests
{
    [Theory]
    [InlineData(StorageProvider.Local)]
    [InlineData(StorageProvider.Cloud)]
    public void Create_initializes_identity_metadata_and_audit_fields(StorageProvider provider)
    {
        var before = DateTimeOffset.UtcNow;
        var document = Create("archive.v2.png", " Original 名.png ", size: Document.MaxFileSize, provider: provider);
        Assert.NotEqual(Guid.Empty, document.Id);
        Assert.NotEqual(Create().Id, document.Id);
        Assert.Equal("archive.v2.png", document.FileName);
        Assert.Equal(" Original 名.png ", document.OriginalFileName);
        Assert.Same(MimeType.Png, document.MimeType);
        Assert.Equal(Document.MaxFileSize, document.FileSize);
        Assert.Equal("key", document.StorageKey);
        Assert.Equal(provider, document.StorageProvider);
        Assert.InRange(document.CreatedAtUtc, before, DateTimeOffset.UtcNow);
        Assert.Equal(TimeSpan.Zero, document.CreatedAtUtc.Offset);
        Assert.Null(document.UpdatedAtUtc);
        Assert.Null(document.PurgeLeaseUntilUtc);
        Assert.False(document.IsArchived);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    public void Blank_metadata_is_rejected(string? value)
    {
        Assert.Throws<ArgumentException>("fileName", () => Create(name: value!));
        Assert.Throws<ArgumentException>("originalFileName", () => Create(original: value!));
        Assert.Throws<ArgumentException>("storageKey", () => Create(key: value!));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(10_000)]
    public void Metadata_length_limits_are_enforced(int over)
    {
        var name = new string('a', Document.MaxFileNameLength + over);
        var original = new string('b', Document.MaxFileNameLength + over);
        if (over == 0)
        {
            var document = Create(name, original, new string('k', Document.MaxStorageKeyLength));
            Assert.Equal(name, document.FileName);
            Assert.Equal(original, document.OriginalFileName);
            Assert.Equal(Document.MaxStorageKeyLength, document.StorageKey.Length);
        }
        else
        {
            Assert.Throws<ArgumentException>("fileName", () => Create(name: name));
            Assert.Throws<ArgumentException>("originalFileName", () => Create(original: original));
        }
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(Document.MaxFileSize + 1)]
    [InlineData(int.MaxValue)]
    public void File_sizes_outside_bounds_are_rejected(int size) =>
        Assert.Throws<ArgumentOutOfRangeException>("fileSize", () => Create(size: size));

    [Fact]
    public void Missing_mime_and_undefined_provider_are_rejected()
    {
        Assert.Throws<ArgumentNullException>("mimeType", () =>
            Document.Create("a", "a", null!, "key", 1, StorageProvider.Local));
        Assert.Throws<ArgumentOutOfRangeException>("storageProvider", () => Create(provider: (StorageProvider)0));
    }

    [Fact]
    public void Archive_and_restore_update_utc_and_reject_repeated_transitions()
    {
        var document = Create();
        var created = document.CreatedAtUtc;
        Assert.Equal(1, document.FileSize);
        Assert.Throws<InvalidOperationException>(document.Restore);
        document.Archive();
        Assert.True(document.IsArchived);
        var archived = Assert.IsType<DateTimeOffset>(document.UpdatedAtUtc);
        Assert.InRange(archived, created, DateTimeOffset.UtcNow);
        Assert.Equal(TimeSpan.Zero, archived.Offset);
        Assert.Throws<InvalidOperationException>(document.Archive);
        Assert.Equal(archived, document.UpdatedAtUtc);
        document.Restore();
        Assert.False(document.IsArchived);
        var restored = Assert.IsType<DateTimeOffset>(document.UpdatedAtUtc);
        Assert.InRange(restored, archived, DateTimeOffset.UtcNow);
        Assert.Throws<InvalidOperationException>(document.Restore);
        document.Archive();
        Assert.InRange(Assert.IsType<DateTimeOffset>(document.UpdatedAtUtc), restored, DateTimeOffset.UtcNow);
        Assert.Equal(created, document.CreatedAtUtc);
    }

    [Fact]
    public void Entities_compare_by_type_and_identity_and_can_clear_events()
    {
        var id = Guid.NewGuid();
        var entity = new EventSource(id);
        Assert.Equal(entity, new EventSource(id));
        Assert.Equal(entity.GetHashCode(), new EventSource(id).GetHashCode());
        Assert.True(entity != new OtherEntity(id));
        Assert.True(entity != null);
        var before = DateTimeOffset.UtcNow;
        var raised = entity.Raise("file");
        Assert.Same(raised, Assert.Single(entity.DomainEvents));
        Assert.Equal(id, raised.DocumentId);
        Assert.Equal("file", raised.FileName);
        Assert.NotEqual(Guid.Empty, raised.Id);
        Assert.InRange(raised.OccurredOn, before, DateTimeOffset.UtcNow);
        entity.ClearDomainEvents();
        Assert.Empty(entity.DomainEvents);
    }

    private static Document Create(string name = "a", string original = "a", string key = "key", int size = 1,
        StorageProvider provider = StorageProvider.Local) => Document.Create(name, original, MimeType.Png, key, size, provider);

    private sealed class EventSource(Guid id) : Entity<Guid>(id)
    {
        public DocumentUploadedDomainEvent Raise(string name)
        {
            var raised = new DocumentUploadedDomainEvent(Id, name);
            AddDomainEvent(raised);
            return raised;
        }
    }

    private sealed class OtherEntity(Guid id) : Entity<Guid>(id);
}
