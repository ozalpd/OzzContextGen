# AGENTS.md — OzzContextGen

This file provides guidance for AI coding agents (OpenAI Codex, Claude, etc.) working on this repository.

## What This Project Does

OzzContextGen scans source code files in a local directory or repository and generates a single structured Markdown document (context pack) for use in LLM chat sessions. It supports multiple frontends (WPF desktop, .NET MAUI, CLI) backed by a shared platform-agnostic core library.

**The generated output is consumed by LLMs, not humans.** Human readability is not a goal. When working on `PackerEngine` or any output-formatting code, optimise for token efficiency and LLM parseability — not visual prettiness. Concreteness over whitespace, no decorative separators, no padding.

## Repository Layout

```
Source/
├── OzzContextGen.Core/        # Platform-agnostic: scanning, packing, state
│   ├── CodeCrawler.cs             # Recursive file scanner (case-insensitive suffixes driven by SourceLanguages)
│   ├── CtxDefaults.cs             # Centralized default configurations, exclusions, and sample system prompts
│   ├── PackerEngine.cs            # Markdown generator; resolves file type via SourceLanguages.TryGet and never packs binary content
│   ├── StateService.cs            # .ctxgen profile load/save + file-change diff
│   ├── TokenEstimator.cs          # Heuristic LLM token estimator
│   ├── Helpers/
│   │   ├── EnumExtensions.cs          # Extension methods on Enum: GetDisplayValue, GetAttribute<T>, GetValues<T>, GetOrderedValues<T>, GetDisplayOrder; includes EnumValueItem<T>
│   │   └── FileExtensions.cs          # ToFileSize extension on int/long (Bytes / KB / MB / GB)
│   └── Models/
│       ├── ChangeAnalysis.cs          # AnalyzeChangesAsync result: List<FileChangeSummary> + LatestSourceWriteAt
│       ├── ContextStateProfile.cs     # Root profile record; includes TrackedFiles, ExcludedFolders, IncludeImages, LatestSourceWriteAt, metadata & prompts
│       ├── Enums.cs                   # ChangeType (New/Modified/Unchanged/Deleted) + PackingMode (Excluded/MetadataOnly/FullPack) + PackLayout (FilesOnly/TreeOnly/TreeAndFiles)
│       ├── FileChangeSummary.cs       # Diff result record; inherits FileContextEntry; adds AbsolutePath and ChangeType
│       ├── FileContextEntry.cs        # Per-file metadata and PackingMode; binary files are always effectively MetadataOnly or Excluded
│       ├── SourceLanguage.cs          # Record: Suffix, IsBinary, MarkdownFence, comment delimiters, XmlDocPrefix
│       ├── SourceLanguages.cs         # Case-insensitive suffix registry of source and image file types
│       └── TokenEstimate.cs           # Heuristic token breakdown record (Ascii, Extended Latin, CJK, Other)
├── OzzContextGen.CLI/         # Console frontend (-s, -o, -c, -n flags)
├── OzzContextGen.WPF/         # WPF MVVM frontend
│   ├── MainWindow.xaml                # Primary application window
│   ├── Commands/
│   │   └── RelayCommand.cs            # Sync/async ICommand with optional CanExecute
│   ├── Converters/                    # FileSizeToColor, PackingModeToColor
│   ├── Helpers/
│   │   └── BindingProxy.cs            # Freezable bridge for bindings outside the visual tree (e.g. DataGridColumn.Header)
│   ├── Models/
│   │   ├── AppSettings.cs             # Singleton; persists UiCulture, MainWindowPosition, RecentFiles to %AppData%/OzzContextGen/wpfsettings.json
│   │   └── ReleaseSource.cs           # GitHub release info provider for update checks
│   ├── Resources/                     # Styles.xaml, Converters.xaml
│   ├── ViewModels/                    # BulkPackingModeEditVM, ExcludedFoldersEditVM, FileChangeViewModel, MainViewModel (inherits AbstractViewModel from OzzWpf.Core)
│   └── Views/
│       ├── BulkPackingModeEdit.xaml   # Bulk packing mode editor dialog (applies a single PackingMode to all currently-filtered files)
│       ├── ExcludedFoldersEdit.xaml   # Profile folder exclusions editor dialog
│       └── MarkdownView.xaml          # Markdown pack preview window (hosts MarkdownViewer from OzzWpf.Core)
├── OzzMarkdown/               # Git submodule — github.com/ozalpd/OzzMarkdown
│   ├── OzzMarkdown.Core/          # Markdown-to-HTML rendering library (Markdig-based)
│   │   ├── MarkdownHtmlRenderer.cs    # Renders markdown to a temp HTML file, returns virtual URL; handles WebView2 2MB NavigateToString limit
│   │   ├── MarkdownTheme.cs           # Theme model (CSS string)
│   │   ├── MarkdownThemeProvider.cs   # Provides built-in themes by name
│   │   └── Models/                    # AbstractAppSettings, AppVersion, GitHubRelease, etc.
│   └── OzzWpf.Core/               # Shared WPF assets reused across frontends
│       ├── Controls/                  # MarkdownViewer.xaml (WebView2 wrapper)
│       ├── Converters/                # FileNameConverter
│       ├── Dialogs/                   # AboutDialog.xaml
│       ├── Models/                    # WindowPosition (virtual-screen boundary clamping)
│       ├── Resources/                 # BootstrapIcons.xaml, Styles.xaml
│       └── ViewModels/                # AbstractViewModel (INotifyPropertyChanged base)
├── OzzContextGen.MAUI/        # .NET MAUI frontend (planned — does not exist yet)
└── OzzContextGen.i18n/        # Shared .resx localization (en + tr)
```

