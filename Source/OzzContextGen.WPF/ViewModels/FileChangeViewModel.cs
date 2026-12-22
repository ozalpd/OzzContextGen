using OzzContextGen.Core;
using OzzContextGen.Core.Helpers;
using OzzContextGen.Core.Models;
using OzzWpf.Core.ViewModels;
using System.IO;

namespace OzzContextGen.WPF.ViewModels
{
    public class FileChangeViewModel : AbstractViewModel
    {
        public FileChangeViewModel(FileChangeSummary summary)
        {
            _summary = summary;
        }

        private readonly FileChangeSummary _summary;

        public string RelativePath => _summary.RelativePath;
        public string AbsolutePath => _summary.AbsolutePath;
        public ChangeType Change => _summary.Change;
        public string ChangeType => _summary.Change.ToString();

        public string FileName => Path.GetFileName(_summary.RelativePath);

        public string FileSize => _summary.FileSize.ToFileSize();

        public string EstimatedTokens
        {
            get
            {
                if (_estimatedTokens == null)
                    _estimatedTokens = ComputeEstimatedTokens();
                return _estimatedTokens;
            }
        }
        private string? _estimatedTokens;

        private string ComputeEstimatedTokens()
        {
            if (PackingMode != PackingMode.FullPack || IsDeleted || !File.Exists(AbsolutePath))
                return "-";

            try
            {
                string content = File.ReadAllText(AbsolutePath);
                return TokenEstimator.EstimateTokens(content).ToString("N0");
            }
            catch
            {
                return "-";
            }
        }

        public long FileSizeInBytes => _summary.FileSize;

        public bool IsDeleted => _summary.Change == Core.Models.ChangeType.Deleted;

        public string ContextNote
        {
            get => _summary.ContextNote;
            set
            {
                _summary.ContextNote = value;
                RaisePropertyChanged(nameof(ContextNote));
            }
        }

        public PackingMode PackingMode
        {
            get => _summary.PackingMode;
            set
            {
                _summary.PackingMode = value;
                _estimatedTokens = null;
                RaisePropertyChanged(nameof(EstimatedTokens));
                RaisePropertyChanged(nameof(IsSelected));
                RaisePropertyChanged(nameof(PackingMode));
            }
        }

        public bool IsSelected
        {
            get => _summary.PackingMode > PackingMode.Excluded;
            set
            {
                if (value && _summary.PackingMode == PackingMode.Excluded)
                {
                    _summary.PackingMode = _summary.GetDefaultPackingMode();
                }
                else if (!value)
                {
                    _summary.PackingMode = PackingMode.Excluded;
                }

                _estimatedTokens = null;
                RaisePropertyChanged(nameof(EstimatedTokens));
                RaisePropertyChanged(nameof(IsSelected));
                RaisePropertyChanged(nameof(PackingMode));
            }
        }

        public FileContextEntry ToFileContextEntry()
        {
            return new FileContextEntry
            {
                RelativePath = RelativePath,
                LastWriteTime = File.GetLastWriteTime(AbsolutePath),
                FileHash = _summary.FileHash,
                FileSize = _summary.Change != Core.Models.ChangeType.Deleted
                         ? new FileInfo(AbsolutePath).Length : 0,
                PackingMode = PackingMode,
                ContextNote = ContextNote
            };
        }
    }
}
