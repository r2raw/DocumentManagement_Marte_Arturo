using FluentValidation;
using DocumentManagement.Domain.Entity;
using DocumentManagement.Domain.ValueObject;

namespace DocumentManagement.Application.Features.Documents.UploadDocument
{
    public sealed class UploadDocumentValidator
        : AbstractValidator<UploadDocumentCommand>
    {
        public UploadDocumentValidator()
        {
            RuleFor(x => x.OriginalFileName)
                .NotEmpty()
                .MaximumLength(Document.MaxFileNameLength);

            RuleFor(x => x.FileSize)
                .Cascade(CascadeMode.Stop)
                .GreaterThan(0)
                .WithMessage("File cannot be empty.")
                .LessThanOrEqualTo(Document.MaxFileSize)
                .WithMessage("File size must not exceed 10 MB.");

            RuleFor(x => x.ContentType)
                .Cascade(CascadeMode.Stop)
                .NotEmpty()
                .Must(value => MimeType.TryCreate(value, out _))
                .WithMessage("Unsupported file type.");

            RuleFor(x => x.Content)
                .Cascade(CascadeMode.Stop)
                .NotNull()
                .Must(stream => stream.CanRead)
                .WithMessage("The uploaded file cannot be read.");
        }
    }
}