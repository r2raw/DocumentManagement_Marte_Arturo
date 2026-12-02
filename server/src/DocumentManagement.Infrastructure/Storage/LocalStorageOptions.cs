namespace DocumentManagement.Infrastructure.Storage
{
    public sealed class LocalStorageOptions
    {
        public const string SectionName = "Storage:Local";

        public string RootPath { get; set; } = default!;
    }
}