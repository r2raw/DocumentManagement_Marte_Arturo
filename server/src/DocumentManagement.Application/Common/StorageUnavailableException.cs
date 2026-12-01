namespace DocumentManagement.Application.Common
{
    public sealed class StorageUnavailableException : Exception
    {
        public StorageUnavailableException(
            string message,
            Exception? innerException = null)
            : base(message, innerException)
        {
        }
    }
}
