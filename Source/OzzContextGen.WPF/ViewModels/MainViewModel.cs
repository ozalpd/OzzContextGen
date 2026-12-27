using OzzContextGen.Core;
using OzzContextGen.Core.Helpers;
using OzzContextGen.Core.Models;
using OzzContextGen.i18n;
using OzzContextGen.WPF.Models;
using OzzContextGen.WPF.Views;
using OzzMarkdown.Core.Extensions;
using OzzMarkdown.Core.Models;
using OzzWpf.Core.Commands;
using OzzWpf.Core.Dialogs;
using OzzWpf.Core.ViewModels;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Data;
using System.IO;
using System.Windows;
using static OzzContextGen.Core.Helpers.EnumExtensions;

namespace OzzContextGen.WPF.ViewModels;

public class MainViewModel : AbstractViewModel
{
    private readonly PackerEngine _packerEngine;
    private readonly StateService _stateService;
    private ContextStateProfile _currentProfile = new();
    private DateTime _latestSourceWriteAt;
    private ReleaseSource _releaseSource = new ReleaseSource();

    public MainViewModel()
    {
        _packerEngine = new PackerEngine();
        _stateService = new StateService();

        BrowseSourceCommand = new RelayCommand(BrowseSource);
        OpenProfileCommand = new RelayCommand(async () => { await OpenProfile(); });
        AnalyzeChangesCommand = new RelayCommand(async () => await AnalyzeChangesAsync(), CanAnalyzeChanges);
        PackCommand = new RelayCommand(async () => { await PackContextAsync(); }, CanPack);
        RemoveDeletedFilesCommand = new RelayCommand(() => { RemoveDeletedFilesFromTrackedList(); }, () => TrackedFiles.Any(f => f.IsDeleted));
        SaveProfileCommand = new RelayCommand(async () => await SaveProfileAsync(), CanSaveProfile);
        EditExcludedFoldersCommand = new RelayCommand(EditExcludedFolders, CanEditExcludedFolders);
        ToggleAllSelectedCommand = new RelayCommand(ToggleAllSelected, CanToggleAllSelected);
        BulkEditPackingModeCommand = new RelayCommand(BulkEditPackingMode, CanBulkEditPackingMode);

        CheckForUpdatesCommand = new RelayCommand(async () => await CheckForUpdatesAsync());
        ShowAboutCommand = new RelayCommand(ShowAboutDialog);
        PackingModeModeValues = GetValues<PackingMode>();
        PackLayoutValues = GetValues<PackLayout>();
        PackingModeFilters = CreateFilters<PackingMode>(LocalizedStrings.AllPackingModes);
        ChangeTypeFilters = CreateFilters<ChangeType>(LocalizedStrings.AllStatuses);
        _selectedPackingModeFilter = PackingModeFilters[0];
        _selectedChangeTypeFilter = ChangeTypeFilters[0];
        PromptPresets = CtxDefaults.SampleSystemPrompts;

        PropertyChanged += OnPropertyChanged;
        TrackedFiles.CollectionChanged += OnTrackedFilesCollectionChanged;

        FilteredFiles = CollectionViewSource.GetDefaultView(TrackedFiles);
        FilteredFiles.Filter = obj =>
            obj is FileChangeViewModel vm &&
            (string.IsNullOrEmpty(_searchText) ||
             vm.RelativePath.Contains(_searchText, StringComparison.OrdinalIgnoreCase)) &&
            (!_selectedPackingModeFilter.Value.HasValue || vm.PackingMode == _selectedPackingModeFilter.Value) &&
            (!_selectedChangeTypeFilter.Value.HasValue || vm.Change == _selectedChangeTypeFilter.Value);
        var liveView = (ICollectionViewLiveShaping)FilteredFiles;
        liveView.LiveFilteringProperties.Add(nameof(FileChangeViewModel.PackingMode));
        liveView.IsLiveFiltering = true;
        ((INotifyCollectionChanged)FilteredFiles).CollectionChanged += (_, _) =>
        {
            RaisePropertyChanged(nameof(FilteredFilesCount));
            BulkEditPackingModeCommand.RaiseCanExecuteChanged();
        };

        var settings = AppSettings.GetAppSettings();
        foreach (var path in settings.RecentFiles.Where(File.Exists))
        {
            RecentProjects.Add(path);
        }

        //_ = Task.Run(CheckForUpdatesAsync);
    }

