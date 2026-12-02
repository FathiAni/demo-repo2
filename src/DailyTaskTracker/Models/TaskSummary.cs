namespace DailyTaskTracker.Models;

/// <summary>Task counts used for reporting.</summary>
/// <param name="Total">Number of tasks.</param>
/// <param name="Completed">Number of completed tasks.</param>
/// <param name="Pending">Number of tasks not yet completed.</param>
public sealed record TaskSummary(int Total, int Completed, int Pending);
