# Copilot Instructions for OzzContextGen

## Project Overview

OzzContextGen is a .NET 10 developer utility that scans source code files and generates structured Markdown context documents for use with LLM chats. It has multiple frontends (WPF, MAUI, CLI) backed by a shared platform-agnostic core.

**The output is consumed by LLMs, not humans.** Human readability is not a goal. When touching `PackerEngine` or any output-formatting code, prefer token efficiency over visual formatting — no decorative separators, no padding, no unnecessary whitespace.

## Architecture

### Projects

| Project | Role |
|---|---|
| `OzzContextGen.Core` | Platform-agnostic business logic. No UI or platform dependencies. |
| `OzzContextGen.CLI` | Console frontend. References Core and i18n only. |
| `OzzContextGen.WPF` | WPF desktop frontend using MVVM. References Core and i18n. |
| `OzzContextGen.MAUI` | *(Planned)* .NET MAUI cross-platform frontend. Will mirror WPF's MVVM structure. |
| `OzzContextGen.i18n` | Shared localization (English + Turkish `.resx` files). |

### Core Types

| Type | Responsibility |
|---|---|
| `CodeCrawler` | Recursively scans a directory for files matching configured suffixes case-insensitively. Excludes `bin`, `obj`, `.git`, `.vs`, `packages`, `node_modules`, `Library`, `Temp`, etc. by default; accepts custom excluded folders. Suffixes are driven by `SourceLanguages.All.Keys` by default. Prioritizes project descriptors (`PrioritySuffixes`) and manifests (`PriorityFileNames`) before normal files. |
| `CtxDefaults` | Static class holding default fallback configurations (`ExcludedFolders`, `PrioritySuffixes`, `PriorityFileNames`), default system prompt, and curated sample system prompts. |
| `PackerEngine` | Produces a single Markdown document with fenced code blocks for fully packed text and relative-path headers. Resolves file types via `SourceLanguages.TryGet`; binary images are not scanned unless `ContextStateProfile.IncludeImages` is enabled, and included images are metadata-only. Generates an optional token-efficient plain indented project hierarchy based on `ContextStateProfile.Layout` (`FilesOnly`, `TreeOnly`, `TreeAndFiles`); `TreeOnly` annotates included binary files. Profile-aware overload uses `ContextStateProfile.SelectedSuffixes`. Planned: `TrimComments` and `TrimXmlDocs` flags for source trimming. |
| `SourceLanguage` | Immutable record describing one file type: `Suffix`, `IsBinary`, `MarkdownFence`, `LineComment`, `BlockCommentStart`, `BlockCommentEnd`, `XmlDocPrefix`. |
| `SourceLanguages` | Static registry of source and image file types, keyed by suffix (case-insensitive). Exposes `All` dictionary and `TryGet(suffix)`. |
| `StateService` | Loads/saves `.ctxgen` JSON profile files and computes `FileChangeSummary` diffs (`AnalyzeChangesAsync`; content-based via SHA-256 `FileHash`). |
| `ChangeAnalysis` | Result of `AnalyzeChangesAsync`: `Changes` list + `LatestSourceWriteAt` (newest file write time observed on disk). |
| `ContextStateProfile` | Root profile model (record, own file). Contains `TrackedFiles`, `SelectedSuffixes` (persisted suffix selection), `IncludeImages` (opts into scanning binary images; false by default), `ExcludedFolders` (custom folder exclusions), `Layout` (`PackLayout`), `LayoutHeader` (custom tree section header), `ProfileName`, `TargetSourcePath`, `LastPackedAt`, `LatestSourceWriteAt`, `RepoUrl`, `License`, `IsOpenSource`, `Description`, `SystemPrompt`. |
| `FileContextEntry` | Per-file metadata record: `RelativePath`, `LastWriteTime`, `FileHash` (SHA-256 hex, authoritative change detector), `FileSize`, `ContextNote`, `PackingMode` (lazy default based on file type and size). Binary files are effectively `MetadataOnly` even when `FullPack` is requested; `Excluded` remains available. |
| `FileChangeSummary` | Diff result per file: `AbsolutePath`, `ChangeType` (New / Modified / Unchanged / Deleted). Inherits `FileContextEntry` (and therefore `PackingMode`). |
| `EnumValueItem<T>` | Pairs an enum value with its localized display string; used for binding enum collections to UI controls. |
| `EnumExtensions` | Extension methods on `Enum`: `GetDisplayValue`, `GetAttribute<T>`, `GetValues<T>`, `GetOrderedValues<T>`, `GetDisplayOrder`. All are `this Enum` extensions. |
| `FileExtensions` | Extension methods on `int`/`long`: `ToFileSize()` — formats bytes to human-readable string (Bytes / KB / MB / GB). |

### Profile Files

Scan state is persisted as `.ctxgen` files (JSON). `StateService.LoadProfileAsync` / `SaveProfileAsync` handle serialization. `ContextStateProfile` lives in its own file (`Models/ContextStateProfile.cs`). The `SelectedSuffixes` property stores the user’s suffix selection per profile; an empty list means all registered suffixes are eligible, but binary images remain excluded unless `IncludeImages` is true. Explicit selections must include any image suffixes the profile should scan.

Binary images (`.png`, `.jpg`, `.jpeg`, `.ico`, `.gif`, `.bmp`, `.webp`, `.tif`, `.tiff`) are not scanned by default. When `IncludeImages` is enabled and their suffixes are selected, they are included as metadata only, with exclusions and context notes respected. SVG is text and uses an XML fence under normal packing rules. Binary content must never be inserted into the Markdown pack; image bytes are read by `StateService` for SHA-256 change tracking only when the image suffixes are included in scanning.

