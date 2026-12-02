namespace DailyTaskTracker.Services;

/// <summary>Raised when task data cannot be read from or written to storage.</summary>
public sealed class StorageException : Exception
{
    /// <summary>Initializes a new instance with a message.</summary>
    public StorageException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance with a message and the underlying cause.</summary>
    public StorageException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