    public RelayCommand BrowseSourceCommand { get; }

    public RelayCommand OpenProfileCommand { get; }
    public RelayCommand AnalyzeChangesCommand { get; }
    public RelayCommand PackCommand { get; }
    public RelayCommand RemoveDeletedFilesCommand { get; }
    public RelayCommand SaveProfileCommand { get; }
    public RelayCommand EditExcludedFoldersCommand { get; }
    public RelayCommand CheckForUpdatesCommand { get; }
    public RelayCommand ShowAboutCommand { get; }
    public RelayCommand ToggleAllSelectedCommand { get; }
    public RelayCommand BulkEditPackingModeCommand { get; }


    public IEnumerable<EnumValueItem<PackingMode>> PackingModeModeValues { get; private set; } = Array.Empty<EnumValueItem<PackingMode>>();

    public IEnumerable<EnumValueItem<PackLayout>> PackLayoutValues { get; private set; } = Array.Empty<EnumValueItem<PackLayout>>();

    public record FilterOption<T>(T? Value, string DisplayValue) where T : struct, Enum;

    private static IReadOnlyList<FilterOption<T>> CreateFilters<T>(string allLabel) where T : struct, Enum =>
        new[] { new FilterOption<T>(null, allLabel) }
            .Concat(GetValues<T>().Select(item => new FilterOption<T>(item.Value, item.DisplayValue)))
            .ToArray();

    public IReadOnlyList<FilterOption<PackingMode>> PackingModeFilters { get; }
    public IReadOnlyList<FilterOption<ChangeType>> ChangeTypeFilters { get; }

    public bool HasNewerVersion
    {
        get => _hasNewerVersion;
        set
        {
            if (_hasNewerVersion != value)
            {
                _hasNewerVersion = value;
                RaisePropertyChanged(nameof(HasNewerVersion));
            }
        }
    }
    private bool _hasNewerVersion;

    public bool? IsAllSelected
    {
        get
        {
            if (TrackedFiles.Count == 0)
                return false;

            bool allSelected = TrackedFiles.All(f => f.IsSelected);
            bool noneSelected = TrackedFiles.All(f => !f.IsSelected);

            if (allSelected)
                return true;
            if (noneSelected)
                return false;
            return null;
        }
    }

    public GitHubRelease? LatestRelease { get; private set; }


    public string RepoUrl
    {
        get => _repoUrl;
        set
        {
            if (_repoUrl != value)
            {
                _repoUrl = value;
                RaisePropertyChanged(nameof(RepoUrl));
            }
        }
    }
    private string _repoUrl = string.Empty;

    public string License
    {
        get => _license;
        set
        {
            if (_license != value)
            {
                _license = value;
                RaisePropertyChanged(nameof(License));
            }
        }
    }
    private string _license = string.Empty;

    public bool? IsOpenSource
    {
        get => _isOpenSource;
        set
        {
            if (_isOpenSource != value)
            {
                _isOpenSource = value;
                RaisePropertyChanged(nameof(IsOpenSource));
            }
        }
    }
    private bool? _isOpenSource;

    public string Description
    {
        get => _description;
        set
        {
            if (_description != value)
            {
                _description = value;
                RaisePropertyChanged(nameof(Description));
            }
        }
    }
    private string _description = string.Empty;

    public PackLayout Layout
    {
        get => _layout;
        set
        {
            if (_layout != value)
            {
                _layout = value;
                RaisePropertyChanged(nameof(Layout));
            }
        }
    }
    private PackLayout _layout = PackLayout.FilesOnly;

    public bool IncludeImages
    {
        get => _includeImages;
        set
        {
            if (_includeImages != value)
            {
                _includeImages = value;
                RaisePropertyChanged(nameof(IncludeImages));
            }
        }
    }
    private bool _includeImages;

    public string LayoutHeader
    {
        get => _layoutHeader;
        set
        {
            if (_layoutHeader != value)
            {
                _layoutHeader = value;
                RaisePropertyChanged(nameof(LayoutHeader));
            }
        }
    }
    private string _layoutHeader = string.Empty;

