using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Application.Common;
using DocumentManagement.Application.DTOs.Documents;
using DocumentManagement.Domain.Common;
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

        public async Task<(List<DocumentListItemDTO> Items, int Total)> GetPaginatedDocuments(string? search, int take, int skip, string? sortBy, bool sortDesc, CancellationToken cancellationToken = default)
        {
            var query = _context.Set<Document>()
                .AsNoTracking()
                .Where(d => !d.IsArchived);

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                query = query.Where(d =>
                    d.FileName.Contains(search));
            }

            var total = await query.CountAsync(cancellationToken);

            query = (sortBy?.ToLowerInvariant(), sortDesc) switch
            {
                ("filename", false) => query.OrderBy(d => d.FileName),
                ("filename", true) => query.OrderByDescending(d => d.FileName),

                ("filesize", false) => query.OrderBy(d => d.FileSize),
                ("filesize", true) => query.OrderByDescending(d => d.FileSize),

                ("createdatutc", false) => query.OrderBy(d => d.CreatedAtUtc),
                ("createdatutc", true) => query.OrderByDescending(d => d.CreatedAtUtc),

                _ => query.OrderByDescending(d => d.CreatedAtUtc)
            };

            var documents = await ((IOrderedQueryable<Document>)query)
                .ThenBy(d => d.Id)
                .Skip(skip)
                .Take(take)
                .Select(d => new
                {
                    d.Id,
                    d.FileName,
                    d.FileSize,
                    d.MimeType,
                    d.CreatedAtUtc
                })
                .ToListAsync(cancellationToken);

            // Map Value Object to primitive
            var items = documents.Select(d => new DocumentListItemDTO(
                d.Id,
                d.FileName,
                d.FileSize,
                d.MimeType.Value,
                d.CreatedAtUtc
            )).ToList();

            return (items, total);
        }

        public async Task<DocumentStorageDTO?> GetDocumentStorageAsync(Guid id, CancellationToken ct = default)
        {
            var result = await _context.Set<Document>()
                .AsNoTracking()
                .Where(d => d.Id == id)
                .Select(d => new
                {
                    d.Id,
                    d.FileName,
                    d.MimeType,
                    d.FileSize,
                    d.StorageKey,
                    d.CreatedAtUtc,
                    d.StorageProvider,
                }).FirstOrDefaultAsync(ct);

            if (result == null) return null;

            var dto = new DocumentStorageDTO(
                result.Id,
                result.FileName,
                result.MimeType,
                result.StorageKey,
                result.StorageProvider);

            return dto;
        }

        public Task<Document?> GetActiveDocumentAsync(Guid id, CancellationToken cancellationToken = default) =>
            _context.Set<Document>()
                .AsNoTracking()
                .FirstOrDefaultAsync(d => d.Id == id && !d.IsArchived, cancellationToken);
    }
}
