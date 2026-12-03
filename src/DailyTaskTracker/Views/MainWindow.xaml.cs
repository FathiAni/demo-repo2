using System.Windows;
using DailyTaskTracker.ViewModels;

namespace DailyTaskTracker.Views;

/// <summary>The main window of the application.</summary>
public partial class MainWindow : Window
{
    /// <summary>Initializes the window and sets its view model as the data context.</summary>
    /// <param name="viewModel">The view model, resolved through dependency injection.</param>
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += OnLoaded;
    }

    // Kicks off the initial load once the window is ready; the view model does not load
    // itself in its constructor so that construction has no side effects.
    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel viewModel)
        {
            await viewModel.LoadCommand.ExecuteAsync(null);
        }
    }
}
