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
public sealed partial class MainViewModel : ObservableObject
{
    private readonly ITaskService _taskService;

    [ObservableProperty]
    private DateTime _selectedDate = DateTime.Today;

    [ObservableProperty]
    private string _newTaskTitle = string.Empty;

    [ObservableProperty]
    private TaskSummary _summary = new(0, 0, 0);

    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>Initializes the view model.</summary>
    /// <param name="taskService">The business-layer service.</param>
    public MainViewModel(ITaskService taskService)
    {
        _taskService = taskService;
    }

    /// <summary>Tasks for <see cref="SelectedDate"/>.</summary>
    public ObservableCollection<TaskItem> Tasks { get; } = new();

    /// <summary>Loads tasks and summary for the selected date.</summary>
    [RelayCommand]
    private Task LoadAsync() => throw new NotImplementedException();

    /// <summary>Adds a task using <see cref="NewTaskTitle"/>.</summary>
    [RelayCommand]
    private Task AddTaskAsync() => throw new NotImplementedException();

    /// <summary>Deletes the given task.</summary>
    [RelayCommand]
    private Task DeleteTaskAsync(TaskItem task) => throw new NotImplementedException();

    /// <summary>Toggles the given task between completed and pending.</summary>
    [RelayCommand]
    private Task ToggleCompletedAsync(TaskItem task) => throw new NotImplementedException();
}
