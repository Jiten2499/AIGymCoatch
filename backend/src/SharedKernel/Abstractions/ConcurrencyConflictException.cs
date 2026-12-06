namespace LifeFitAI.SharedKernel.Abstractions;

/// <summary>Raised when EF optimistic concurrency (rowversion) detects a conflicting update.</summary>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException()
        : base("The record was changed by another request. Reload and try again.")
    {
    }

    public ConcurrencyConflictException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
