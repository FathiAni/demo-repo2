using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DailyTaskTracker.Models;
using DailyTaskTracker.Services;

namespace DailyTaskTracker.ViewModels;

/// <summary>
/// State and commands for the main window. Contains no business rules;
/// those live in <see cref="ITaskService"/>. Command bodies are implemented in Step 5.
/// </summary>
/// <remarks>
/// <see cref="TaskItem"/> is an immutable record with no change notification. The view must bind
/// its completion checkbox one-way and use <c>ToggleCompletedCommand</c>, which replaces the item
/// in <see cref="Tasks"/> with an updated copy.
/// </remarks>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly ITaskService _taskService;

#pragma warning disable CA1822 // Command stubs become instance members using _taskService in Step 5.
    // DatePicker.SelectedDate is nullable because the user can clear it.
    [ObservableProperty]
    private DateTime? _selectedDate;

    [ObservableProperty]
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
        _taskService = taskService;
        _selectedDate = timeProvider.GetLocalNow().DateTime.Date;
    }

    /// <summary>Tasks for <see cref="SelectedDate"/>.</summary>
    public ObservableCollection<TaskItem> Tasks { get; } = new();

    /// <summary>Loads tasks and summary for the selected date.</summary>
    [RelayCommand]
    private Task LoadAsync() => NotImplementedAsync();

    /// <summary>Adds a task using <see cref="NewTaskTitle"/>.</summary>
    [RelayCommand]
    private Task AddTaskAsync() => NotImplementedAsync();

    /// <summary>Deletes the given task.</summary>
    [RelayCommand]
    private Task DeleteTaskAsync(TaskItem task) => NotImplementedAsync();

    /// <summary>Toggles the given task between completed and pending.</summary>
    [RelayCommand]
    private Task ToggleCompletedAsync(TaskItem task) => NotImplementedAsync();

    // Returns a faulted task so the failure flows through the command's async error path.
    private static Task NotImplementedAsync() => Task.FromException(new NotImplementedException());
}
