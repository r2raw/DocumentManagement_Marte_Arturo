namespace DocumentManagement.Domain.DomainEvent
{
    public sealed record DocumentUploadedDomainEvent(
        Guid DocumentId,
        string FileName
        ) : DomainEvent;
}
