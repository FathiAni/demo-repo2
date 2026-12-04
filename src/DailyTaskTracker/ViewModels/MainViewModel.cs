using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DailyTaskTracker.Models;
using DailyTaskTracker.Services;

namespace DailyTaskTracker.ViewModels;

/// <summary>
/// State and commands for the main window. Contains no business rules;
/// those live in <see cref="ITaskService"/>.
/// </summary>
/// <remarks>
/// <see cref="TaskItem"/> is an immutable record with no change notification. The view must bind
/// its completion checkbox one-way and use <c>ToggleCompletedCommand</c>, which replaces the item
/// in <see cref="Tasks"/> with an updated copy.
/// </remarks>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly ITaskService _taskService;
    private CancellationTokenSource? _loadCts;
    private Task? _pendingDateChangeLoad;

    // DatePicker.SelectedDate is nullable because the user can clear it.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddTaskCommand))]
    private DateTime? _selectedDate;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddTaskCommand))]
    private string _newTaskTitle = string.Empty;

    [ObservableProperty]
    private TaskSummary _summary = new(0, 0);

    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>Initializes the view model.</summary>
    /// <param name="taskService">The business-layer service.</param>
    /// <param name="timeProvider">Source of the current date, injectable for tests.</param>
    public MainViewModel(ITaskService taskService, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(taskService);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _taskService = taskService;
        _selectedDate = timeProvider.GetLocalNow().DateTime.Date;
    }

    /// <summary>Tasks for <see cref="SelectedDate"/>.</summary>
    public ObservableCollection<TaskItem> Tasks { get; } = [];

    /// <summary>
    /// Awaits the load, if any, started by the most recent <see cref="SelectedDate"/> change.
    /// This is a test seam for the fire-and-forget reload below; production code does not need it.
    /// </summary>
    internal Task WaitForDateChangeLoadAsync() => _pendingDateChangeLoad ?? Task.CompletedTask;

    // SelectedDate changes are not driven by a user command, so there is no command to await here.
    // The started task is kept only so tests can await it deterministically.
    partial void OnSelectedDateChanged(DateTime? oldValue, DateTime? newValue) =>
        _pendingDateChangeLoad = LoadCommand.ExecuteAsync(null);

    /// <summary>Loads tasks and the summary for <see cref="SelectedDate"/>. Cancels any load already in progress.</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        var cts = new CancellationTokenSource();
        var previous = Interlocked.Exchange(ref _loadCts, cts);
        previous?.Cancel();
        previous?.Dispose();

        if (SelectedDate is null)
        {
            ErrorMessage = null;
            Tasks.Clear();
            Summary = new TaskSummary(0, 0);
            return;
        }

        var day = DateOnly.FromDateTime(SelectedDate.Value);
        try
        {
            var cancellationToken = cts.Token;
            var tasks = await _taskService.GetTasksByDateAsync(day, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            ErrorMessage = null;
            Tasks.Clear();
            foreach (var task in tasks)
            {
                Tasks.Add(task);
            }

            // Computed from the tasks just loaded, not a second service call, so the count can't
            // disagree with what is shown if the data changes between two calls.
            Summary = new TaskSummary(tasks.Count, tasks.Count(task => task.IsCompleted));
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer load for a different date; nothing to show here.
        }
        catch (StorageException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    /// <summary>Adds a task using <see cref="NewTaskTitle"/> for <see cref="SelectedDate"/>.</summary>
    [RelayCommand(CanExecute = nameof(CanAddTask))]
    private async Task AddTaskAsync()
    {
        if (SelectedDate is null)
        {
            return;
        }

        try
        {
            ErrorMessage = null;
            var submittedTitle = NewTaskTitle;
            await _taskService.AddTaskAsync(submittedTitle, DateOnly.FromDateTime(SelectedDate.Value));
            if (NewTaskTitle == submittedTitle)
            {
                NewTaskTitle = string.Empty;
            }
            await LoadAsync();
        }
        catch (ArgumentException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (StorageException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private bool CanAddTask() => SelectedDate is not null && !string.IsNullOrWhiteSpace(NewTaskTitle);

    /// <summary>Deletes the given task and reloads.</summary>
    [RelayCommand]
    private async Task DeleteTaskAsync(TaskItem task)
    {
        ArgumentNullException.ThrowIfNull(task);
        try
        {
            ErrorMessage = null;
            if (await _taskService.DeleteTaskAsync(task.Id))
            {
                await LoadAsync();
            }
        }
        catch (StorageException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    /// <summary>Toggles the given task between completed and pending, then reloads.</summary>
    [RelayCommand]
    private async Task ToggleCompletedAsync(TaskItem task)
    {
        ArgumentNullException.ThrowIfNull(task);
        ErrorMessage = null;
        string? toggleError = null;
        try
        {
            await _taskService.SetCompletedAsync(task.Id, !task.IsCompleted);
        }
        catch (StorageException ex)
        {
            toggleError = ex.Message;
        }

        // Always reload so the checkbox reflects the true, persisted state even when the save
        // failed - WPF still flips the checkbox's own visual state on click regardless of the
        // command's outcome. LoadAsync clears ErrorMessage on a successful read, so restore the
        // toggle's own message afterward if it failed, since that's what the user needs to see.
        await LoadAsync();
        if (toggleError is not null)
        {
            ErrorMessage = toggleError;
        }
    }
}
