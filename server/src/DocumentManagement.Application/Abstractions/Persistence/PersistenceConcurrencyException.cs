namespace DocumentManagement.Application.Abstractions.Persistence;

public sealed class PersistenceConcurrencyException(Exception innerException)
    : Exception("The record changed during the operation.", innerException);
