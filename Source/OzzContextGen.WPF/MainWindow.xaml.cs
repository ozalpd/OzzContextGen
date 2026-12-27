using OzzContextGen.Core;
using OzzContextGen.Core.Models;
using OzzContextGen.i18n;
using OzzContextGen.WPF.Models;
using OzzContextGen.WPF.ViewModels;
using OzzMarkdown.Core.Models;
using System.Windows;

namespace OzzContextGen.WPF
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly AppSettings _appSettings = AppSettings.GetAppSettings();
        private MainViewModel _viewModel;
        private readonly string? _filePathToOpen;
        private readonly string[] _startupOptions;
        private bool _isLlmAndPromptsFocused = false;
        public MainWindow() : this(null) { }

        public MainWindow(string? filePathToOpen, string[]? startupOptions = null)
        {
            InitializeComponent();
            _filePathToOpen = filePathToOpen;
            _startupOptions = startupOptions ?? Array.Empty<string>();

            SourceInitialized += MainWindow_SourceInitialized;
            Closing += MainWindow_Closing;
        }

        private async void MainWindow_SourceInitialized(object? sender, EventArgs e)
        {
            SourceInitialized -= MainWindow_SourceInitialized;
            Title = $"OzzContextGen - LLM Context Packer - v{AppVersion.Version}";
            _viewModel = new MainViewModel();
            this.DataContext = _viewModel;
            _appSettings.MainWindowPosition.SetWindowPositions(this);
            _viewModel.PropertyChanged += OnPropertyChanged;

            if (!string.IsNullOrEmpty(_filePathToOpen))
            {
                if (!System.IO.File.Exists(_filePathToOpen) || !string.Equals(System.IO.Path.GetExtension(_filePathToOpen), ".ctxgen", StringComparison.OrdinalIgnoreCase))
                {
                    System.Windows.MessageBox.Show(
                            string.Format(LocalizedStrings.InvalidProfileFile, _filePathToOpen),
                                          LocalizedStrings.Error,
                                          MessageBoxButton.OK,
                                          MessageBoxImage.Error);
                    return;
                }

                try
                {
                    string? outputPath = null;
                    bool exitAfterPack = false;
                    bool ifNewer = false;
                    bool removeDeleted = false;
                    for (int i = 0; i < _startupOptions.Length; i++)
                    {
                        string option = _startupOptions[i];
                        if (option == "--exit-after-pack" && !exitAfterPack)
                        {
                            exitAfterPack = true;
                        }
                        else if ((option == "--if-newer" || option == "-d") && !ifNewer)
                        {
                            ifNewer = true;
                        }
                        else if (option == "--remove-deleted" && !removeDeleted)
                        {
                            removeDeleted = true;
                        }
                        else if ((option == "-o" || option == "-output" || option == "--output") && outputPath == null)
                        {
                            if (++i >= _startupOptions.Length || string.IsNullOrWhiteSpace(_startupOptions[i]) || _startupOptions[i].StartsWith('-'))
                                throw new ArgumentException(LocalizedStrings.SpecifyOutputPath);
                            outputPath = _startupOptions[i];
                        }
                        else
                        {
                            throw new ArgumentException($"{LocalizedStrings.UnknownParameter}: {option}");
                        }
                    }

                    if ((exitAfterPack || ifNewer || removeDeleted) && outputPath == null)
                        throw new ArgumentException(LocalizedStrings.SpecifyOutputPath);
                    if (outputPath != null && string.Equals(System.IO.Path.GetFullPath(outputPath), System.IO.Path.GetFullPath(_filePathToOpen), StringComparison.OrdinalIgnoreCase))
                        throw new ArgumentException(LocalizedStrings.OutputMatchesProfile);

                    _viewModel.ProfilePath = _filePathToOpen;
                    bool opened = await _viewModel.OpenProfile(showDialog: false);
                    if (outputPath != null)
                    {
                        if (!opened)
                        {
                            System.Windows.MessageBox.Show(_viewModel.StatusMessage, LocalizedStrings.Error, MessageBoxButton.OK, MessageBoxImage.Error);
                            return;
                        }

                        bool removedDeleted = removeDeleted && await _viewModel.RemoveDeletedFilesAsync(saveProfile: false);
                        if (!_viewModel.TrackedFiles.Any(f => f.IsSelected) && !removedDeleted)
                        {
                            System.Windows.MessageBox.Show(LocalizedStrings.NoFilesSelectedForPacking, LocalizedStrings.Error, MessageBoxButton.OK, MessageBoxImage.Error);
                            return;
                        }

                        if (ifNewer && !removedDeleted &&
                            !_viewModel.TrackedFiles.Any(f => f.IsSelected && f.Change == ChangeType.New) &&
                            !PackerEngine.NeedsPacking(outputPath,
                                _viewModel.TrackedFiles.Where(f => f.IsSelected && !f.IsDeleted).Select(f => f.AbsolutePath)))
                        {
                            _viewModel.StatusMessage = LocalizedStrings.OutputUpToDate;
                            if (exitAfterPack)
                                Close();
                            return;
                        }

                        bool packed = await _viewModel.PackContextAsync(outputPath, showPreview: !exitAfterPack, allowEmpty: removedDeleted);
                        if (!packed)
                        {
                            System.Windows.MessageBox.Show(_viewModel.StatusMessage, LocalizedStrings.Error, MessageBoxButton.OK, MessageBoxImage.Error);
                            return;
                        }
                        if (exitAfterPack)
                            Close();
                    }
                }
                catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException or NotSupportedException)
                {
                    System.Windows.MessageBox.Show(ex.Message, LocalizedStrings.Error, MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void OnPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainViewModel.SelectedFile))
            {
                if (_viewModel.SelectedFile != null && !_isLlmAndPromptsFocused)
                {
                    SelectedFileTab.IsSelected = true;
                }
            }
        }

        private void RecentProjectsLabel_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            cboRecentProjects.IsDropDownOpen = true;
            e.Handled = true;
        }

        private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            _viewModel.PropertyChanged -= OnPropertyChanged;
            if (DataContext is MainViewModel viewModel)
            {
                viewModel.Shutdown();
            }
            _appSettings.MainWindowPosition.GetWindowPositions(this);
            _appSettings.Save();
        }

        private void LlmAndPrompts_GotFocus(object sender, RoutedEventArgs e)
        {
            _isLlmAndPromptsFocused = true;
        }

        private async void LlmAndPrompts_LostFocus(object sender, RoutedEventArgs e)
        {
            await Task.Delay(200);
            _isLlmAndPromptsFocused = false;
        }
    }
}