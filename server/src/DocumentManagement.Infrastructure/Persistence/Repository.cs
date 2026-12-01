using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Domain.Entity;

namespace DocumentManagement.Infrastructure.Persistence
{
    public class Repository<TEntity, TId> : IRepository<TEntity, TId>
    where TEntity : Entity<TId>
    where TId : notnull
    {
        private readonly DataContext _dataContext;
        public Repository(DataContext dbContext) => _dataContext = dbContext;

        public async Task<TEntity?> GetByIdAsync(TId id, CancellationToken cancellationToken = default) =>
            await _dataContext.Set<TEntity>().FindAsync([id], cancellationToken);

        public Task AddAsync(TEntity entity, CancellationToken cancellationToken = default)
        {
            _dataContext.Set<TEntity>().Add(entity);
            return Task.CompletedTask;
        }
    }

}
