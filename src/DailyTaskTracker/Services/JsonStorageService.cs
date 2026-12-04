using System.IO;
using System.Text.Json;
using DailyTaskTracker.Models;
using Microsoft.Extensions.Logging;

namespace DailyTaskTracker.Services;

/// <summary>Stores the task list as a JSON array in a single file.</summary>
public sealed partial class JsonStorageService : IStorageService, IDisposable
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    private readonly string _filePath;
    private readonly ILogger<JsonStorageService> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Initializes the service.</summary>
    /// <param name="filePath">Full path of the JSON file.</param>
    /// <param name="logger">Logger. Only counts and error types are logged, never task content.</param>
    public JsonStorageService(string filePath, ILogger<JsonStorageService> logger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(logger);
        _filePath = filePath;
        _logger = logger;
    }

    /// <summary>Gets the default per-user location of <c>tasks.json</c>.</summary>
    public static string DefaultFilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DailyTaskTracker",
        "tasks.json");

    /// <inheritdoc />
    public async Task<IReadOnlyList<TaskItem>> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(_filePath))
            {
                return [];
            }

            List<TaskItem>? tasks;
            await using (var stream = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true))
            {
                tasks = await JsonSerializer.DeserializeAsync<List<TaskItem>>(stream, SerializerOptions, cancellationToken);
            }

            var validTasks = Validate(tasks);
            LogLoaded(validTasks.Count);
            return validTasks.AsReadOnly();
        }
        catch (StorageException ex)
        {
            LogValidationFailed(ex.Message);
            throw;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            LogReadFailed(ex, ex.GetType().Name);
            throw new StorageException("Task data could not be read. The file may be missing permissions or corrupt.", ex);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task SaveAsync(IReadOnlyList<TaskItem> tasks, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tasks);

        await _gate.WaitAsync(cancellationToken);
        var tempPath = _filePath + ".tmp";
        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(_filePath));
            if (string.IsNullOrEmpty(directory))
            {
                throw new StorageException($"Task data path '{_filePath}' has no containing directory.");
            }

            Directory.CreateDirectory(directory);

            await using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true))
            {
                await JsonSerializer.SerializeAsync(stream, tasks, SerializerOptions, cancellationToken);
            }

            // Replacing a fully written temp file means a failed save never leaves a half-written tasks file.
            File.Move(tempPath, _filePath, overwrite: true);
            LogSaved(tasks.Count);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogWriteFailed(ex, ex.GetType().Name);
            throw new StorageException("Task data could not be written.", ex);
        }
        finally
        {
            TryDelete(tempPath);
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public void Dispose() => _gate.Dispose();

    [LoggerMessage(Level = LogLevel.Debug, Message = "Loaded {TaskCount} tasks.")]
    private partial void LogLoaded(int taskCount);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Saved {TaskCount} tasks.")]
    private partial void LogSaved(int taskCount);

    [LoggerMessage(Level = LogLevel.Error, Message = "Task data could not be read ({ErrorType}).")]
    private partial void LogReadFailed(Exception ex, string errorType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Task data could not be written ({ErrorType}).")]
    private partial void LogWriteFailed(Exception ex, string errorType);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Could not delete temporary file '{Path}' ({ErrorType}).")]
    private partial void LogTempFileDeleteFailed(string path, string errorType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Task data failed validation: {Reason}")]
    private partial void LogValidationFailed(string reason);

    private static List<TaskItem> Validate(List<TaskItem>? tasks)
    {
        if (tasks is null)
        {
            throw new StorageException("The task file does not contain a valid task list. It may have been edited outside the app.");
        }

        var seen = new HashSet<Guid>();
        for (var i = 0; i < tasks.Count; i++)
        {
            var task = tasks[i];
            if (task is null || task.Id == Guid.Empty || string.IsNullOrWhiteSpace(task.Title))
            {
                throw new StorageException($"Entry {i} in the task file is missing an id or title. The file may have been edited outside the app.");
            }

            if (!seen.Add(task.Id))
            {
                throw new StorageException($"Entry {i} in the task file has a duplicate id. The file may have been edited outside the app.");
            }
        }

        return tasks;
    }

    private void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort cleanup of the temp file; the original error, if any, is already being reported.
            if (_logger.IsEnabled(LogLevel.Debug))
            {
                var errorType = ex.GetType().Name;
                LogTempFileDeleteFailed(path, errorType);
            }
        }
    }
}
