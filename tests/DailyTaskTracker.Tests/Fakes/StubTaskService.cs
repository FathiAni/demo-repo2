using DailyTaskTracker.Models;
using DailyTaskTracker.Services;

namespace DailyTaskTracker.Tests.Fakes;

/// <summary>
/// Hand-written fake business service for isolated <c>MainViewModel</c> tests. Unlike
/// <see cref="InMemoryStorageService"/> plus the real <c>TaskService</c>, this lets tests gate a
/// single call to simulate a slow load, which is needed to test cancellation of a stale reload.
/// </summary>
internal sealed class StubTaskService : ITaskService
{
    private readonly Dictionary<DateOnly, List<TaskItem>> _tasksByDate = [];

    public Exception? GetTasksFailure { get; set; }

    public Exception? AddTaskFailure { get; set; }

    public Exception? DeleteTaskFailure { get; set; }

    public Exception? SetCompletedFailure { get; set; }

    /// <summary>When set, the next call to <see cref="GetTasksByDateAsync"/> awaits this before returning.</summary>
    public TaskCompletionSource? NextGetTasksGate { get; set; }

    /// <summary>When set, the next call to <see cref="AddTaskAsync"/> awaits this before returning.</summary>
    public TaskCompletionSource? NextAddTaskGate { get; set; }

    public List<DateOnly> GetTasksCalls { get; } = [];

    public void SeedTasks(DateOnly day, params TaskItem[] tasks) => _tasksByDate[day] = [.. tasks];

    public async Task<IReadOnlyList<TaskItem>> GetTasksByDateAsync(DateOnly day, CancellationToken cancellationToken = default)
    {
        GetTasksCalls.Add(day);
        var gate = NextGetTasksGate;
        NextGetTasksGate = null;
        if (gate is not null)
        {
            await gate.Task.WaitAsync(cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (GetTasksFailure is not null)
        {
            throw GetTasksFailure;
        }

        return _tasksByDate.TryGetValue(day, out var tasks) ? tasks : [];
    }

    public async Task<TaskItem> AddTaskAsync(string title, DateOnly day, CancellationToken cancellationToken = default)
    {
        var gate = NextAddTaskGate;
        NextAddTaskGate = null;
        if (gate is not null)
        {
            await gate.Task.WaitAsync(cancellationToken);
        }

        if (AddTaskFailure is not null)
        {
            throw AddTaskFailure;
        }

        var task = new TaskItem(Guid.NewGuid(), title, day, false);
        if (!_tasksByDate.TryGetValue(day, out var list))
        {
            list = [];
            _tasksByDate[day] = list;
        }

        list.Add(task);
        return task;
    }

    public Task<bool> DeleteTaskAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (DeleteTaskFailure is not null)
        {
            throw DeleteTaskFailure;
        }

        foreach (var list in _tasksByDate.Values)
        {
            if (list.RemoveAll(task => task.Id == id) > 0)
            {
                return Task.FromResult(true);
            }
        }

        return Task.FromResult(false);
    }

    public Task<bool> SetCompletedAsync(Guid id, bool isCompleted, CancellationToken cancellationToken = default)
    {
        if (SetCompletedFailure is not null)
        {
            throw SetCompletedFailure;
        }

        foreach (var list in _tasksByDate.Values)
        {
            var index = list.FindIndex(task => task.Id == id);
            if (index >= 0)
            {
                list[index] = list[index] with { IsCompleted = isCompleted };
                return Task.FromResult(true);
            }
        }

        return Task.FromResult(false);
    }

    public Task<TaskSummary> GetSummaryAsync(DateOnly day, CancellationToken cancellationToken = default)
    {
        var tasks = _tasksByDate.TryGetValue(day, out var list) ? list : [];
        return Task.FromResult(new TaskSummary(tasks.Count, tasks.Count(task => task.IsCompleted)));
    }
}