    public string SystemPrompt
    {
        get => _systemPrompt;
        set
        {
            if (_systemPrompt != value)
            {
                _systemPrompt = value;
                RaisePropertyChanged(nameof(SystemPrompt));
            }
        }
    }
    private string _systemPrompt = string.Empty;

    public IReadOnlyDictionary<string, string> PromptPresets { get; } = new Dictionary<string, string>();

    public KeyValuePair<string, string>? SelectedPromptPreset
    {
        get => null;
        set
        {
            if (value.HasValue && !string.IsNullOrEmpty(value.Value.Value))
            {
                SystemPrompt = value.Value.Value;
                RaisePropertyChanged(nameof(SelectedPromptPreset));
            }
        }
    }

    public string ProfilePath
    {
        get => _profilePath;
        set
        {
            _profilePath = value;
            RaisePropertyChanged(nameof(ProfilePath));
            RaisePropertyChanged(nameof(ResolvedSourcePath));
        }
    }
    private string _profilePath = string.Empty;

    public ObservableCollection<string> RecentProjects { get; } = new();

    public string? SelectedRecentProject
    {
        get => null;
        set
        {
            RaisePropertyChanged(nameof(SelectedRecentProject));
            if (!string.IsNullOrEmpty(value) && File.Exists(value))
            {
                ProfilePath = value;
                _ = OpenProfile(false);
            }
            else if (!string.IsNullOrEmpty(value))
            {
                System.Windows.MessageBox.Show(string.Format(LocalizedStrings.ProjectFileNotExist, value),
                                LocalizedStrings.ProjectFileNotFound, MessageBoxButton.OK,
                                MessageBoxImage.Warning);
                RecentProjects.Remove(value);
                RaisePropertyChanged(nameof(RecentProjects));
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set
        {
            _statusMessage = value;
            RaisePropertyChanged(nameof(StatusMessage));
        }
    }
    private string _statusMessage = LocalizedStrings.Ready;

    public string ChangeCountText
    {
        get => _changeCountText;
        private set
        {
            _changeCountText = value;
            RaisePropertyChanged(nameof(ChangeCountText));
        }
    }
    private string _changeCountText = string.Empty;

    public string ChangeCountTooltip
    {
        get => _changeCountTooltip;
        private set
        {
            _changeCountTooltip = value;
            RaisePropertyChanged(nameof(ChangeCountTooltip));
        }
    }
    private string _changeCountTooltip = string.Empty;

    public string TokenEstimateText
    {
        get => _tokenEstimateText;
        set
        {
            _tokenEstimateText = value;
            RaisePropertyChanged(nameof(TokenEstimateText));
        }
    }
    private string _tokenEstimateText = string.Empty;

    public string TokenEstimateTooltip
    {
        get => _tokenEstimateTooltip;
        set
        {
            _tokenEstimateTooltip = value;
            RaisePropertyChanged(nameof(TokenEstimateTooltip));
        }
    }
    private string _tokenEstimateTooltip = string.Empty;

    public FileChangeViewModel? SelectedFile
    {
        get => _selectedFile;
        set
        {
            if (_selectedFile != null)
                _selectedFile.PropertyChanged -= OnSelectedFilePropertyChanged;

            _selectedFile = value;

            if (_selectedFile != null)
                _selectedFile.PropertyChanged += OnSelectedFilePropertyChanged;

            RaisePropertyChanged(nameof(SelectedFile));
        }
    }
    private FileChangeViewModel? _selectedFile;


    public ObservableCollection<FileChangeViewModel> TrackedFiles { get; } = new();

    public ICollectionView FilteredFiles { get; }

    public int FilteredFilesCount => ((ListCollectionView)FilteredFiles).Count;

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText != value)
            {
                _searchText = value;
                RaisePropertyChanged(nameof(SearchText));
                RefreshFileFilter();
            }
        }
    }
    private string _searchText = string.Empty;

    public FilterOption<PackingMode> SelectedPackingModeFilter
    {
        get => _selectedPackingModeFilter;
        set
        {
            if (_selectedPackingModeFilter != value)
            {
                _selectedPackingModeFilter = value;
                RaisePropertyChanged(nameof(SelectedPackingModeFilter));
                RefreshFileFilter();
            }
        }
    }
    private FilterOption<PackingMode> _selectedPackingModeFilter;

    public FilterOption<ChangeType> SelectedChangeTypeFilter
    {
        get => _selectedChangeTypeFilter;
        set
        {
            if (_selectedChangeTypeFilter != value)
            {
                _selectedChangeTypeFilter = value;
                RaisePropertyChanged(nameof(SelectedChangeTypeFilter));
                RefreshFileFilter();
            }
        }
    }
    private FilterOption<ChangeType> _selectedChangeTypeFilter;

    private void RefreshFileFilter()
    {
        FilteredFiles.Refresh();
        RaisePropertyChanged(nameof(FilteredFilesCount));
        BulkEditPackingModeCommand.RaiseCanExecuteChanged();
    }

    public string ResolvedSourcePath
    {
        get
        {
            if (string.IsNullOrEmpty(SourcePath) || Path.IsPathRooted(SourcePath))
                return SourcePath;

            var baseDir = Path.GetDirectoryName(ProfilePath);
            if (string.IsNullOrEmpty(baseDir) || !Path.IsPathRooted(baseDir))
                return SourcePath;

            try
            {
                return Path.GetFullPath(SourcePath, baseDir);
            }
            catch
            {
                return SourcePath;
            }
        }
    }

    public string SourcePath
    {
        get => _sourcePath;
        set
        {
            if (_sourcePath != value)
                ChangeCountText = string.Empty;
            _sourcePath = value;
            RaisePropertyChanged(nameof(SourcePath));
            RaisePropertyChanged(nameof(ResolvedSourcePath));
            AnalyzeChangesCommand.RaiseCanExecuteChanged();
            EditExcludedFoldersCommand.RaiseCanExecuteChanged();
        }
    }
    private string _sourcePath = string.Empty;

    private void BrowseSource()
    {
        var dialog = new FolderBrowserDialog();
        if (dialog.ShowDialog() == DialogResult.OK)
        {
            SourcePath = dialog.SelectedPath;
        }
    }

    public async Task<bool> OpenProfile(bool showDialog = true)
    {
        if (showDialog)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = LocalizedStrings.ProfileFileFilter };
            if (dialog.ShowDialog() != true)
                return false;

            ProfilePath = dialog.FileName;
        }
        else if (string.IsNullOrEmpty(ProfilePath) || !File.Exists(ProfilePath))
        {
            StatusMessage = $"{LocalizedStrings.ProfileFileNotFound}.";
            return false;
        }

        var profile = await _stateService.LoadProfileAsync(ProfilePath);
        SearchText = string.Empty;
        SelectedPackingModeFilter = PackingModeFilters[0];
        SelectedChangeTypeFilter = ChangeTypeFilters[0];
        ChangeCountText = string.Empty;
        _currentProfile = profile;
        SourcePath = profile.TargetSourcePath;
        RepoUrl = profile.RepoUrl;
        License = profile.License;
        IsOpenSource = profile.IsOpenSource;
        Description = profile.Description;
        SystemPrompt = profile.SystemPrompt;
        LayoutHeader = profile.LayoutHeader;
        Layout = profile.Layout;
        IncludeImages = profile.IncludeImages;
        AddRecentProject(ProfilePath);

        if (CanAnalyzeChanges())
        {
            await AnalyzeChangesAsync();
        }
        else
        {
            StatusMessage = $"{LocalizedStrings.InvalidSourceFolder}";
            RaisePropertyChanged(nameof(FilteredFilesCount));
            return false;
        }
        RaisePropertyChanged(nameof(FilteredFilesCount));
        return true;
    }

    private bool CanAnalyzeChanges() => !string.IsNullOrEmpty(SourcePath) && Directory.Exists(ResolvedSourcePath);

    private async Task AnalyzeChangesAsync()
    {
        if (!CanAnalyzeChanges())
        {
            StatusMessage = $"{LocalizedStrings.InvalidSourceFolder}";
            return;
        }

        StatusMessage = $"{LocalizedStrings.ScanningAnalyzingChanges}";
        ChangeCountText = string.Empty;
        TrackedFiles.Clear();

        // 1. Mevcut profil varsa yükle, yoksa yeni oluştur
        // 1. Load existing profile if available, otherwise create a new one
        var profile = string.IsNullOrEmpty(ProfilePath)
            ? new ContextStateProfile()
            : await _stateService.LoadProfileAsync(ProfilePath);

        profile.IncludeImages = IncludeImages;
        _currentProfile = profile;

        // 2. Çekirdek motordan dosya listesini al ve analiz et
        // PackerEngine'deki recursive tarama mantığıyla diskteki güncel listeyi simüle ediyoruz
        // 2. Get the file list from the core engine and analyze it
        // We simulate the current list on disk using the recursive scanning logic in PackerEngine

        var suffixes = profile.SelectedSuffixes.Count > 0
            ? profile.SelectedSuffixes.ToArray()
            : SourceLanguages.All.Keys.ToArray();
        if (!profile.IncludeImages)
        {
            suffixes = suffixes
                .Where(suffix => SourceLanguages.TryGet(suffix)?.IsBinary != true)
                .ToArray();
        }
        var codeCrawler = new CodeCrawler(suffixes, profile.ExcludedFolders);
        var csFiles = codeCrawler.GetCodeFiles(ResolvedSourcePath).ToList();

        var analysis = await _stateService.AnalyzeChangesAsync(ResolvedSourcePath, profile, csFiles);
        _latestSourceWriteAt = analysis.LatestSourceWriteAt;

        foreach (var change in analysis.Changes)
        {
            TrackedFiles.Add(new FileChangeViewModel(change));
        }

        int newCount = analysis.Changes.Count(change => change.Change == ChangeType.New);
        int modifiedCount = analysis.Changes.Count(change => change.Change == ChangeType.Modified);
        int deletedCount = analysis.Changes.Count(change => change.Change == ChangeType.Deleted);
        ChangeCountTooltip = string.Format(LocalizedStrings.ChangeCountTooltip, newCount, modifiedCount, deletedCount);
        ChangeCountText = string.Format(LocalizedStrings.ChangeCount, newCount + modifiedCount + deletedCount);

        StatusMessage = string.Format(LocalizedStrings.ScanningFinished, TrackedFiles.Count);
        SaveProfileCommand.RaiseCanExecuteChanged();
    }

    private bool CanPack() => TrackedFiles.Any(f => f.IsSelected);

    public async Task<bool> PackContextAsync(string? outputPath = null, bool showPreview = true, bool allowEmpty = false)
    {
        if (outputPath == null)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { Filter = LocalizedStrings.MarkdownFileFilter };
            if (dialog.ShowDialog() == true)
            {
                outputPath = dialog.FileName;
            }
        }

        if (string.IsNullOrEmpty(outputPath))
        {
            StatusMessage = $"{LocalizedStrings.SpecifyOutputPath}.";
            return false;
        }

        StatusMessage = $"{LocalizedStrings.StartingPackingProcess}";

        // Sadece GUI üzerinde kullanıcının check attığı (seçtiği) dosyaları filtreliyoruz
        // We are filtering only the files selected by the user on the GUI
        var selectedFiles = TrackedFiles.Where(f => f.IsSelected).Select(f => f.ToFileContextEntry()).ToList();

        if (selectedFiles.Count == 0 && !allowEmpty)
        {
            StatusMessage = $"{LocalizedStrings.NoFilesSelectedForPacking}.";
            return false;
        }

        // Synchronize current UI profile state before packing
        _currentProfile.RepoUrl = RepoUrl;
        _currentProfile.License = License;
        _currentProfile.IsOpenSource = IsOpenSource;
        _currentProfile.Description = Description;
        _currentProfile.SystemPrompt = SystemPrompt;
        _currentProfile.LayoutHeader = LayoutHeader;
        _currentProfile.Layout = Layout;
        _currentProfile.IncludeImages = IncludeImages;

        // Triggering PackerEngine (async to avoid UI freezing)
        string markdownResult = await PackerEngine.PackSourceCodeAsync(selectedFiles, ResolvedSourcePath, message =>
        {
            StatusMessage = message; // Displaying the progress status in real-time
        }, _currentProfile);

        // Write the file
        await File.WriteAllTextAsync(outputPath, markdownResult, System.Text.Encoding.UTF8);

        if (!string.IsNullOrEmpty(ProfilePath))
        {
            await SaveProfileAsync(isPacking: true);
        }

        if (showPreview)
            ShowMarkdown(markdownResult);

        var estimate = TokenEstimator.Estimate(markdownResult);
        TokenEstimateText = string.Format(LocalizedStrings.EstimatedTokens, estimate.EstimatedTokens);
        TokenEstimateTooltip = string.Format(LocalizedStrings.TokenEstimateTooltip,
            estimate.AsciiChars, estimate.ExtendedLatinChars, estimate.CjkChars, estimate.OtherChars);

        StatusMessage = $"✓ {LocalizedStrings.CompletedProfilePacking}!";
        return true;
    }


    private bool CanSaveProfile() => TrackedFiles.Count > 0;

    private async Task SaveProfileAsync(bool isPacking = false)
    {
        if (string.IsNullOrEmpty(ProfilePath))
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { Filter = LocalizedStrings.ProfileFileFilter };
            if (dialog.ShowDialog() == true)
            {
                ProfilePath = dialog.FileName;
            }
            else
            {
                StatusMessage = $"{LocalizedStrings.ProfileSaveCancelled}.";
                return;
            }
        }

        var updatedTrackedFiles = TrackedFiles.ToDictionary(
            f => f.RelativePath,
            f => f.ToFileContextEntry());

        var newProfile = new ContextStateProfile
        {
            ProfileName = _currentProfile.ProfileName,
            TargetSourcePath = SourcePath,
            LatestSourceWriteAt = _latestSourceWriteAt != default ? _latestSourceWriteAt : _currentProfile.LatestSourceWriteAt,
            LastPackedAt = isPacking ? DateTime.Now : _currentProfile.LastPackedAt,
            TrackedFiles = updatedTrackedFiles,
            SelectedSuffixes = _currentProfile.SelectedSuffixes,
            ExcludedFolders = _currentProfile.ExcludedFolders,
            RepoUrl = RepoUrl,
            License = License,
            IsOpenSource = IsOpenSource,
            Description = Description,
            SystemPrompt = SystemPrompt,
            LayoutHeader = LayoutHeader,
            Layout = Layout,
            IncludeImages = IncludeImages
        };

        await _stateService.SaveProfileAsync(ProfilePath, newProfile);
        _currentProfile = newProfile;
        AddRecentProject(ProfilePath);
        StatusMessage = $"{LocalizedStrings.ProfileSavedSuccessfully}.";
    }


    private void AddRecentProject(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var existing = RecentProjects.FirstOrDefault(
            p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            RecentProjects.Remove(existing);
        }
        RecentProjects.Insert(0, path);

        var settings = AppSettings.GetAppSettings();
        settings.AddRecentFile(path);
        settings.Save();
    }

    private bool RemoveDeletedFilesFromTrackedList()
    {
        var deletedFiles = TrackedFiles.Where(f => f.IsDeleted).ToList();
        foreach (var file in deletedFiles)
        {
            TrackedFiles.Remove(file);
        }

        return deletedFiles.Count > 0;
    }

    public async Task<bool> RemoveDeletedFilesAsync(bool saveProfile)
    {
        var deletedPaths = TrackedFiles.Where(f => f.IsDeleted)
            .Select(f => f.RelativePath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (deletedPaths.Count == 0)
            return false;


        if (saveProfile)
        {
            var updatedProfile = _currentProfile with
            {
                TrackedFiles = _currentProfile.TrackedFiles
                    .Where(entry => !deletedPaths.Contains(entry.Key))
                    .ToDictionary(entry => entry.Key, entry => entry.Value, _currentProfile.TrackedFiles.Comparer)
            };
            await _stateService.SaveProfileAsync(ProfilePath, updatedProfile);
            _currentProfile = updatedProfile;
        }

        return RemoveDeletedFilesFromTrackedList();
    }

    private void ShowMarkdown(string markdownContent)
    {
        var view = new MarkdownView
        {
            GenerateToc = true
        };
        view.LoadMarkdown(markdownContent);
        view.Show();
    }

    public void Shutdown()
    {
        foreach (var view in System.Windows.Application.Current.Windows.OfType<MarkdownView>().ToList())
        {
            view.Close();
        }
    }

    public bool CanToggleAllSelected() => TrackedFiles.Count > 0;

    private void ToggleAllSelected()
    {
        bool isSelected = !IsAllSelected.GetValueOrDefault();
        foreach (var file in TrackedFiles)
        {
            file.IsSelected = isSelected;
        }
        RaisePropertyChanged(nameof(IsAllSelected));
    }

    private bool CanBulkEditPackingMode()
    {
        return (!string.IsNullOrWhiteSpace(SearchText) ||
                SelectedPackingModeFilter.Value.HasValue || SelectedChangeTypeFilter.Value.HasValue) &&
               FilteredFilesCount > 0;
    }

    private void BulkEditPackingMode()
    {
        var filtered = FilteredFiles.Cast<FileChangeViewModel>().ToList();
        if (filtered.Count == 0)
            return;

        var firstMode = filtered[0].PackingMode;
        var vm = new BulkPackingModeEditVM(filtered.Count, firstMode);
        var dialog = new BulkPackingModeEdit
        {
            Owner = System.Windows.Application.Current.MainWindow,
            DataContext = vm
        };

        if (dialog.ShowDialog() == true)
        {
            foreach (var file in filtered)
                file.PackingMode = vm.SelectedMode;
        }
    }

    private void OnTrackedFilesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems != null)
        {
            foreach (FileChangeViewModel item in e.OldItems)
            {
                item.PropertyChanged -= OnFileItemPropertyChanged;
            }
        }

        if (e.NewItems != null)
        {
            foreach (FileChangeViewModel item in e.NewItems)
            {
                item.PropertyChanged += OnFileItemPropertyChanged;
            }
        }

        OnCollectionChanged(sender, e);
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RaisePropertyChanged(nameof(IsAllSelected));
        PackCommand.RaiseCanExecuteChanged();
        ToggleAllSelectedCommand.RaiseCanExecuteChanged();
        RemoveDeletedFilesCommand.RaiseCanExecuteChanged();
        BulkEditPackingModeCommand.RaiseCanExecuteChanged();
    }

    private void OnFileItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FileChangeViewModel.IsSelected))
        {
            RaisePropertyChanged(nameof(IsAllSelected));
            PackCommand.RaiseCanExecuteChanged();
        }
    }

    private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(TrackedFiles):
                PackCommand.RaiseCanExecuteChanged();
                ToggleAllSelectedCommand.RaiseCanExecuteChanged();
                RemoveDeletedFilesCommand.RaiseCanExecuteChanged();
                break;
        }
    }

    private void OnSelectedFilePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FileChangeViewModel.IsSelected))
        {
            RaisePropertyChanged(nameof(IsAllSelected));
            PackCommand.RaiseCanExecuteChanged();
        }
    }

    private async Task CheckForUpdatesAsync()
    {
        try
        {
            LatestRelease = await _releaseSource.GetGitHubReleaseAsync();
            if (LatestRelease != null && !string.IsNullOrEmpty(LatestRelease.TagName))
            {
                // Compare the current version with the latest release version
                Version currentVersion = new Version(_releaseSource.CurrentVersion);
                Version latestVersion = new Version(LatestRelease.TagName.TrimStart('v'));
                HasNewerVersion = latestVersion > currentVersion;
            }
        }
        catch (Exception ex)
        {
            // Handle exceptions (e.g., log them or show a message to the user)
        }
    }

    private void ShowAboutDialog()
    {
        var aboutDialog = new AboutDialog(_releaseSource);
        var app = System.Windows.Application.Current;
        if (app?.MainWindow != null)
        {
            aboutDialog.Owner = app.MainWindow;
        }
        aboutDialog.LoadHighResolutionIcon("pack://application:,,,/OzzContextGen.WPF;component/Assets/CtxGen-Icon-02-256.ico");
        aboutDialog.ShowDialog();
    }

    private bool CanEditExcludedFolders() => CanAnalyzeChanges();

    private void EditExcludedFolders()
    {
        var vm = new ExcludedFoldersEditVM(_currentProfile.ExcludedFolders);
        var dialog = new ExcludedFoldersEdit
        {
            Owner = System.Windows.Application.Current.MainWindow,
            DataContext = vm
        };

        if (dialog.ShowDialog() == true)
        {
            _currentProfile.ExcludedFolders = vm.Folders.ToList();
            SaveProfileCommand.RaiseCanExecuteChanged();
        }
    }
}
