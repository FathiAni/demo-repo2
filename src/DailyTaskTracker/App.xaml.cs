using System.Windows;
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

        var services = new ServiceCollection();
        ConfigureServices(services);
        _services = services.BuildServiceProvider();

        _services.GetRequiredService<MainWindow>().Show();
    }

    /// <inheritdoc />
    protected override void OnExit(ExitEventArgs e)
    {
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
}
