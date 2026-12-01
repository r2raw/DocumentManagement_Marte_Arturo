using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Domain.Entity;
using Microsoft.EntityFrameworkCore;


namespace DocumentManagement.Infrastructure.Persistence
{
    public sealed class DocumentRepository : IDocumentRepository
    {
        private readonly DataContext _context;
        public DocumentRepository(DataContext context)
        {
            _context = context;
        }

        public async Task AddAsync(Document document, CancellationToken ct = default) =>
            await _context.Set<Document>().AddAsync(document, ct);

        public Task<bool> FileNameExistsAsync(
            string fileName,
            CancellationToken ct = default)
            => _context.Set<Document>()
            .AnyAsync(d => d.FileName == fileName, ct);

    }
}
