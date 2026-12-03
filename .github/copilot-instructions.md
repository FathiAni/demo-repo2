# Project Overview

This is a WPF application developed for learning GitHub Copilot.

# Technology

- .NET 8
- WPF
- XAML
- C#
- Local JSON storage

# Requirements

Users can:

- Select a date
- Add tasks
- Delete tasks
- View tasks for a selected date
- Mark tasks completed
- Mark tasks pending (not completed)
- See total, completed and pending counts for the selected date

# Architecture

- MVVM with dependency injection (Microsoft.Extensions.DependencyInjection, CommunityToolkit.Mvvm).
- Layers: Views/ViewModels (WPF) -> `ITaskService`/`TaskService` (business rules) -> `IStorageService`/`JsonStorageService` (data) -> `tasks.json` under `%LocalAppData%\DailyTaskTracker`.
- Code lives in `src/DailyTaskTracker`; tests in `tests/DailyTaskTracker.Tests` (xUnit, hand-written fakes, no mocking library).
- `TaskItem` is an immutable record. Replace items instead of mutating them; bind completion checkboxes one-way and use commands.
- ViewModels contain no business rules. Surface failures through `ErrorMessage`; never swallow exceptions.
- Never put task titles in logs, exceptions or telemetry.

# Coding Standards

- Use meaningful variable names
- Add XML comments for public methods
- Keep methods under 30 lines
- Use async methods where appropriate
- Generate clean and maintainable code

# Testing

Generate unit tests when business logic is added.