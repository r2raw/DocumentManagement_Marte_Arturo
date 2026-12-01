namespace DocumentManagement.Domain.Entity
{
    public abstract class AuditableEntity<TId> : Entity<TId>
        where TId : notnull
    {
        public DateTimeOffset CreatedAtUtc { get; protected set; }
        public DateTimeOffset? UpdatedAtUtc { get; private set; }
        public bool IsArchived { get; private set; }
        protected AuditableEntity() { }
        protected AuditableEntity(TId id) : base(id) => CreatedAtUtc = DateTimeOffset.UtcNow;
        protected void Touch() => UpdatedAtUtc = DateTimeOffset.UtcNow;
        public void Archive()
        {
            if (IsArchived)
                throw new InvalidOperationException("Already archived.");
            IsArchived = true;
            Touch();
        }

        public void Restore()
        {
            if (!IsArchived)
                throw new InvalidOperationException("Not archived.");
            IsArchived = false;
            Touch();
        }

    }
}