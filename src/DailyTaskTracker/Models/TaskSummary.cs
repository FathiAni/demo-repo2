namespace DailyTaskTracker.Models;

/// <summary>Task counts used for reporting.</summary>
/// <param name="Total">Number of tasks.</param>
/// <param name="Completed">Number of completed tasks.</param>
public sealed record TaskSummary(int Total, int Completed)
{
    /// <summary>Number of tasks not yet completed.</summary>
    public int Pending => Total - Completed;
}
