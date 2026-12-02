using DailyTaskTracker.Models;

namespace DailyTaskTracker.Services;

/// <summary>Business rules for managing tasks (business layer).</summary>
public interface ITaskService
{
    /// <summary>Gets the tasks scheduled for a date.</summary>
    /// <param name="date">The calendar date.</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    Task<IReadOnlyList<TaskItem>> GetTasksByDateAsync(DateOnly date, CancellationToken cancellationToken = default);

    /// <summary>Adds a pending task.</summary>
    /// <param name="title">Task title; must not be empty or whitespace.</param>
    /// <param name="date">The calendar date for the task.</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    /// <exception cref="ArgumentException">The title is empty or whitespace.</exception>
    Task<TaskItem> AddTaskAsync(string title, DateOnly date, CancellationToken cancellationToken = default);

    /// <summary>Deletes a task.</summary>
    /// <param name="id">The task identifier.</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    /// <returns>True if the task was deleted; false if it does not exist.</returns>
    Task<bool> DeleteTaskAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Marks a task completed or pending.</summary>
    /// <param name="id">The task identifier.</param>
    /// <param name="isCompleted">True for completed; false for pending.</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    /// <returns>True if the task was updated; false if it does not exist.</returns>
    Task<bool> SetCompletedAsync(Guid id, bool isCompleted, CancellationToken cancellationToken = default);

    /// <summary>Gets total, completed and pending counts for a date.</summary>
    /// <param name="date">The calendar date.</param>
    /// <param name="cancellationToken">Token to cancel the operation.</param>
    Task<TaskSummary> GetSummaryAsync(DateOnly date, CancellationToken cancellationToken = default);
}
