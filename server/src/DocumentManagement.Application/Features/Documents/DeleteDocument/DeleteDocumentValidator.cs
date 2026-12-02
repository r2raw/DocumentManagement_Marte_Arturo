using FluentValidation;
using System;
using System.Collections.Generic;
using System.Text;

namespace DocumentManagement.Application.Features.Documents.DeleteDocument
{
    public sealed class DeleteDocumentValidator : AbstractValidator<DeleteDocumentCommand>
    {
        public DeleteDocumentValidator() {
            RuleFor(d => d.id).NotEmpty();
        }
    }
}
