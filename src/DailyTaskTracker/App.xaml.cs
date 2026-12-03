using System.Windows;
using System.Windows.Threading;
using DailyTaskTracker.Services;
using DailyTaskTracker.ViewModels;
using DailyTaskTracker.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DailyTaskTracker;

/// <summary>
/// Application entry point and composition root. This is the only place that knows the
/// concrete types behind <see cref="IStorageService"/> and <see cref="ITaskService"/>.
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _services;

    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        var services = new ServiceCollection();
        ConfigureServices(services);
        _services = services.BuildServiceProvider();

        _services.GetRequiredService<MainWindow>().Show();
    }

    /// <inheritdoc />
    protected override void OnExit(ExitEventArgs e)
    {
        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;

        // Disposes the singleton IStorageService/ITaskService, which releases their locks.
        _services?.Dispose();
        base.OnExit(e);
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        // Writes to the Visual Studio/dotnet debug output only; no file or network sink, so
        // this carries no telemetry or PHI/PII risk. Task titles are never logged (see the
        // service implementations).
        services.AddLogging(builder => builder.AddDebug());

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IStorageService>(provider =>
            new JsonStorageService(JsonStorageService.DefaultFilePath, provider.GetRequiredService<ILogger<JsonStorageService>>()));
        services.AddSingleton<ITaskService, TaskService>();

        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
    }

    // Catches exceptions that escape to the UI thread (e.g. from an async void event handler)
    // so the user sees a clear message and the failure is logged, instead of a raw crash dialog
    // or, worse, a silently closing app.
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var logger = _services?.GetService<ILogger<App>>();
        if (logger is not null)
        {
            LogUnhandledUiException(logger, e.Exception);
        }

        MessageBox.Show(
            "Daily Task Tracker ran into an unexpected problem and needs to close. No task data was lost unless a save was in progress.",
            "Daily Task Tracker",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
        Shutdown(-1);
    }

    // MainViewModel starts a reload when SelectedDate changes without awaiting it (a property-
    // changed hook cannot be async). An unexpected failure there would otherwise be a silent,
    // unobserved task exception; this at least logs it so it is not lost entirely.
    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        var logger = _services?.GetService<ILogger<App>>();
        if (logger is not null)
        {
            LogUnobservedTaskException(logger, e.Exception);
        }

        e.SetObserved();
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled UI exception.")]
    private static partial void LogUnhandledUiException(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unobserved task exception.")]
    private static partial void LogUnobservedTaskException(ILogger logger, Exception ex);
}
