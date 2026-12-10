using DailyTaskTracker.Models;
using DailyTaskTracker.Services;

namespace DailyTaskTracker.Tests.Fakes;

/// <summary>Hand-written fake storage that records calls and can simulate failures and latency.</summary>
internal sealed class InMemoryStorageService : IStorageService
{
    public InMemoryStorageService(params TaskItem[] initial)
    {
        Stored = initial.ToList();
    }

    public IReadOnlyList<TaskItem> Stored { get; private set; }

    public int LoadCount { get; private set; }

    public int SaveCount { get; private set; }

    public Exception? LoadFailure { get; set; }

    public Exception? SaveFailure { get; set; }

    /// <summary>When true, saves yield so interleaving bugs in callers become visible.</summary>
    public bool SimulateLatency { get; set; }

    public Task<IReadOnlyList<TaskItem>> LoadAsync(CancellationToken cancellationToken = default)
    {
        LoadCount++;
        if (LoadFailure is not null)
        {
            throw LoadFailure;
        }

        return Task.FromResult<IReadOnlyList<TaskItem>>(Stored.ToList());
    }

    public async Task SaveAsync(IReadOnlyList<TaskItem> tasks, CancellationToken cancellationToken = default)
    {
        if (SimulateLatency)
        {
            await Task.Delay(5, cancellationToken);
        }

        if (SaveFailure is not null)
        {
            throw SaveFailure;
        }

        SaveCount++;
        Stored = tasks.ToList();
    }
}
