using DocumentManagement.Domain.Common;
using DocumentManagement.Domain.ValueObject;
using BaseValue = DocumentManagement.Domain.ValueObject.ValueObject;

namespace DocumentManagement.Domain.Tests;

public sealed class ValueAndResultTests
{
    public static TheoryData<string> SupportedMimeTypes => new()
    {
        "image/jpeg", "image/png", "image/gif", "image/webp", "image/bmp", "image/tiff", "image/svg+xml", "image/heic", "image/avif",
        "video/mp4", "video/webm", "video/x-msvideo", "video/quicktime", "video/mpeg", "video/x-matroska", "video/x-ms-wmv",
        "audio/mpeg", "audio/wav", "audio/aac", "audio/ogg", "audio/flac", "audio/mp4", "audio/webm"
    };

    [Theory]
    [MemberData(nameof(SupportedMimeTypes))]
    public void Mime_factories_normalize_and_classify_supported_types(string value)
    {
        var normalized = MimeType.Create(value);
        Assert.True(MimeType.TryCreate($" {value.ToUpperInvariant()} ", out var result));
        Assert.Equal(normalized, result);
        Assert.Equal(value, normalized.ToString());
        var parts = value.Split('/');
        Assert.Equal(parts[0], normalized.Type);
        Assert.Equal(parts[1], normalized.SubType);
        Assert.Equal(parts[0] == "image", normalized.IsImage);
        Assert.Equal(parts[0] == "video", normalized.IsVideo);
        Assert.Equal(parts[0] == "audio", normalized.IsAudio);
        Assert.Contains(result!, new HashSet<MimeType> { normalized });
        Assert.Equal(value, new Dictionary<MimeType, string> { [normalized] = value }[result!]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("application/pdf")]
    [InlineData("image/png; charset=utf-8")]
    [InlineData("image")]
    [InlineData("image:png")]
    [InlineData("image/")]
    [InlineData("/png")]
    public void Invalid_mime_types_fail_both_factories(string? value)
    {
        Assert.False(MimeType.TryCreate(value, out var result));
        Assert.Null(result);
        Assert.ThrowsAny<ArgumentException>(() => MimeType.Create(value!));
    }

    [Fact]
    public void Value_equality_checks_component_order_count_and_runtime_type()
    {
        BaseValue first = new Components(1, null);
        BaseValue second = new Components(1, null);
        BaseValue third = new Components(1, null);
        Assert.True(first.Equals(first) && first == second && second == first && second == third && first == third);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.True(first != new Components(null, 1));
        Assert.True(first != new Components(1, 2));
        Assert.True(first != new Components(1));
        Assert.True(first != new OtherComponents(1, null));
        Assert.True(first != null);
        Assert.False(first.Equals("1"));
        Assert.True(MimeType.Png != MimeType.Jpeg);
    }

    [Fact]
    public void Result_conversions_preserve_value_or_error()
    {
        Result<string> success = "value";
        Assert.True(success.IsSuccess);
        Assert.Equal("value", success.Value);
        Assert.Null(success.Error);
        Assert.Null(Result<string?>.Success(null).Value);

        var missing = Error.NotFound("Document", 42);
        Result<string> failure = missing;
        Assert.False(failure.IsSuccess);
        Assert.Null(failure.Value);
        Assert.Equal(new Error("Document.NotFound", "Document with id '42' was not found."), failure.Error);
        Assert.Equal(new Error("Validation.Name", "Required"), Error.Validation("Name", "Required"));
        Assert.Equal(new Error("Duplicate", "Already exists"), Error.Conflict("Duplicate", "Already exists"));
        Assert.Equal(new Error("", ""), Error.None);
    }

    private sealed class Components(params object?[] values) : BaseValue
    {
        protected override IEnumerable<object?> GetEqualityComponents() => values;
    }

    private sealed class OtherComponents(params object?[] values) : BaseValue
    {
        protected override IEnumerable<object?> GetEqualityComponents() => values;
    }
}
