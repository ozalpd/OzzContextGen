# OzzContextGen

OzzContextGen is a developer utility that scans source code files from a solution directory or local repository and generates structured Markdown context documents for use with LLM chats.

It helps developers package relevant source code into organized, attachable context documents such as models, repository contracts, services, and other project layers.

## Purpose

Large language models can provide better answers when they are given clear and focused project context. However, manually copying code files into chat sessions is repetitive and error-prone.

OzzContextGen solves this by allowing developers to select a local solution or repository, choose relevant file groups, and generate Markdown files that can be attached to an LLM chat as structured context.

## Application Type

OzzContextGen is a multi-frontend desktop utility targeting **.NET 10**.

| Frontend | Status | Technology |
|---|---|---|
| `OzzContextGen.WPF` | ✅ Available | WPF, MVVM |
| `OzzContextGen.MAUI` | 🔜 Planned | .NET MAUI |
| `OzzContextGen.CLI` | ✅ Available | Console |

The core scanning and packing logic lives in `OzzContextGen.Core`, which is **platform-agnostic** and shared by all frontends. `OzzContextGen.i18n` provides shared localization (English and Turkish) across all projects.

The WPF frontend uses MVVM and ships with a shared `Styles.xaml` resource dictionary. Shared, reusable WPF assets — [Bootstrap Icons v1.13.1](https://icons.getbootstrap.com) (MIT) as `Geometry` resources in `BootstrapIcons.xaml`, plus `AppVersion` — live in `OzzWpf.Core` (from the `OzzMarkdown` submodule) so they can be reused by other WPF-based frontends. The MAUI frontend will mirror the same MVVM structure.

## Project Structure

```
OzzContextGen/
├── Source/
│   ├── OzzContextGen.Core/       # Platform-agnostic: scanning, packing, state
│   │   ├── CodeCrawler.cs
│   │   ├── CtxDefaults.cs
│   │   ├── PackerEngine.cs
│   │   ├── StateService.cs
│   │   ├── TokenEstimator.cs
│   │   ├── Helpers/
│   │   │   ├── EnumExtensions.cs
│   │   │   └── FileExtensions.cs
│   │   └── Models/
│   │       ├── ChangeAnalysis.cs
│   │       ├── ContextStateProfile.cs
│   │       ├── Enums.cs
│   │       ├── FileChangeSummary.cs
│   │       ├── FileContextEntry.cs
│   │       ├── SourceLanguage.cs
│   │       ├── SourceLanguages.cs
│   │       └── TokenEstimate.cs
│   ├── OzzContextGen.CLI/        # Command-line frontend
│   ├── OzzContextGen.WPF/        # WPF desktop frontend (MVVM)
│   │   ├── MainWindow.xaml
│   │   ├── Commands/
│   │   │   └── RelayCommand.cs
│   │   ├── Converters/
│   │   │   ├── FileSizeToColor.cs
│   │   │   └── PackingModeToColor.cs
│   │   ├── Helpers/
│   │   │   └── BindingProxy.cs
│   │   ├── Models/
│   │   │   ├── AppSettings.cs
│   │   │   └── ReleaseSource.cs
│   │   ├── Resources/
│   │   │   ├── Converters.xaml
│   │   │   └── Styles.xaml
│   │   ├── ViewModels/
│   │   │   ├── BulkPackingModeEditVM.cs
│   │   │   ├── ExcludedFoldersEditVM.cs
│   │   │   ├── FileChangeViewModel.cs
│   │   │   └── MainViewModel.cs
│   │   └── Views/
│   │       ├── BulkPackingModeEdit.xaml
│   │       ├── ExcludedFoldersEdit.xaml
│   │       └── MarkdownView.xaml
│   ├── OzzMarkdown/              # Git submodule — github.com/ozalpd/OzzMarkdown
│   │   ├── OzzMarkdown.Core/     # Markdown-to-HTML rendering library
│   │   │   ├── MarkdownHtmlRenderer.cs
│   │   │   ├── MarkdownTheme.cs
│   │   │   ├── MarkdownThemeProvider.cs
│   │   │   └── Models/
│   │   │       ├── AbstractAppSettings.cs
│   │   │       └── AppVersion.cs
│   │   └── OzzWpf.Core/           # Shared WPF assets reused across frontends
│   │       ├── Controls/
│   │       │   └── MarkdownViewer.xaml
│   │       ├── Converters/
│   │       │   └── FileNameConverter.cs
│   │       ├── Dialogs/
│   │       │   └── AboutDialog.xaml
│   │       ├── Models/
│   │       │   └── WindowPosition.cs
│   │       ├── Resources/
│   │       │   ├── BootstrapIcons.xaml
│   │       │   └── Styles.xaml
│   │       └── ViewModels/
│   │           └── AbstractViewModel.cs
│   ├── OzzContextGen.MAUI/       # .NET MAUI frontend (planned)
│   └── OzzContextGen.i18n/       # Shared localization (en, tr)
├── CHANGELOG.md
└── README.md
```

## Features

- Select a solution directory or local repository as the source
- Scan registered file suffixes recursively, with per-profile suffix selection and configurable excluded folders; default exclusions cover common .NET, Node, Unity, and build-cache directories
- Save scan state and per-file settings in `.ctxgen` profiles; file changes are detected by SHA-256 content hashes, with size and timestamp checks used as a fast path
- Choose per-file `FullPack`, `MetadataOnly`, or `Excluded` packing modes and add context notes; large files and selected generated/configuration formats default to metadata-only
- Optionally scan and include common binary image formats as metadata only, without reading their content into the pack; image scanning is off by default and SVG remains a text file
- Generate a single Markdown file with a safe-length code fence for each non-empty text file and an explicit marker for empty files
- Include relative file paths as section headers; WPF displays a Markdown preview after generating the output unless `--exit-after-pack` is used
- Per-profile file type selection — choose which suffixes each `.ctxgen` profile scans; persisted between sessions
- WPF command-line startup can open a profile, generate output conditionally, remove deleted entries, and exit after packing
- WPF combined filtering by relative file path, packing mode, and change status, a filtered-result count, and bulk packing-mode changes for filtered files; filters reset when a profile is opened
- WPF description and system-prompt editors have a draggable vertical size divider
- WPF status bar shows the last analysis change count, with new, modified, and deleted counts in a tooltip; it is independent of the file filter
- WPF toolbar picker for up to 10 recently opened or saved `.ctxgen` profiles, persisted in application settings; displays the active profile's filename
- Profile-relative source paths — a profile's source path may be stored relative to the `.ctxgen` file and is resolved to an absolute path at runtime, keeping profiles portable
- Per-profile folder exclusion management with dedicated editor dialog and centralized sensible defaults
- Project metadata and LLM directives — configure Repo URL, License, Open Source flag, Description, and System Prompts per profile with curated preset templates
- Pack layout options — output source files only, an LLM-optimized plain indented folder structure tree (2 spaces per depth level, trailing slashes, no box characters), or both, with customizable tree section header
- Prioritized file ordering — project definitions (`.slnx`, `.sln`, `.csproj`, `.asmdef`, etc.) and package manifests (`package.json`, `tsconfig.json`, `manifest.json`) are automatically positioned first within directory listings for optimal LLM context loading

## Supported File Types

OzzContextGen recognises the following file types. Registered text suffixes are scanned by default; binary image suffixes are scanned only when **Include images** is enabled in the profile. A profile's `SelectedSuffixes` further restricts which suffixes are eligible. Text files use the corresponding Markdown fence when fully packed. Comment delimiters are stored for the planned **source trimming** feature.

Binary images (`.png`, `.jpg`, `.jpeg`, `.ico`, `.gif`, `.bmp`, `.webp`, `.tif`, `.tiff`) are excluded from scanning by default. When **Include images** is enabled and their suffixes are selected, they are included as metadata only, even when `FullPack` is requested; their binary contents are never read into the pack. Exclusions and context notes still apply. SVG is text, not a binary image, and follows the normal packing mode rules.

| Suffix | Markdown Fence | Line Comment | Block Comment | XML Doc |
|---|---|---|---|---|
| `.cs` | `csharp` | `//` | `/* */` | `///` |
| `.cshtml` | `html` | `//` | `/* */` | — |
| `.css` | `css` | — | `/* */` | — |
| `.js` | `javascript` | `//` | `/* */` | — |
| `.json` | `json` | — | — | — |
| `.jsonc` | `json` | — | — | — |
| `.postman_collection` | `json` | — | — | — |
| `.yaml` | `yaml` | `#` | — | — |
| `.yml` | `yaml` | `#` | — | — |
| `.html` | `html` | — | `<!-- -->` | — |
| `.sql` | `sql` | `--` | `/* */` | — |
| `.ts` | `typescript` | `//` | `/* */` | `///` |
| `.xaml` | `xml` | — | `<!-- -->` | — |
| `.xml` | `xml` | — | `<!-- -->` | — |
| `.svg` | `xml` | — | `<!-- -->` | — |
| `.ctxgen` | `json` | — | — | — |
| `.md` | `markdown` | — | — | — |
| `.pine` | `pine` | `//` | — | — |
| `.py` | `python` | `#` | `""" """` | — |
| `.csproj` | `xml` | — | `<!-- -->` | — |
| `.resx` | `xml` | — | `<!-- -->` | — |
| `.sln` | `text` | — | — | — |
| `.slnx` | `xml` | — | `<!-- -->` | — |
| `.ozzgen` | `xml` | — | `<!-- -->` | — |
| `.settings` | `xml` | — | `<!-- -->` | — |
| `.cpp` | `cpp` | `//` | `/* */` | — |
| `.h` | `cpp` | `//` | `/* */` | — |
| `.hlsl` | `hlsl` | `//` | `/* */` | — |
| `.shader` | `hlsl` | `//` | `/* */` | — |
| `.cginc` | `hlsl` | `//` | `/* */` | — |
| `.compute` | `hlsl` | `//` | `/* */` | — |
| `.usf` | `hlsl` | `//` | `/* */` | — |
| `.ush` | `hlsl` | `//` | `/* */` | — |
| `.uxml` | `xml` | — | `<!-- -->` | — |
| `.uss` | `css` | — | `/* */` | — |
| `.uproject` | `json` | — | — | — |
| `.uplugin` | `json` | — | — | — |
| `.asmdef` | `json` | — | — | — |
| `.asmref` | `json` | — | — | — |
| `.ini` | `ini` | `;` | — | — |
| `.iss` | `inno` | `;` | — | — |
| `.bat` | `bat` | `REM` | — | — |
| `.txt` | `text` | — | — | — |
| `.ps1` | `powershell` | `#` | `<# #>` | — |
| `.psm1` | `powershell` | `#` | `<# #>` | — |
| `.psd1` | `powershell` | `#` | `<# #>` | — |
| `.ps1xml` | `xml` | — | `<!-- -->` | — |
| `.pssc` | `powershell` | `#` | `<# #>` | — |
| `.psc1` | `xml` | — | `<!-- -->` | — |

## Planned Features

- Configurable include rules and file-pattern exclusions beyond the existing suffix selection and folder exclusions
- Live preview of generated context before writing the output file
- Regenerate context files automatically when source code changes
- **Source trimming** — optionally strip comments (`TrimComments`) and/or XML documentation lines (`TrimXmlDocs`) from packed output to reduce file size and token count

## Example Output Files

Examples of generated Markdown context files:

- `myapp-models.md`
- `myapp-repository-contracts.md`
- `myapp-services.md`
- `myapp-frontend.md`

## WPF command-line startup

Open a profile and generate its Markdown output on startup:

```powershell
OzzContextGen.WPF.exe "C:\Projects\MyApp\profile.ctxgen" -output "C:\LLM\context.md"
```

The first argument must be an existing `.ctxgen` profile. Without options, the app opens the profile without generating output. To pack at startup, specify an output path whose directory already exists; the output path cannot be the profile path. Options can appear in any order after the profile. These are WPF startup options, separate from the console CLI options below.

| Option | Aliases | Description |
|---|---|---|
| `-output <path>` | `-o`, `--output` | Generate Markdown at the specified path and update the profile. |
| `--if-newer` | `-d` | Skip packing if the output is up to date. |
| `--remove-deleted` | — | Remove deleted entries and regenerate the output when any are removed. |
| `--exit-after-pack` | — | Exit after successful packing or an up-to-date skip. |

All options other than the output option require an output path. `--exit-after-pack` skips the Markdown preview and leaves the app open with an error if packing fails. Without it, the app remains open and shows the preview when a pack is generated.

```powershell
OzzContextGen.WPF.exe "C:\Projects\MyApp\profile.ctxgen" -o "C:\LLM\context.md" --exit-after-pack
```

With `--if-newer`, output is generated when it is missing, a selected source file has `New` status, or a selected source file has a modification time strictly later than the output. A new selected file triggers regeneration even if its timestamp is older than or equal to the output. Excluded files do not count; selected metadata-only and enabled image files do. Otherwise, an up-to-date output and profile are left unchanged. Profile-setting changes and content changes that preserve timestamps do not by themselves trigger regeneration.

With `--remove-deleted`, entries identified as `Deleted` are removed before packing, including excluded entries. Removing any entries forces regeneration even with `--if-newer`; the cleaned profile is then saved with the pack. If no selected files remain after removal, an empty-file pack is generated. Without this option, deleted entries do not by themselves force regeneration.

```powershell
OzzContextGen.WPF.exe "C:\Projects\MyApp\profile.ctxgen" -o "C:\LLM\context.md" --remove-deleted --if-newer --exit-after-pack
```

## CLI Support

The separate `OzzContextGen.CLI` console frontend uses the following parameters; the WPF startup options above do not apply to it.

```bash
OzzContextGen --source "C:\Projects\TradeJournal" --output "C:\LLMContext.md"
```

Short aliases are also supported:

```bash
OzzContextGen -s "C:\Projects\TradeJournal" -o "C:\LLMContext.md"
```

Additional parameters:

| Parameter | Alias | Description |
|---|---|---|
| `--source` | `-s` | Root directory of the project to scan |
| `--output` | `-o` | Path for the generated Markdown file |
| `--config` | `-c` | Path to a `.ctxgen` profile file |
| `--nohistory` | `-n` | Skip loading previous scan state |

## Changelog

See [CHANGELOG.md](CHANGELOG.md) for a full history of notable changes.

## License

This project is licensed under the MIT License. See the `LICENSE` file for details.