## Hard Rules

1. **Never add UI or platform-specific dependencies to `OzzContextGen.Core` or `OzzContextGen.CLI`.**  
   These projects must compile and run on any platform that supports .NET 10.

2. **Business logic belongs in Core.**  
   If a feature is useful to both GUI and CLI, implement it in `OzzContextGen.Core` and call it from the frontend.

3. **Each frontend is responsible for its own MVVM layer.**  
   ViewModels call Core APIs; they do not contain file I/O or domain logic themselves.

4. **Localized strings go into `OzzContextGen.i18n`.**  
   Add keys to both `LocalizedStrings.resx` (English) and `LocalizedStrings.tr.resx` (Turkish).

5. **Use `record` types for all new domain models.**

6. **All file I/O must be async.**  
   Use `File.ReadAllTextAsync`, `File.WriteAllTextAsync`, etc.

## Implemented Features

- Recursive file scanning with case-insensitive configurable suffixes and excluded folder list (`CodeCrawler`)
- `SourceLanguage` record + `SourceLanguages` static registry map suffixes to `IsBinary`, Markdown fences, comment delimiters, and `XmlDocPrefix`
- Single Markdown output with per-file fenced code blocks for fully packed text; fence language resolved dynamically via `SourceLanguages.TryGet` (`PackerEngine`)
- Binary images (`.png`, `.jpg`, `.jpeg`, `.ico`, `.gif`, `.bmp`, `.webp`, `.tif`, `.tiff`) are not scanned by default. `ContextStateProfile.IncludeImages` opts into scanning them; selected images are always metadata-only, even when `FullPack` is requested. `TreeOnly` annotates included binary entries. SVG is text and uses an XML fence under normal packing rules. Binary bytes are read for SHA-256 change tracking only when image scanning is enabled.
- Profile-aware `PackerEngine` overload — uses `ContextStateProfile.SelectedSuffixes` (falls back to registered text suffixes plus images when `IncludeImages` is enabled); profiles with explicit selections also need matching image suffixes selected
- `.ctxgen` JSON profile files persist `SelectedSuffixes` and `IncludeImages` between sessions (`StateService`, `ContextStateProfile`)
- File-change diff analysis: New / Modified / Unchanged / Deleted (`StateService.AnalyzeChangesAsync`); content-based via SHA-256 `FileHash` (size + timestamp are only a fast path); `LatestSourceWriteAt` on the profile records the newest file write time observed, for comparison with `LastPackedAt`; per-file state stored as `FileContextEntry` (includes `ContextNote` for optional per-file annotations)
- WPF MVVM GUI: browse source, open/save profile, analyze changes, pack context; round-trips `ProfileName`, `SelectedSuffixes`, and `IncludeImages` on save
- DataGrid filtering combines case-insensitive `RelativePath` substring search with optional packing mode and change status criteria; `FilteredFiles` updates when packing modes change, and all filters reset when a profile is opened
- Bulk packing mode editor (`BulkPackingModeEdit` dialog + `BulkPackingModeEditVM`): applies a chosen `PackingMode` to all currently-filtered files at once; command is only enabled when at least one criterion is active and produces a result
- Per-profile folder exclusions with dialog editor (`ExcludedFoldersEdit`) and fallback defaults (`CtxDefaults`)
- Profile metadata & system prompts: `RepoUrl`, `License`, `IsOpenSource`, `Description`, and `SystemPrompt` support with sample prompt presets
- Dedicated tabbed detail view in WPF separating LLM prompt/description editing from per-file details
- CLI: `--source`, `--output`, `--config`, `--nohistory` parameters

