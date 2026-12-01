using DocumentManagement.Domain.DomainEvent;

namespace DocumentManagement.Domain.Entity
{
    public abstract class Entity <TId> : IEquatable<Entity<TId>>, IHasDomainEvents where TId : notnull
    {
        private readonly List<IDomainEvent> _domainEvents = new();
        public TId Id { get; protected set; } = default!;
        public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();
        protected Entity() { }
        protected Entity(TId id) => Id = id;
        protected void AddDomainEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
        public void ClearDomainEvents() => _domainEvents.Clear();
        public bool Equals(Entity<TId>? other)
        {
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;
            if (GetType() != other.GetType()) return false;
            return EqualityComparer<TId>.Default.Equals(Id, other.Id);
        }

        public override bool Equals(object? obj) => Equals(obj as Entity<TId>);
        public override int GetHashCode() => (GetType(), Id).GetHashCode();
        public static bool operator ==(Entity<TId>? left, Entity<TId>? right) =>
            left is null ? right is null : left.Equals(right);
        public static bool operator !=(Entity<TId>? left, Entity<TId>? right) => !(left == right);
    }
}
