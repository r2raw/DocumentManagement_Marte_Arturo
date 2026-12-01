

namespace DocumentManagement.Application.Common
{
    public sealed class DocumentNotFoundException : AppException
    {
        public DocumentNotFoundException()
        : base(404, "Not Found", "Document was not found.") { }
    }
}
