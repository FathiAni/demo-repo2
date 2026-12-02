namespace DailyTaskTracker.Models;

/// <summary>A single task scheduled for a calendar date.</summary>
/// <param name="Id">Stable unique identifier used for delete and update.</param>
/// <param name="Title">Short description of the task.</param>
/// <param name="Date">The calendar day the task belongs to (no time of day).</param>
/// <param name="IsCompleted">True when completed; false when pending.</param>
public sealed record TaskItem(Guid Id, string Title, DateOnly Date, bool IsCompleted);
