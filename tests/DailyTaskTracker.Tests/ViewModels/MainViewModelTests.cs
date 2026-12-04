using DailyTaskTracker.Models;
using DailyTaskTracker.Services;
using DailyTaskTracker.Tests.Fakes;
using DailyTaskTracker.ViewModels;

namespace DailyTaskTracker.Tests.ViewModels;

public sealed class MainViewModelTests
{
    private static readonly DateOnly Today = new(2026, 12, 3);
    private static readonly DateOnly Tomorrow = new(2026, 12, 4);
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 8, 0, 0, TimeSpan.Zero);

    private readonly StubTaskService _taskService = new();
    private readonly MainViewModel _sut;

    public MainViewModelTests()
    {
        _sut = new MainViewModel(_taskService, new FakeTimeProvider(Now));
    }

    [Fact]
    public async Task AddTaskCommand_CalledWhileAlreadyRunning_IsBlockedByFramework()
    {
        // CommunityToolkit's generated AsyncRelayCommand disables re-entrancy by default when a
        // custom CanExecute is specified, so a rapid double-click cannot add a duplicate task.
        // Verified empirically (not assumed) before relying on it: CanExecute(null) returns false
        // while IsRunning is true.
        _sut.NewTaskTitle = "Write report";
        var gate = new TaskCompletionSource();
        _taskService.NextAddTaskGate = gate;

        var firstAdd = _sut.AddTaskCommand.ExecuteAsync(null);

        Assert.True(_sut.AddTaskCommand.IsRunning);
        Assert.False(_sut.AddTaskCommand.CanExecute(null));

        gate.TrySetResult();
        await firstAdd;

        Assert.Single(_sut.Tasks);
    }

    [Fact]
    public void Constructor_SetsSelectedDateFromTimeProvider()
    {
        Assert.Equal(Today.ToDateTime(TimeOnly.MinValue), _sut.SelectedDate);
    }

    [Fact]
    public async Task LoadCommand_PopulatesTasksAndSummaryForSelectedDate()
    {
        var pending = new TaskItem(Guid.NewGuid(), "Write report", Today, false);
        var done = new TaskItem(Guid.NewGuid(), "Review code", Today, true);
        _taskService.SeedTasks(Today, pending, done);

        await _sut.LoadCommand.ExecuteAsync(null);

        Assert.Equal([pending, done], _sut.Tasks);
        Assert.Equal(new TaskSummary(2, 1), _sut.Summary);
        Assert.Null(_sut.ErrorMessage);
    }

    [Fact]
    public async Task LoadCommand_NoTasksForDate_SetsZeroSummaryAndEmptyTasks()
    {
        await _sut.LoadCommand.ExecuteAsync(null);

        Assert.Empty(_sut.Tasks);
        Assert.Equal(new TaskSummary(0, 0), _sut.Summary);
    }

    [Fact]
    public async Task LoadCommand_SelectedDateNull_ClearsTasksAndSummary()
    {
        _taskService.SeedTasks(Today, new TaskItem(Guid.NewGuid(), "A", Today, false));
        await _sut.LoadCommand.ExecuteAsync(null);
        Assert.Single(_sut.Tasks);

        _sut.SelectedDate = null;
        await _sut.WaitForDateChangeLoadAsync();

        Assert.Empty(_sut.Tasks);
        Assert.Equal(new TaskSummary(0, 0), _sut.Summary);
    }

    [Fact]
    public async Task LoadCommand_ServiceThrowsStorageException_SetsErrorMessageAndKeepsPreviousTasks()
    {
        var existing = new TaskItem(Guid.NewGuid(), "A", Today, false);
        _taskService.SeedTasks(Today, existing);
        await _sut.LoadCommand.ExecuteAsync(null);

        _taskService.GetTasksFailure = new StorageException("disk unavailable");
        await _sut.LoadCommand.ExecuteAsync(null);

        Assert.Equal("disk unavailable", _sut.ErrorMessage);
        Assert.Equal([existing], _sut.Tasks);
    }

    [Fact]
    public async Task SelectedDateChanged_TriggersReloadForNewDate()
    {
        _taskService.SeedTasks(Tomorrow, new TaskItem(Guid.NewGuid(), "A", Tomorrow, false));

        _sut.SelectedDate = Tomorrow.ToDateTime(TimeOnly.MinValue);
        await _sut.WaitForDateChangeLoadAsync();

        Assert.Single(_sut.Tasks);
        Assert.Contains(Tomorrow, _taskService.GetTasksCalls);
    }

    [Fact]
    public async Task SelectedDateChanged_CancelsStaleLoad_KeepsOnlyLatestDateResults()
    {
        _taskService.SeedTasks(Today, new TaskItem(Guid.NewGuid(), "Stale", Today, false));
        _taskService.SeedTasks(Tomorrow, new TaskItem(Guid.NewGuid(), "Fresh", Tomorrow, false));

        var gate = new TaskCompletionSource();
        _taskService.NextGetTasksGate = gate;

        // Starts a load for Today that blocks on the gate.
        var staleLoad = _sut.LoadCommand.ExecuteAsync(null);

        // Changing the date starts a second load, which must cancel the first.
        _sut.SelectedDate = Tomorrow.ToDateTime(TimeOnly.MinValue);
        await _sut.WaitForDateChangeLoadAsync();

        gate.TrySetResult();
        await staleLoad;

        Assert.Single(_sut.Tasks);
        Assert.Equal("Fresh", _sut.Tasks[0].Title);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CanAddTask_BlankOrWhitespaceTitle_CommandDisabled(string? title)
    {
        _sut.NewTaskTitle = title ?? string.Empty;

        Assert.False(_sut.AddTaskCommand.CanExecute(null));
    }

    [Fact]
    public void CanAddTask_NoSelectedDate_CommandDisabled()
    {
        _sut.NewTaskTitle = "Write report";
        _sut.SelectedDate = null;

        Assert.False(_sut.AddTaskCommand.CanExecute(null));
    }

    [Fact]
    public void CanAddTask_ValidTitleAndDate_CommandEnabled()
    {
        _sut.NewTaskTitle = "Write report";

        Assert.True(_sut.AddTaskCommand.CanExecute(null));
    }

    [Fact]
    public async Task AddTaskCommand_ValidTitle_AddsTaskClearsInputAndReloads()
    {
        _sut.NewTaskTitle = "Write report";

        await _sut.AddTaskCommand.ExecuteAsync(null);

        Assert.Equal(string.Empty, _sut.NewTaskTitle);
        Assert.Single(_sut.Tasks);
        Assert.Equal("Write report", _sut.Tasks[0].Title);
        Assert.Equal(new TaskSummary(1, 0), _sut.Summary);
    }

    [Fact]
    public async Task AddTaskCommand_ServiceThrowsArgumentException_SetsErrorMessageAndKeepsInput()
    {
        _sut.NewTaskTitle = "Write report";
        _taskService.AddTaskFailure = new ArgumentException("Title must be at most 200 characters.");

        await _sut.AddTaskCommand.ExecuteAsync(null);

        Assert.Equal("Title must be at most 200 characters.", _sut.ErrorMessage);
        Assert.Equal("Write report", _sut.NewTaskTitle);
        Assert.Empty(_sut.Tasks);
    }

    [Fact]
    public async Task DeleteTaskCommand_ExistingTask_RemovesAndReloads()
    {
        var task = new TaskItem(Guid.NewGuid(), "A", Today, false);
        _taskService.SeedTasks(Today, task);
        await _sut.LoadCommand.ExecuteAsync(null);

        await _sut.DeleteTaskCommand.ExecuteAsync(task);

        Assert.Empty(_sut.Tasks);
        Assert.Equal(new TaskSummary(0, 0), _sut.Summary);
    }

    [Fact]
    public async Task DeleteTaskCommand_ServiceThrowsStorageException_SetsErrorMessage()
    {
        var task = new TaskItem(Guid.NewGuid(), "A", Today, false);
        _taskService.DeleteTaskFailure = new StorageException("disk full");

        await _sut.DeleteTaskCommand.ExecuteAsync(task);

        Assert.Equal("disk full", _sut.ErrorMessage);
    }

    [Fact]
    public async Task DeleteTaskCommand_NullTask_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _sut.DeleteTaskCommand.ExecuteAsync(null));
    }

    [Fact]
    public async Task ToggleCompletedCommand_TogglesTaskAndReloads()
    {
        var task = new TaskItem(Guid.NewGuid(), "A", Today, false);
        _taskService.SeedTasks(Today, task);
        await _sut.LoadCommand.ExecuteAsync(null);

        await _sut.ToggleCompletedCommand.ExecuteAsync(task);

        Assert.True(Assert.Single(_sut.Tasks).IsCompleted);
        Assert.Equal(new TaskSummary(1, 1), _sut.Summary);
    }

    [Fact]
    public async Task ToggleCompletedCommand_ServiceThrowsStorageException_SetsErrorMessage()
    {
        var task = new TaskItem(Guid.NewGuid(), "A", Today, false);
        _taskService.SetCompletedFailure = new StorageException("disk full");

        await _sut.ToggleCompletedCommand.ExecuteAsync(task);

        Assert.Equal("disk full", _sut.ErrorMessage);
    }

    [Fact]
    public async Task ToggleCompletedCommand_ServiceThrowsStorageException_StillReloadsSoUiStaysInSync()
    {
        // The checkbox is bound one-way, but WPF's ToggleButton still flips its own visual state
        // on click via SetCurrentValue, independent of the binding. If a failed toggle does not
        // reload, the checkbox can show the wrong (unsaved) state until something else reloads.
        var task = new TaskItem(Guid.NewGuid(), "A", Today, false);
        _taskService.SeedTasks(Today, task);
        await _sut.LoadCommand.ExecuteAsync(null);
        var loadCallsBefore = _taskService.GetTasksCalls.Count;

        _taskService.SetCompletedFailure = new StorageException("disk full");
        await _sut.ToggleCompletedCommand.ExecuteAsync(task);

        Assert.True(_taskService.GetTasksCalls.Count > loadCallsBefore);
        Assert.False(_sut.Tasks[0].IsCompleted);
        Assert.Equal("disk full", _sut.ErrorMessage);
    }

    [Fact]
    public async Task ToggleCompletedCommand_NullTask_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _sut.ToggleCompletedCommand.ExecuteAsync(null));
    }
}