## WPF Command-Line Startup

`App.xaml.cs` passes the first argument as the profile path and the remaining options to `MainWindow`. The profile must be an existing `.ctxgen` file. Opening a profile without an output option does not pack. `-output <path>`, `-o <path>`, and `--output <path>` generate Markdown and update the profile; the output directory must exist and the output path must differ from the profile. The options below require an output path and can be combined in any order after the profile:

- `--if-newer` / `-d`: pack when output is missing, a selected file has `New` status, or a selected file's modification time is strictly later than the output. New files count even with older timestamps; selected metadata-only files and enabled images count, excluded files do not. Otherwise output and profile are unchanged. `PackerEngine.NeedsPacking` performs the timestamp comparison; profile-setting changes and content changes that preserve timestamps are not independent triggers.
- `--remove-deleted`: remove entries with `Deleted` status before packing. Any removal forces packing even with `--if-newer`; the cleaned profile is saved with the pack. An empty pack is allowed if removal leaves no selected files. Without this flag, deletions alone do not trigger a pack.
- `--exit-after-pack`: suppress preview and close after a successful pack or up-to-date skip. Errors leave the window open; the application is not a silent/headless CLI.

`MainWindow` awaits `MainViewModel.OpenProfile` and analysis before deciding whether to pack, and `PackContextAsync` writes the output then saves the profile. These WPF arguments are separate from the console CLI arguments.

## Planned Features (Not Yet Implemented)

- `OzzContextGen.MAUI` project — mirrors WPF frontend for cross-platform support
- Configurable include/exclude rules for file scanning
- Live preview of the generated Markdown before saving
- File-watcher to automatically regenerate when source changes
- **Source trimming** — `TrimComments` and `TrimXmlDocs` bool options on `PackerEngine`; strips inline/block comments (`//`, `/* */`) and XML doc lines (`///`) respectively from packed output to reduce file size and LLM token count. Both flags are opt-in and independent.

## Coding Style

- Short, concise type names (avoid verbose names like `LookupServiceTemplateType`)
- `HashSet<string>` with `StringComparer.OrdinalIgnoreCase` for path sets
- `RelayCommand` (in WPF) supports both sync/async delegates and `CanExecute`
- Target framework: `net10.0` (all projects)

## Testing Instructions

There are currently no automated tests. Manual testing is done by running `OzzContextGen.WPF` or `OzzContextGen.CLI` from Visual Studio.

## Build

Open `Source/OzzContextGen.slnx` in Visual Studio 2026 and build the solution. All projects target `net10.0`.
