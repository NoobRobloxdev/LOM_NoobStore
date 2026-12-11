using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace LOM_NoobStore
{
    // Plain data model with NO JSON attributes, so it works on .NET Framework 4.5.1
    // without System.Text.Json or any external package.
    public class AppItem : INotifyPropertyChanged
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Version { get; set; }
        public string? Category { get; set; }
        public string? Description { get; set; }
        public string? Icon { get; set; }
        public string? File { get; set; }
        public string? Url { get; set; }
        public string? InstallArgs { get; set; }
        public string? Type { get; set; }

        // Optional name used to detect an existing installation in the registry.
        public string? Detect { get; set; }

        // Optional per-app tile colour from the catalog (e.g. "#E64A19").
        public string? TileColor { get; set; }

        // Filled in from the Windows uninstall registry when the app is installed.
        public string? UninstallString { get; set; }
        public string? QuietUninstallString { get; set; }
        public string? InstallLocation { get; set; }

        // Resolved at runtime (local absolute path or server URL).
        public string? IconPath { get; set; }
        public string? SourcePath { get; set; }

        // Local installer size, shown in the preview.
        public string? SizeText { get; set; }

        // Metro tile background (computed from category / tile_color).
        public Brush? TileBrush { get; set; }

        private string _status = "Install";
        public string Status
        {
            get => _status;
            set { if (_status != value) { _status = value; Raise(); } }
        }

        private bool _isBusy;
        public bool IsBusy
        {
            get => _isBusy;
            set { if (_isBusy != value) { _isBusy = value; Raise(); Raise(nameof(CanInstall)); } }
        }

        private bool _isInstalled;
        public bool IsInstalled
        {
            get => _isInstalled;
            set { if (_isInstalled != value) { _isInstalled = value; Raise(); Raise(nameof(CanInstall)); Raise(nameof(CanUninstall)); } }
        }

        private bool _isDownloading;
        public bool IsDownloading
        {
            get => _isDownloading;
            set { if (_isDownloading != value) { _isDownloading = value; Raise(); Raise(nameof(CanCancel)); } }
        }

        private bool _isUninstalling;
        public bool IsUninstalling
        {
            get => _isUninstalling;
            set { if (_isUninstalling != value) { _isUninstalling = value; Raise(); } }
        }

        private double _progress;
        public double Progress
        {
            get => _progress;
            set { if (_progress != value) { _progress = value; Raise(); } }
        }

        private string _progressText = "";
        public string ProgressText
        {
            get => _progressText;
            set { if (_progressText != value) { _progressText = value; Raise(); } }
        }

        public bool CanInstall => !IsBusy;
        public bool CanUninstall => IsInstalled && !IsBusy;
        public bool CanCancel => IsDownloading;
        public string VersionLabel => string.IsNullOrEmpty(Version) ? "" : "v" + Version;

        public event PropertyChangedEventHandler? PropertyChanged;
        private void Raise([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
