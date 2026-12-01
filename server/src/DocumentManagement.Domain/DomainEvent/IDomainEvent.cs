

namespace DocumentManagement.Domain.DomainEvent
{
    public interface IDomainEvent
    {
        Guid Id { get; }
        DateTimeOffset OccurredOn { get; }
    }
}
