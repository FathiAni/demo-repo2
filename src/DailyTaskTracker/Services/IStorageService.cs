using DailyTaskTracker.Models;

namespace DailyTaskTracker.Services;

/// <summary>Persists and retrieves the full task list (data layer).</summary>
public interface IStorageService
{
    /// <summary>Loads all tasks. Returns an empty list if no data exists yet.</summary>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    /// <exception cref="StorageException">The data exists but cannot be read or parsed.</exception>
    Task<IReadOnlyList<TaskItem>> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>Replaces the stored task list.</summary>
    /// <param name="tasks">The complete list of tasks to store.</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    /// <exception cref="StorageException">The data cannot be written.</exception>
    Task SaveAsync(IReadOnlyList<TaskItem> tasks, CancellationToken cancellationToken = default);
}
