# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build & Run

```bash
# Build
dotnet build src/ClaudeGui/ClaudeGui.csproj

# Run
dotnet run --project src/ClaudeGui/ClaudeGui.csproj

# Release build
dotnet build src/ClaudeGui/ClaudeGui.csproj -c Release
```

There are no tests in this project.

## Architecture

ClaudeGUI is an Avalonia 11 (.NET 9) desktop application that provides a GUI wrapper around the Claude CLI. It uses MVVM with CommunityToolkit.Mvvm and Microsoft.Extensions.DependencyInjection.

### Key Patterns

- **MVVM**: ViewModels use `[ObservableProperty]` and `[RelayCommand]` source generators from CommunityToolkit.Mvvm. All ViewModels extend `ViewModelBase` (which extends `ObservableObject`).
- **DI Registration**: Services are singletons, ViewModels are transient. All registered in `Services/ServiceCollectionExtensions.cs`. Global access via static `App.Services`.
- **View Resolution**: `ViewLocator.cs` maps ViewModels to Views by naming convention (e.g., `ChatViewModel` → `ChatView`).
- **UI Thread Marshalling**: Use `Avalonia.Threading.Dispatcher.UIThread` when updating UI-bound properties from background tasks.
- **Event-Driven Updates**: Services raise events (e.g., `WorkspaceSaved`, `SessionSaved`); ViewModels subscribe and reload reactively.

### Claude CLI Integration

The app communicates with the Claude CLI as a subprocess using `--output-format stream-json --input-format stream-json`. `ClaudeProcessService` manages process lifecycle, streaming stdout as `ClaudeStreamEvent` objects via `IAsyncEnumerable`, and writing JSON responses to stdin for bidirectional communication (AskUserQuestion responses, tool permissions).

Two modes:
- **Streaming** (`SendPromptAsync`): Multi-turn with session resume support (`--resume` / `--continue`)
- **One-shot** (`SendOneShotPromptAsync`): Single-turn prompts (used for AI title generation)

### Data Persistence

All data stored as JSON files in `%APPDATA%/ClaudeGui/`:
- `settings.json` — App settings (model, CLI path, permissions, etc.)
- `sessions/{id}.json` — Chat sessions with full message history
- `workspaces/{id}.json` — Workspace definitions with Git info

### Service Responsibilities

| Service | Role |
|---------|------|
| `ClaudeProcessService` | Claude CLI process lifecycle, streaming I/O, stdin responses |
| `SessionService` | CRUD for chat sessions |
| `WorkspaceService` | Workspace and Git worktree management |
| `SettingsService` | App settings load/save |
| `GitService` | Git CLI wrapper (branches, worktrees) |

### Key ViewModels

- `MainWindowViewModel` — App shell, page switching, startup checks
- `ChatViewModel` — Chat flow, stream event processing, worktree selection, task/question handling
- `ChatMessageViewModel` — Message display, markdown rendering, AskUserQuestion UI, task display
- `WorkspaceListViewModel` — Workspace/session tree with archive/delete/move operations

### Workspace Hierarchy

Workspaces support parent-child relationships for Git worktrees: Root Workspace → Worktree Workspaces → Sessions. `WorkspaceType` enum: `Normal`, `GitWorktree`, `CopyWorktree`.

## Conventions

- XAML files use `.axaml` extension (Avalonia convention)
- Korean language is the default UI language (`Language` setting defaults to `"ko"`)
- The app gracefully shuts down running Claude CLI processes on exit (`App.axaml.cs` shutdown handler)
