using System.Diagnostics.CodeAnalysis;

namespace DocumentManagement.Domain.ValueObject
{
    public sealed class MimeType : ValueObject
    {
        public string Value { get; }

        public string Type => Value[..Value.IndexOf('/')];

        public string SubType => Value[(Value.IndexOf('/') + 1)..];

        private MimeType(string value)
        {
            Value = value;
        }

        #region Images

        public static MimeType Jpeg { get; } = new("image/jpeg");
        public static MimeType Png { get; } = new("image/png");
        public static MimeType Gif { get; } = new("image/gif");
        public static MimeType WebP { get; } = new("image/webp");
        public static MimeType Bmp { get; } = new("image/bmp");
        public static MimeType Tiff { get; } = new("image/tiff");
        public static MimeType Svg { get; } = new("image/svg+xml");
        public static MimeType Heic { get; } = new("image/heic");
        public static MimeType Avif { get; } = new("image/avif");

        #endregion

        #region Videos

        public static MimeType Mp4 { get; } = new("video/mp4");
        public static MimeType WebM { get; } = new("video/webm");
        public static MimeType Avi { get; } = new("video/x-msvideo");
        public static MimeType Mov { get; } = new("video/quicktime");
        public static MimeType Mpeg { get; } = new("video/mpeg");
        public static MimeType Mkv { get; } = new("video/x-matroska");
        public static MimeType Wmv { get; } = new("video/x-ms-wmv");

        #endregion

        #region Audio

        public static MimeType Mp3 { get; } = new("audio/mpeg");
        public static MimeType Wav { get; } = new("audio/wav");
        public static MimeType Aac { get; } = new("audio/aac");
        public static MimeType Ogg { get; } = new("audio/ogg");
        public static MimeType Flac { get; } = new("audio/flac");
        public static MimeType M4a { get; } = new("audio/mp4");
        public static MimeType WebMAudio { get; } = new("audio/webm");

        #endregion

        private static readonly HashSet<MimeType> SupportedTypes =
        [
            // Images
            Jpeg, Png, Gif, WebP, Bmp, Tiff, Svg, Heic, Avif,

            // Videos
            Mp4, WebM, Avi, Mov, Mpeg, Mkv, Wmv,

            // Audio
            Mp3, Wav, Aac, Ogg, Flac, M4a, WebMAudio
        ];

        #region Factory Methods

        public static MimeType Create(string value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);

            if (!TryCreate(value, out var mimeType))
            {
                throw new ArgumentException(
                    $"Unsupported MIME type: '{value}'.",
                    nameof(value)
                );
            }

            return mimeType;
        }

        public static bool TryCreate(
            string? value,
            [NotNullWhen(true)] out MimeType? mimeType)
        {
            mimeType = null;

            if (string.IsNullOrWhiteSpace(value))
                return false;

            var candidate = new MimeType(
                value.Trim().ToLowerInvariant()
            );

            return SupportedTypes.TryGetValue(
                candidate,
                out mimeType
            );
        }

        #endregion

        #region Classification

        public bool IsImage => Type == "image";

        public bool IsVideo => Type == "video";

        public bool IsAudio => Type == "audio";

        #endregion

        #region Equality

        protected override IEnumerable<object?> GetEqualityComponents()
        {
            yield return Value;
        }

        #endregion

        public override string ToString() => Value;
    }
}