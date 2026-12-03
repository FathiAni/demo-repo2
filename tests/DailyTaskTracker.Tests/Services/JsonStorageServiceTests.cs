using DailyTaskTracker.Models;
using DailyTaskTracker.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace DailyTaskTracker.Tests.Services;

public sealed class JsonStorageServiceTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "DailyTaskTrackerTests", Guid.NewGuid().ToString("N"));
    private readonly string _filePath;
    private readonly JsonStorageService _sut;

    public JsonStorageServiceTests()
    {
        _filePath = Path.Combine(_directory, "tasks.json");
        _sut = new JsonStorageService(_filePath, NullLogger<JsonStorageService>.Instance);
    }

    public void Dispose()
    {
        _sut.Dispose();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public async Task LoadAsync_FileMissing_ReturnsEmptyList()
    {
        var result = await _sut.LoadAsync();

        Assert.Empty(result);
    }

    [Fact]
    public async Task SaveAsync_ThenLoadAsync_RoundTripsTasks()
    {
        var tasks = new[]
        {
            new TaskItem(Guid.NewGuid(), "Write report", new DateOnly(2026, 12, 3), false),
            new TaskItem(Guid.NewGuid(), "Review code", new DateOnly(2026, 12, 4), true),
        };

        await _sut.SaveAsync(tasks);
        var result = await _sut.LoadAsync();

        Assert.Equal(tasks, result);
    }

    [Fact]
    public async Task SaveAsync_ExistingFile_OverwritesAndLeavesNoTempFile()
    {
        await _sut.SaveAsync([new TaskItem(Guid.NewGuid(), "Old", new DateOnly(2026, 12, 3), false)]);
        var latest = new TaskItem(Guid.NewGuid(), "New", new DateOnly(2026, 12, 3), false);

        await _sut.SaveAsync([latest]);

        Assert.Equal([latest], await _sut.LoadAsync());
        Assert.False(File.Exists(_filePath + ".tmp"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("null")]
    public async Task LoadAsync_InvalidJson_ThrowsStorageException(string content)
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(_filePath, content);

        await Assert.ThrowsAsync<StorageException>(() => _sut.LoadAsync());
    }

    [Theory]
    [InlineData("""[{"Id":"00000000-0000-0000-0000-000000000000","Title":"A","Date":"2026-12-03","IsCompleted":false}]""")]
    [InlineData("""[{"Id":"3f2504e0-4f89-11d3-9a0c-0305e82c3301","Title":"  ","Date":"2026-12-03","IsCompleted":false}]""")]
    [InlineData("""[{"Id":"3f2504e0-4f89-11d3-9a0c-0305e82c3301","Date":"2026-12-03","IsCompleted":false}]""")]
    [InlineData("[null]")]
    public async Task LoadAsync_EntryMissingIdOrTitle_ThrowsStorageException(string content)
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(_filePath, content);

        await Assert.ThrowsAsync<StorageException>(() => _sut.LoadAsync());
    }

    [Fact]
    public async Task LoadAsync_DuplicateIds_ThrowsWithoutExposingTaskTitle()
    {
        const string title = "Confidential title";
        var id = Guid.NewGuid();
        await _sut.SaveAsync(
        [
            new TaskItem(id, title, new DateOnly(2026, 12, 3), false),
            new TaskItem(id, title, new DateOnly(2026, 12, 3), true),
        ]);

        var ex = await Assert.ThrowsAsync<StorageException>(() => _sut.LoadAsync());

        Assert.DoesNotContain(title, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveAsync_TargetIsDirectory_ThrowsStorageExceptionAndCleansTempFile()
    {
        Directory.CreateDirectory(_filePath);

        await Assert.ThrowsAsync<StorageException>(
            () => _sut.SaveAsync([new TaskItem(Guid.NewGuid(), "A", new DateOnly(2026, 12, 3), false)]));

        Assert.False(File.Exists(_filePath + ".tmp"));
    }

    [Fact]
    public async Task LoadAsync_CanceledToken_ThrowsOperationCanceled()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _sut.LoadAsync(cts.Token));
    }
}
