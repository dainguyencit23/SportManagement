namespace SportManagement.Services.Exceptions;

// ADDED: Maps SQL Server deadlock victims to a retryable service-level exception.
/// <summary>Signals a retryable database concurrency conflict.</summary>
public sealed class ConcurrencyConflictException : Exception
{
    /// <summary>Creates a retryable concurrency exception while preserving the database failure.</summary>
    /// <param name="message">A safe description of the concurrency conflict.</param>
    /// <param name="innerException">The underlying database exception.</param>
    public ConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}