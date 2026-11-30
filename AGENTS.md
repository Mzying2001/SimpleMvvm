# SimpleMvvm

## Project Overview

SimpleMvvm is a lightweight MVVM class library for WPF applications. The `Mzying2001.SimpleMvvm` NuGet package provides property change notifications, ViewModel helpers, commands, messaging, and a simple IoC container.

## Project Structure

- `SimpleMvvm/` contains the library, including `NotificationObject` and `ViewModelBase`.
  - `Command/` contains synchronous and asynchronous commands.
  - `Ioc/` contains the IoC container.
  - `Messaging/` handles token-based messaging and weak subscriptions.
- `SimpleMvvm.Tests/` contains MSTest tests.

## Build and Test

On Windows, run from the repository root with a .NET SDK that supports `.slnx`.

```powershell
dotnet build SimpleMvvm.slnx
dotnet test SimpleMvvm.slnx --no-build
```

Tests run on .NET Framework 4.6.2 against the library's `net45` build.

## Development Guidelines

- Update XML documentation when changing public APIs.
- Check that new APIs and dependencies work across the library's target frameworks. Preserve public API behavior unless the task calls for a change.

## Git Commit Conventions

- Use Conventional Commits: `<type>(<scope>): <summary>`, with concise English summaries.
- Optional scope: affected project, area, class, or file.
- For non-trivial changes, explain why and how in the body.
- When committing, separate production code and test-related changes.
