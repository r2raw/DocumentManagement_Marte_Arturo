using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Domain.Entity;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace DocumentManagement.Infrastructure.Persistence
{
    public sealed class UnitOfWork : IUnitOfWork
    {
        private readonly DataContext _dataContext;
        private readonly IPublisher _publisher;

        public UnitOfWork(DataContext dbContext, IPublisher publisher)
        {
            _dataContext = dbContext;
            _publisher = publisher;
        }

        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            var entitiesWithEvents = _dataContext.ChangeTracker.Entries()
                .Select(entry => entry.Entity)
                .OfType<IHasDomainEvents>()
                .Where(entity => entity.DomainEvents.Count > 0)
                .ToList();

            int result;
            try
            {
                result = await _dataContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                throw new PersistenceConcurrencyException(ex);
            }
            catch (DbUpdateException ex) when (SqlServerErrors.IsUniqueConstraintViolation(ex))
            {
                throw new DuplicateNameException(ResolveConflictingEntityName(ex));
            }

            foreach (var entity in entitiesWithEvents)
            {
                var events = entity.DomainEvents.ToList();
                entity.ClearDomainEvents();
                foreach (var domainEvent in events)
                    await _publisher.Publish(domainEvent, cancellationToken);
            }

            return result;
        }

        private static string ResolveConflictingEntityName(DbUpdateException ex) =>
            ex.Entries.Select(e => e.Entity).FirstOrDefault() switch
            {
                Document => "document",
                _ => "resource"
            };
    }

}
