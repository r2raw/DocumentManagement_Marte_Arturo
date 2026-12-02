namespace DocumentManagement.Infrastructure.Options;

public sealed class ArchivedDocumentCleanupOptions
{
    public const string SectionName = "ArchivedDocumentCleanup";

    public bool Enabled { get; set; }
    public int RetentionSeconds { get; set; }
    public int CheckIntervalSeconds { get; set; }
    public int BatchSize { get; set; }
}
