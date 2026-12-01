using DocumentManagement.Domain.Entity;

namespace DocumentManagement.Application.Abstractions.Persistence
{
    public interface IRepository<TEntity, TId>
    where TEntity : Entity<TId>
    where TId : notnull
    {
        Task<TEntity?> GetByIdAsync(TId id, CancellationToken cancellationToken = default);
        Task AddAsync(TEntity entity, CancellationToken cancellationToken = default);
    }
}
