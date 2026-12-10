using DailyTaskTracker.Models;
using DailyTaskTracker.Services;
using DailyTaskTracker.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace DailyTaskTracker.Tests.Services;

public sealed class TaskServiceTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 3);
    private static readonly DateOnly Tomorrow = new(2026, 12, 4);

    private readonly InMemoryStorageService _storage = new();
    private readonly TaskService _sut;

    public TaskServiceTests()
    {
        _sut = Create(_storage);
    }

    public void Dispose() => _sut.Dispose();

    private static TaskService Create(IStorageService storage) =>
        new(storage, NullLogger<TaskService>.Instance);

    [Fact]
    public async Task AddTaskAsync_ValidTitle_ReturnsTrimmedPendingTaskAndPersistsIt()
    {
        var task = await _sut.AddTaskAsync("  Write report  ", Today);

        Assert.Equal("Write report", task.Title);
        Assert.Equal(Today, task.Date);
        Assert.False(task.IsCompleted);
        Assert.NotEqual(Guid.Empty, task.Id);
        Assert.Equal([task], _storage.Stored);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddTaskAsync_BlankTitle_ThrowsAndDoesNotSave(string? title)
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _sut.AddTaskAsync(title!, Today));

        Assert.Equal(0, _storage.SaveCount);
    }

    [Fact]
    public async Task AddTaskAsync_TitleTooLong_ThrowsAndDoesNotSave()
    {
        var title = new string('a', TaskService.MaxTitleLength + 1);

        await Assert.ThrowsAsync<ArgumentException>(() => _sut.AddTaskAsync(title, Today));

        Assert.Equal(0, _storage.SaveCount);
    }

    [Fact]
    public async Task GetTasksByDateAsync_ReturnsOnlyTasksForThatDate()
    {
        var todayTask = await _sut.AddTaskAsync("Today", Today);
        await _sut.AddTaskAsync("Tomorrow", Tomorrow);

        var result = await _sut.GetTasksByDateAsync(Today);

        Assert.Equal([todayTask], result);
    }

    [Fact]
    public async Task GetTasksByDateAsync_CalledRepeatedly_LoadsStorageOnce()
    {
        await _sut.GetTasksByDateAsync(Today);
        await _sut.GetTasksByDateAsync(Tomorrow);
        await _sut.AddTaskAsync("A", Today);

        Assert.Equal(1, _storage.LoadCount);
    }

    [Fact]
    public async Task DeleteTaskAsync_ExistingTask_RemovesItAndPersists()
    {
        var keep = await _sut.AddTaskAsync("Keep", Today);
        var remove = await _sut.AddTaskAsync("Remove", Today);

        var deleted = await _sut.DeleteTaskAsync(remove.Id);

        Assert.True(deleted);
        Assert.Equal([keep], _storage.Stored);
    }

    [Fact]
    public async Task DeleteTaskAsync_UnknownId_ReturnsFalseAndDoesNotSave()
    {
        var deleted = await _sut.DeleteTaskAsync(Guid.NewGuid());

        Assert.False(deleted);
        Assert.Equal(0, _storage.SaveCount);
    }

    [Fact]
    public async Task SetCompletedAsync_TogglesCompletionAndPersists()
    {
        var task = await _sut.AddTaskAsync("A", Today);

        Assert.True(await _sut.SetCompletedAsync(task.Id, true));
        Assert.True(Assert.Single(_storage.Stored).IsCompleted);

        Assert.True(await _sut.SetCompletedAsync(task.Id, false));
        Assert.False(Assert.Single(_storage.Stored).IsCompleted);
    }

    [Fact]
    public async Task SetCompletedAsync_UnknownId_ReturnsFalseAndDoesNotSave()
    {
        var updated = await _sut.SetCompletedAsync(Guid.NewGuid(), true);

        Assert.False(updated);
        Assert.Equal(0, _storage.SaveCount);
    }

    [Fact]
    public async Task SetCompletedAsync_AlreadyInRequestedState_ReturnsTrueWithoutSaving()
    {
        var task = await _sut.AddTaskAsync("A", Today);
        var savesBefore = _storage.SaveCount;

        var updated = await _sut.SetCompletedAsync(task.Id, false);

        Assert.True(updated);
        Assert.Equal(savesBefore, _storage.SaveCount);
    }

    [Fact]
    public async Task GetSummaryAsync_CountsTotalCompletedAndPendingForDateOnly()
    {
        var done = await _sut.AddTaskAsync("Done", Today);
        await _sut.AddTaskAsync("Pending 1", Today);
        await _sut.AddTaskAsync("Pending 2", Today);
        await _sut.AddTaskAsync("Other day", Tomorrow);
        await _sut.SetCompletedAsync(done.Id, true);

        var summary = await _sut.GetSummaryAsync(Today);

        Assert.Equal(3, summary.Total);
        Assert.Equal(1, summary.Completed);
        Assert.Equal(2, summary.Pending);
    }

    [Fact]
    public async Task GetSummaryAsync_NoTasks_ReturnsZeros()
    {
        var summary = await _sut.GetSummaryAsync(Today);

        Assert.Equal(new TaskSummary(0, 0), summary);
        Assert.Equal(0, summary.Pending);
    }

    [Fact]
    public async Task AddTaskAsync_SaveFails_ThrowsAndLeavesCacheUnchanged()
    {
        _storage.SaveFailure = new StorageException("disk full");

        await Assert.ThrowsAsync<StorageException>(() => _sut.AddTaskAsync("A", Today));

        Assert.Empty(await _sut.GetTasksByDateAsync(Today));
        _storage.SaveFailure = null;
        await _sut.AddTaskAsync("A", Today);
        Assert.Single(_storage.Stored);
    }

    [Fact]
    public async Task GetTasksByDateAsync_LoadFails_ThrowsAndRetriesOnNextCall()
    {
        _storage.LoadFailure = new StorageException("corrupt");

        await Assert.ThrowsAsync<StorageException>(() => _sut.GetTasksByDateAsync(Today));

        _storage.LoadFailure = null;
        Assert.Empty(await _sut.GetTasksByDateAsync(Today));
        Assert.Equal(2, _storage.LoadCount);
    }

    [Fact]
    public async Task AddTaskAsync_ConcurrentCalls_DoNotLoseUpdates()
    {
        _storage.SimulateLatency = true;

        await Task.WhenAll(Enumerable.Range(0, 20).Select(i => _sut.AddTaskAsync($"Task {i}", Today)));

        Assert.Equal(20, _storage.Stored.Count);
        Assert.Equal(20, _storage.Stored.Select(task => task.Id).Distinct().Count());
        Assert.Equal(20, (await _sut.GetTasksByDateAsync(Today)).Count);
    }
}
