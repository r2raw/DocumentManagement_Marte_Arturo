using DocumentManagement.Domain.Entity;
using System;
using System.Collections.Generic;
using System.Text;

namespace DocumentManagement.Application.Abstractions.Persistence
{
    public interface IDocumentRepository
    {
        Task AddAsync(Document document, CancellationToken ct = default!);

        Task<bool> FileNameExistsAsync(string fileName,CancellationToken ct = default);
    }
}