## Key Constraints

- **`OzzContextGen.Core` and `OzzContextGen.CLI` must stay platform-agnostic.** Never add WPF, MAUI, Windows-only APIs, or any UI framework reference to these projects.
- **New reusable logic goes into Core**, not into a frontend project.
- **Each frontend owns its own MVVM layer** (ViewModels, Commands, Views/Pages). Keep ViewModels thin — push logic down to Core.
- When adding a feature that applies to both WPF and the future MAUI project, implement it in Core and expose a clean API.

## Coding Conventions

- Prefer `record` types for immutable data/state models.
- Use `async/await` for all file I/O operations.
- Use `HashSet<string>` with `StringComparer.OrdinalIgnoreCase` for file path collections.
- Prefer short, concise type names.
- User-facing strings go into `OzzContextGen.i18n` (`LocalizedStrings.resx` for English, `LocalizedStrings.tr.resx` for Turkish). Access via the generated `LocalizedStrings` static class.

## WPF Frontend Notes

- Base ViewModel: `AbstractViewModel` (implements `INotifyPropertyChanged`).
- `RelayCommand` supports sync and async delegates with optional `CanExecute`.
- Shared styles: `Resources/Styles.xaml` — validation-aware TextBox/ComboBox styles, read-only styles, icon Button sizes.
- Icons: `BootstrapIcons.xaml` — Bootstrap Icons v1.13.1 (MIT) as `Geometry` resources for use in `Path` elements. Lives in `OzzWpf.Core` (from the `OzzMarkdown` submodule), not in `OzzContextGen.WPF`, so it can be reused by other WPF-based frontends.
- `BindingProxy` (`Helpers/BindingProxy.cs`): `Freezable` subclass that bridges bindings for elements outside the visual tree (e.g. `DataGridColumn.Header`). Declare as a `Window.Resources` entry with `Data="{Binding}"`.
- `AppVersion` (`OzzMarkdown.Core/Models/AppVersion.cs`): Static class in `OzzMarkdown.Core` (namespace `OzzMarkdown.Core.Models`); exposes `Version`, `FullVersion`, `Product`, `Copyright`, `Description` read from assembly metadata. Uses `Assembly.GetEntryAssembly()` (falling back to `Assembly.GetExecutingAssembly()`) so the reported version is the running application's (e.g. `OzzContextGen.WPF`), not `OzzMarkdown.Core`'s own assembly.
- `AppSettings` (`Models/AppSettings.cs`): Singleton (thread-safe lazy init); persists `UiCulture`, `MainWindowPosition`, and `RecentFiles` as JSON to `%AppData%/OzzContextGen/wpfsettings.json`. Call `GetAppSettings()` to read, `Save()` to write.
- `WindowPosition` (`OzzWpf.Core/Models/WindowPosition.cs`): Holds window geometry (`Top`, `Left`, `Width`, `Height`). `GetWindowPositions(window)` captures current state; `SetWindowPositions(window)` restores it with virtual-screen boundary clamping. Namespace: `OzzWpf.Core.Models`.

### WPF Command-Line Startup

`App.xaml.cs` passes the first argument as the profile path and remaining arguments to `MainWindow`. The profile must be an existing `.ctxgen` file; with no output option it is only opened. `-output <path>`, `-o <path>`, and `--output <path>` generate Markdown and update the profile. The output directory must exist and the output path must differ from the profile. The following options require an output path and can be combined in any order after the profile:

- `--if-newer` / `-d`: pack if output is missing, a selected source file has `New` status, or a selected source file is strictly newer than the output. New files count even when their timestamps are older; selected metadata-only files and enabled images count, excluded files do not. Otherwise the output and profile remain unchanged. `PackerEngine.NeedsPacking` compares timestamps; profile-setting changes and content changes preserving timestamps are not independent triggers.
- `--remove-deleted`: remove `Deleted` entries before packing; any removal forces packing even with `--if-newer`, and the cleaned profile is saved with the pack. An empty pack is allowed when removal leaves no selected files. Without this flag, deletions alone do not trigger packing.
- `--exit-after-pack`: suppress preview and close after a successful pack or an up-to-date skip. Errors leave the window open; this is not silent/headless operation.

`MainWindow` awaits profile loading and analysis before making the decision; `MainViewModel.PackContextAsync` writes the output then saves the profile. WPF startup options are separate from the console CLI's `--source`, `--output`, `--config`, and `--nohistory` parameters.

### WPF Views & ViewModels

| View | ViewModel | Purpose |
|---|---|---|
| *(MainWindow.xaml)* | `MainViewModel` | Main application window. Hosts the file DataGrid with combined path, packing mode, and change status filters, which reset when a profile is opened, and all primary commands. |
| `BulkPackingModeEdit` | `BulkPackingModeEditVM` | Dialog that applies a single `PackingMode` to all currently-filtered `FileChangeViewModel` items. `BulkEditPackingModeCommand` is enabled when at least one filter is active and at least one filtered file exists. |
| `ExcludedFoldersEdit` | `ExcludedFoldersEditVM` | Dialog for editing the per-profile excluded folder list. |
| `MarkdownView` | *(no dedicated VM)* | Preview window that renders the generated Markdown pack via `MarkdownViewer` (WebView2 wrapper from `OzzWpf.Core`). |

All dialogs use the `RequestClose` / `DialogResult` event pattern: the ViewModel fires `RequestClose`, the code-behind sets `DialogResult` and calls `Close()`.

## MAUI Frontend Notes (Planned)

- Must mirror WPF's MVVM structure so ViewModels can eventually be shared or easily ported.
- Do not use WPF-specific types (`PresentationCore`, etc.) anywhere that MAUI will also reference.
