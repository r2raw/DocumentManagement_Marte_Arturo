

using DocumentManagement.Domain.Enums;
using DocumentManagement.Domain.ValueObject;
using System.Xml.Linq;

namespace DocumentManagement.Domain.Entity
{
    public sealed class Document : AuditableEntity<Guid>
    {
        public string FileName { get; private set; } = default!;
        public string OriginalFileName { get; private set; } = default!;
        public MimeType MimeType { get; private set; } = default!;
        public string StorageKey { get; private set; } = default!;
        public int FileSize { get; private set; }
        public StorageProvider StorageProvider { get; private set; }
        public DateTimeOffset? PurgeLeaseUntilUtc { get; private set; }

        public const int MaxFileSize = 10 * 1024 * 1024;
        public const int MaxFileNameLength = 255;
        public const int MaxStorageKeyLength = 255;
        private Document() { }
        private Document(Guid id, string fileName, string originalFileName, MimeType mimeType, string storageKey, int fileSize,StorageProvider storageProvider) : base(id)
        {
            FileName = fileName;
            OriginalFileName = originalFileName;
            MimeType = mimeType;
            StorageKey = storageKey;
            FileSize = fileSize;
            StorageProvider = storageProvider;
        }

        private static void EnsureValid(
            string fileName,
            string originalFileName,
            MimeType mimeType,
            string storageKey,
            int fileSize, 
            StorageProvider storageProvider)
        {

            if (string.IsNullOrWhiteSpace(fileName))
                throw new ArgumentException(
                    "File name is required.", nameof(fileName));

            if (string.IsNullOrWhiteSpace(originalFileName))
                throw new ArgumentException(
                    "Original file name is required.", nameof(originalFileName));

            if (fileName.Length > MaxFileNameLength)
                throw new ArgumentException(
                    $"File name must not exceed {MaxFileNameLength} characters.",
                    nameof(fileName));

            if (originalFileName.Length > MaxFileNameLength)
                throw new ArgumentException(
                    $"Original file name must not exceed {MaxFileNameLength} characters.",
                    nameof(originalFileName));

            ArgumentNullException.ThrowIfNull(mimeType);

            if (string.IsNullOrWhiteSpace(storageKey))
                throw new ArgumentException(
                    "Storage key is required.", nameof(storageKey));

            if (fileSize <= 0)
                throw new ArgumentOutOfRangeException(
                    nameof(fileSize), "File cannot be empty.");

            if (fileSize > MaxFileSize)
                throw new ArgumentOutOfRangeException(
                    nameof(fileSize), "File size must not exceed 10 MB.");

            if (!Enum.IsDefined(storageProvider))
                throw new ArgumentOutOfRangeException(
                    nameof(storageProvider));
        }

        public static Document Create(string fileName,string originalFileName,MimeType mimeType,string storageKey,int fileSize,StorageProvider storageProvider)
        {
            EnsureValid(
                fileName,
                originalFileName,
                mimeType,
                storageKey,
                fileSize,
                storageProvider
                );

            return new Document(
                Guid.NewGuid(),
                fileName,
                originalFileName,
                mimeType,
                storageKey,
                fileSize,
                storageProvider
            );
        }

    }
}
