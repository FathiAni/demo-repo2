using DailyTaskTracker.Models;
using Microsoft.Extensions.Logging;

namespace DailyTaskTracker.Services;

/// <summary>
/// Business rules for tasks. Keeps the task list cached in memory and serialises all access so
/// concurrent commands cannot overwrite each other. The cache is only updated after a successful save.
/// </summary>
public sealed partial class TaskService : ITaskService, IDisposable
{
    /// <summary>Maximum number of characters in a task title.</summary>
    public const int MaxTitleLength = 200;

    private readonly IStorageService _storage;
    private readonly ILogger<TaskService> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IReadOnlyList<TaskItem>? _cache;

    /// <summary>Initializes the service.</summary>
    /// <param name="storage">The data layer.</param>
    /// <param name="logger">Logger. Task titles are never logged.</param>
    public TaskService(IStorageService storage, ILogger<TaskService> logger)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(logger);
        _storage = storage;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TaskItem>> GetTasksByDateAsync(DateOnly day, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var all = await EnsureLoadedAsync(cancellationToken);
            return all.Where(task => task.Date == day).ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<TaskItem> AddTaskAsync(string title, DateOnly day, CancellationToken cancellationToken = default)
    {
        var cleanTitle = ValidateTitle(title);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var current = await EnsureLoadedAsync(cancellationToken);
            var item = new TaskItem(Guid.NewGuid(), cleanTitle, day, false);
            List<TaskItem> updated = [.. current, item];

            await _storage.SaveAsync(updated, cancellationToken);
            _cache = updated;
            LogTaskAdded();
            return item;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<bool> DeleteTaskAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var current = await EnsureLoadedAsync(cancellationToken);
            var index = IndexOf(current, id);
            if (index < 0)
            {
                return false;
            }

            var updated = current.ToList();
            updated.RemoveAt(index);

            await _storage.SaveAsync(updated, cancellationToken);
            _cache = updated;
            LogTaskDeleted();
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<bool> SetCompletedAsync(Guid id, bool isCompleted, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var current = await EnsureLoadedAsync(cancellationToken);
            var index = IndexOf(current, id);
            if (index < 0)
            {
                return false;
            }

            if (current[index].IsCompleted == isCompleted)
            {
                return true;
            }

            var updated = current.ToList();
            updated[index] = updated[index] with { IsCompleted = isCompleted };

            await _storage.SaveAsync(updated, cancellationToken);
            _cache = updated;
            LogTaskCompletionChanged(isCompleted);
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<TaskSummary> GetSummaryAsync(DateOnly day, CancellationToken cancellationToken = default)
    {
        var tasks = await GetTasksByDateAsync(day, cancellationToken);
        return new TaskSummary(tasks.Count, tasks.Count(task => task.IsCompleted));
    }

    /// <inheritdoc />
    public void Dispose() => _gate.Dispose();

    [LoggerMessage(Level = LogLevel.Debug, Message = "Task added.")]
    private partial void LogTaskAdded();

    [LoggerMessage(Level = LogLevel.Debug, Message = "Task deleted.")]
    private partial void LogTaskDeleted();

    [LoggerMessage(Level = LogLevel.Debug, Message = "Task completion changed (IsCompleted={IsCompleted}).")]
    private partial void LogTaskCompletionChanged(bool isCompleted);

    private static string ValidateTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Enter a task title.", nameof(title));
        }

        var trimmed = title.Trim();
        if (trimmed.Length > MaxTitleLength)
        {
            throw new ArgumentException($"Title must be at most {MaxTitleLength} characters.", nameof(title));
        }

        return trimmed;
    }

    private static int IndexOf(IReadOnlyList<TaskItem> tasks, Guid id)
    {
        for (var i = 0; i < tasks.Count; i++)
        {
            if (tasks[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    // Must be called while holding _gate. A failed load is not cached, so the next call retries.
    private async Task<IReadOnlyList<TaskItem>> EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        _cache ??= await _storage.LoadAsync(cancellationToken);
        return _cache;
    }
}
