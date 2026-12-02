using FluentValidation;

namespace DocumentManagement.Application.Features.Documents.PaginatedDocument
{
    public sealed class PaginatedDocumentQueryValidator : AbstractValidator<PaginatedDocumentQuery>
    {
        private static readonly int[] AllowedPageSizes = [10, 50, 100];

        public PaginatedDocumentQueryValidator()
        {
            RuleFor(x => x.Take)
                .Must(t => AllowedPageSizes.Contains(t))
                .WithMessage($"Take must be one of: {string.Join(", ", AllowedPageSizes)}.");

            RuleFor(x => x.Skip).GreaterThanOrEqualTo(0);
        }
    }

}
