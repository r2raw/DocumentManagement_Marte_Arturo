using DocumentManagement.Application.Behaviors;
using DocumentManagement.Application.Features.Documents.DeleteDocument;
using DocumentManagement.Application.Features.Documents.PaginatedDocument;
using DocumentManagement.Application.Features.Documents.UploadDocument;
using DocumentManagement.Domain.Entity;
using FluentValidation;
using FluentValidation.TestHelper;

namespace DocumentManagement.Application.Tests;

public sealed class ValidationTests
{
    private static UploadDocumentCommand ValidUpload => new("image.png", " IMAGE/PNG ", 1, Stream.Null);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(Document.MaxFileNameLength, Document.MaxFileSize)]
    public void Upload_validator_accepts_boundaries(int nameLength, int size) =>
        new UploadDocumentValidator().TestValidate(ValidUpload with
            { OriginalFileName = new string('a', nameLength), FileSize = size }).ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData(null, null, -1)]
    [InlineData("", "", 0)]
    [InlineData(" ", "application/pdf", Document.MaxFileSize + 1)]
    public void Upload_validator_reports_all_invalid_properties(string? name, string? mime, long size)
    {
        var errors = new UploadDocumentValidator().TestValidate(new UploadDocumentCommand(name!, mime!, size, null!));
        errors.ShouldHaveValidationErrorFor(x => x.OriginalFileName).WithErrorCode("NotEmptyValidator");
        errors.ShouldHaveValidationErrorFor(x => x.ContentType);
        errors.ShouldHaveValidationErrorFor(x => x.FileSize);
        errors.ShouldHaveValidationErrorFor(x => x.Content).WithErrorCode("NotNullValidator");
    }

    [Fact]
    public void Upload_validator_rejects_unreadable_stream_and_overlong_name()
    {
        var content = new MemoryStream();
        content.Dispose();
        var result = new UploadDocumentValidator().TestValidate(ValidUpload with
            { OriginalFileName = new string('a', Document.MaxFileNameLength + 1), Content = content });
        result.ShouldHaveValidationErrorFor(x => x.Content);
        result.ShouldHaveValidationErrorFor(x => x.OriginalFileName).WithErrorCode("MaximumLengthValidator");
    }

    [Theory]
    [InlineData(10)]
    [InlineData(50)]
    [InlineData(100)]
    public void Page_validator_accepts_supported_sizes(int take) =>
        new PaginatedDocumentQueryValidator().TestValidate(new PaginatedDocumentQuery(null, take, int.MaxValue, null, false))
            .ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(101)]
    public void Page_validator_rejects_unsupported_sizes_and_negative_offset(int take)
    {
        var errors = new PaginatedDocumentQueryValidator().TestValidate(new PaginatedDocumentQuery(null, take, -1, null, false));
        errors.ShouldHaveValidationErrorFor(x => x.Take);
        errors.ShouldHaveValidationErrorFor(x => x.Skip);
    }

    [Fact]
    public void Delete_validator_requires_nonempty_identifier()
    {
        var validator = new DeleteDocumentValidator();
        validator.TestValidate(new DeleteDocumentCommand(Guid.Empty)).ShouldHaveValidationErrorFor(x => x.id);
        validator.TestValidate(new DeleteDocumentCommand(Guid.NewGuid())).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Validation_behavior_passes_token_to_next_for_valid_or_unvalidated_requests(bool validate)
    {
        using var source = new CancellationTokenSource();
        var behavior = new ValidationBehavior<UploadDocumentCommand, int>(validate ? [new UploadDocumentValidator()] : []);
        var result = await behavior.Handle(ValidUpload, token =>
        {
            Assert.Equal(source.Token, token);
            return Task.FromResult(17);
        }, source.Token);
        Assert.Equal(17, result);
    }

    [Fact]
    public async Task Validation_behavior_aggregates_failures_without_running_handler()
    {
        var first = new InlineValidator<UploadDocumentCommand>();
        first.RuleFor(x => x.OriginalFileName).NotEmpty();
        var second = new InlineValidator<UploadDocumentCommand>();
        second.RuleFor(x => x.FileSize).GreaterThan(0);
        var behavior = new ValidationBehavior<UploadDocumentCommand, int>([first, second]);
        var exception = await Assert.ThrowsAsync<ValidationException>(() => behavior.Handle(
            ValidUpload with { OriginalFileName = "", FileSize = 0 },
            _ => throw new InvalidOperationException("Handler must not run."), default));
        Assert.Equal(new[] { "OriginalFileName", "FileSize" }, exception.Errors.Select(e => e.PropertyName));
    }
}
