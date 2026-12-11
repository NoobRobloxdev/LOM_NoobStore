using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace LOM_NoobStore
{
    public partial class MainWindow : Window
    {
        private AppSettings _settings = AppSettings.Load();
        private HttpClient _client;
        private SemaphoreSlim _downloadSemaphore;
        private DispatcherTimer? _refreshTimer;

        private readonly List<AppItem> _allApps = new List<AppItem>();
        private readonly Dictionary<AppItem, CancellationTokenSource> _downloads =
            new Dictionary<AppItem, CancellationTokenSource>();
        private readonly Dictionary<AppItem, Process> _activeProcesses =
            new Dictionary<AppItem, Process>();
        private readonly object _processLock = new object();

        private string _selectedCategory = "All Apps";
        private string _search = "";
        private string _viewMode = "Tiles";
        private bool _loading;

        public MainWindow()
        {
            InitializeComponent();

            // Modern catalogs use HTTPS. .NET Framework 4.5.1 needs an explicit
            // opt-in for TLS 1.2 on older Windows versions.
#if NET451
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { /* keep the platform default */ }
#endif

            _viewMode = string.IsNullOrEmpty(_settings.ViewMode) ? "Tiles" : _settings.ViewMode;
            _selectedCategory = string.IsNullOrEmpty(_settings.DefaultCategory)
                ? "All Apps" : _settings.DefaultCategory!;

            _client = CreateClient();
            _downloadSemaphore = new SemaphoreSlim(
                Math.Max(1, _settings.MaxConcurrentDownloads),
                Math.Max(1, _settings.MaxConcurrentDownloads));

            UpdateViewToggleVisuals();
            ConfigureRefreshTimer();
            UpdateAccountChip();

            Loaded += async (s, e) => await LoadCatalogAsync();
        }

        private HttpClient CreateClient()
        {
            return new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(Math.Max(5, _settings.ServerTimeoutSeconds))
            };
        }

        private void ConfigureRefreshTimer()
        {
            if (_refreshTimer != null)
            {
                _refreshTimer.Stop();
                _refreshTimer = null;
            }
            if (_settings.AutoRefreshMinutes > 0)
            {
                _refreshTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMinutes(_settings.AutoRefreshMinutes)
                };
                _refreshTimer.Tick += async (s, e) =>
                {
                    if (_settings.Mode == "Server") await LoadCatalogAsync();
                };
                _refreshTimer.Start();
            }
        }

        // ---------- Catalog loading (local-first, optional server) ----------

        private async Task LoadCatalogAsync()
        {
            if (_loading) return;
            _loading = true;
            StatusText.Text = "Loading catalog...";
            DetailOverlay.Visibility = Visibility.Collapsed;
            _allApps.Clear();

            try
            {
                if (_settings.Mode == "Server")
                {
                    try
                    {
                        await LoadServerAsync();
                    }
                    catch (Exception ex)
                    {
                        if (_settings.FallbackToLocal && TryLoadLocal())
                            StatusText.Text = "Server offline - local library";
                        else
                            throw new InvalidOperationException(
                                "Could not load the server catalog: " + ex.Message, ex);
                    }
                }
                else
                {
                    LoadLocal();
                }

                BuildCategories();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                StatusText.Text = _settings.Mode == "Server" ? "Server offline" : "Catalog error";
                AppsListView.ItemsSource = null;
                TileView.ItemsSource = null;
                HeaderText.Text = "Not connected";
                SubHeaderText.Text = ex.Message;
            }
            finally
            {
                _loading = false;
            }
        }

        private async Task LoadServerAsync()
        {
            string baseUrl = (_settings.ServerBaseUrl ?? "").TrimEnd('/');
            if (string.IsNullOrEmpty(baseUrl))
                throw new InvalidOperationException("Server URL is not configured. Open Settings.");

            string json = await _client.GetStringAsync(baseUrl + "/metadata.json");
            var apps = CatalogParser.ParseApps(json);
            if (apps.Count == 0)
                throw new InvalidOperationException("The server catalog contains no apps.");

            foreach (var a in apps)
            {
                PrepareApp(a,
                    ResolveUrl(baseUrl, a.Icon),
                    !string.IsNullOrEmpty(a.Url) ? a.Url : ResolveUrl(baseUrl, a.File),
                    local: false);
                _allApps.Add(a);
            }
            StatusText.Text = "Connected - " + baseUrl;
        }

        private void LoadLocal()
        {
            string root = FindStoreRoot();
            string metaPath = Path.Combine(root, "metadata.json");
            if (!File.Exists(metaPath))
                throw new FileNotFoundException(
                    "metadata.json was not found next to the app or in a parent folder.", metaPath);

            var apps = CatalogParser.ParseApps(File.ReadAllText(metaPath));
            if (apps.Count == 0)
                throw new InvalidOperationException("metadata.json contains no apps.");

            foreach (var a in apps)
            {
                // Prefer the bundled installer. If it is not present (catalog-only
                // entries, e.g. popular apps downloaded on demand), use the remote URL.
                string? source = ResolveLocal(root, a.File);
                bool localFile = !string.IsNullOrEmpty(source) &&
                                 !source!.StartsWith("http", StringComparison.OrdinalIgnoreCase) &&
                                 File.Exists(source);
                if (!localFile && !string.IsNullOrWhiteSpace(a.Url))
                    source = a.Url!.Trim();

                PrepareApp(a, ResolveLocal(root, a.Icon), source, local: true);
                _allApps.Add(a);
            }
            StatusText.Text = "Local library - " + _allApps.Count + " apps";
        }

        private bool TryLoadLocal()
        {
            try { LoadLocal(); return true; }
            catch { _allApps.Clear(); return false; }
        }

        private void PrepareApp(AppItem a, string? iconPath, string? sourcePath, bool local)
        {
            a.IconPath = iconPath;
            a.SourcePath = sourcePath;
            a.TileBrush = TilePalette.Get(a);

            if (local)
            {
                try
                {
                    if (!string.IsNullOrEmpty(a.SourcePath) &&
                        a.SourcePath!.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    {
                        a.SizeText = "Remote download (needs internet)";
                    }
                    else if (!string.IsNullOrEmpty(a.SourcePath) && File.Exists(a.SourcePath))
                    {
                        a.SizeText = FormatSize(new FileInfo(a.SourcePath).Length);
                    }
                }
                catch { /* ignore */ }
            }
            else if (string.IsNullOrEmpty(a.SizeText))
            {
                a.SizeText = string.IsNullOrEmpty(a.Url) ? "From server" : "Remote download";
            }

            string detect = string.IsNullOrWhiteSpace(a.Detect) ? (a.Name ?? "") : a.Detect!;
            var entry = InstallationDetector.Find(detect);
            a.IsInstalled = InstalledStore.Contains(a.Id) || entry != null;
            if (entry != null)
            {
                a.UninstallString = entry.UninstallString;
                a.QuietUninstallString = entry.QuietUninstallString;
                a.InstallLocation = entry.InstallLocation;
            }
            if (a.IsInstalled)
            {
                a.Status = "Installed";
                a.Progress = 100;
            }
        }

        private static string BaseDirectory => AppDomain.CurrentDomain.BaseDirectory;

        private static string FindStoreRoot()
        {
            try
            {
                var dir = new DirectoryInfo(BaseDirectory);
                for (int i = 0; i < 8 && dir != null; i++)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "metadata.json")))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }
            catch { /* ignore */ }
            return BaseDirectory;
        }

        private static string? ResolveLocal(string root, string? rel)
        {
            if (string.IsNullOrWhiteSpace(rel)) return null;
            if (rel!.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return rel;
            return Path.GetFullPath(Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar)));
        }

        private static string? ResolveUrl(string baseUrl, string? rel)
        {
            if (string.IsNullOrWhiteSpace(rel)) return null;
            if (rel!.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return rel;
            return baseUrl.TrimEnd('/') + "/" + rel!.TrimStart('/');
        }

        // ---------- Sidebar categories ----------

        private void BuildCategories()
        {
            CategoriesPanel.Children.Clear();
            var cats = new List<string> { "All Apps" };
            cats.AddRange(_allApps
                .Select(a => a.Category)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c!)
                .Distinct()
                .OrderBy(c => c));

            if (_allApps.Any(a => a.IsInstalled))
                cats.Add("Installed");

            if (!cats.Contains(_selectedCategory))
                _selectedCategory = "All Apps";

            foreach (var c in cats)
                AddCategoryButton(c);
        }

        private void AddCategoryButton(string name)
        {
            bool selected = name == _selectedCategory;
            var accent = (Brush)FindResource("Brush.Accent");
            var onAccent = (Brush)FindResource("Brush.OnAccent");
            var muted = (Brush)FindResource("Brush.SidebarMuted");

            var btn = new Button
            {
                Content = name,
                Tag = name,
                Height = 44,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(25, 0, 0, 0),
                Background = selected ? accent : Brushes.Transparent,
                Foreground = selected ? onAccent : muted,
                BorderThickness = new Thickness(0),
                FontSize = 16,
                FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal,
                Cursor = Cursors.Hand
            };
            btn.Click += CategoryButton_Click;
            CategoriesPanel.Children.Add(btn);
        }

        private void CategoryButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is string name)
            {
                _selectedCategory = name;
                if (_settings.RememberLastCategory)
                {
                    _settings.DefaultCategory = name;
                    _settings.Save();
                }
                BuildCategories();
                ApplyFilter();
            }
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _search = SearchBox.Text ?? "";
            ApplyFilter();
        }

        private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            await LoadCatalogAsync();
        }

        private async void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            await OpenSettingsAsync("Catalog");
        }

        private async void AccountButton_Click(object sender, RoutedEventArgs e)
        {
            await OpenSettingsAsync("Account");
        }

        private async Task OpenSettingsAsync(string section)
        {
            var win = new SettingsWindow(_settings.Clone(), section) { Owner = this };
            bool applied = win.ShowDialog() == true;

            // Account changes are saved immediately by the account panel, so the
            // sidebar chip is refreshed even when the user closes with Cancel.
            UpdateAccountChip();

            if (applied)
            {
                _settings = win.Result;
                _settings.Save();
                ThemeManager.Apply(_settings);

                try { _client.Dispose(); } catch { }
                _client = CreateClient();
                _downloadSemaphore = new SemaphoreSlim(
                    Math.Max(1, _settings.MaxConcurrentDownloads),
                    Math.Max(1, _settings.MaxConcurrentDownloads));

                ConfigureRefreshTimer();
                UpdateViewToggleVisuals();
                await LoadCatalogAsync();
            }
        }

        // ---------- Optional local account chip ----------

        private void UpdateAccountChip()
        {
            var account = AccountStore.Load();
            if (account != null && account.SignedIn)
            {
                AccountNameText.Text = string.IsNullOrWhiteSpace(account.DisplayName)
                    ? "Signed in" : account.DisplayName;
                AccountSubText.Text = string.IsNullOrWhiteSpace(account.Email)
                    ? "Local account" : account.Email;
                AccountInitialText.Text = InitialOf(account.DisplayName);
                AccountAvatarBrush.ImageSource = LoadImageSafe(account.AvatarPath);
            }
            else if (account != null)
            {
                AccountNameText.Text = "Signed out";
                AccountSubText.Text = "Click to sign in";
                AccountInitialText.Text = InitialOf(account.DisplayName);
                AccountAvatarBrush.ImageSource = LoadImageSafe(account.AvatarPath);
            }
            else
            {
                AccountNameText.Text = "Guest";
                AccountSubText.Text = "No account - click to sign up";
                AccountInitialText.Text = "?";
                AccountAvatarBrush.ImageSource = null;
            }
            AccountInitialText.Visibility = AccountAvatarBrush.ImageSource == null
                ? Visibility.Visible : Visibility.Collapsed;
        }

        private static string InitialOf(string? name)
        {
            string s = (name ?? "").Trim();
            return s.Length == 0 ? "?" : s.Substring(0, 1).ToUpperInvariant();
        }

        internal static ImageSource? LoadImageSafe(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            try
            {
                if (!File.Exists(path)) return null;
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(path!, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        private void ApplyFilter()
        {
            IEnumerable<AppItem> list = _allApps;

            if (_selectedCategory == "Installed")
                list = list.Where(a => a.IsInstalled);
            else if (_selectedCategory != "All Apps")
                list = list.Where(a => a.Category == _selectedCategory);

            if (!string.IsNullOrWhiteSpace(_search))
            {
                string q = _search.Trim();
                list = list.Where(a =>
                    (a.Name ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (a.Description ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (a.Category ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            var result = list.ToList();
            AppsListView.ItemsSource = result;

            var grouped = new ListCollectionView(result);
            grouped.GroupDescriptions.Add(new PropertyGroupDescription("Category"));
            TileView.ItemsSource = grouped;

            if (_selectedCategory == "All Apps") HeaderText.Text = "Top Downloads";
            else if (_selectedCategory == "Installed") HeaderText.Text = "Installed Apps";
            else HeaderText.Text = _selectedCategory;

            int installed = result.Count(a => a.IsInstalled);
            string source = _settings.Mode == "Server" ? "server catalog" : "local catalog";
            SubHeaderText.Text = result.Count + " app(s) - " + installed + " installed - " + source;
        }

        // ---------- Tiles / list view toggle ----------

        private void TilesViewButton_Click(object sender, RoutedEventArgs e) => SetViewMode("Tiles");
        private void ListViewButton_Click(object sender, RoutedEventArgs e) => SetViewMode("List");

        private void SetViewMode(string mode)
        {
            _viewMode = mode;
            _settings.ViewMode = mode;
            _settings.Save();
            UpdateViewToggleVisuals();
        }

        private void UpdateViewToggleVisuals()
        {
            bool tiles = !string.Equals(_viewMode, "List", StringComparison.OrdinalIgnoreCase);
            var accent = (Brush)FindResource("Brush.Accent");
            var onAccent = (Brush)FindResource("Brush.OnAccent");
            var text = (Brush)FindResource("Brush.Text");

            if (TilesViewButton != null)
            {
                TilesViewButton.Background = tiles ? accent : Brushes.Transparent;
                TilesViewButton.Foreground = tiles ? onAccent : text;
            }
            if (ListViewButton != null)
            {
                ListViewButton.Background = tiles ? Brushes.Transparent : accent;
                ListViewButton.Foreground = tiles ? text : onAccent;
            }
            if (TileScroll != null)
                TileScroll.Visibility = tiles ? Visibility.Visible : Visibility.Collapsed;
            if (ListScroll != null)
                ListScroll.Visibility = tiles ? Visibility.Collapsed : Visibility.Visible;
        }

        // ---------- App preview overlay ----------

        private void AppRow_Click(object sender, MouseButtonEventArgs e)
        {
            if (FindAncestor<Button>(e.OriginalSource as DependencyObject) != null)
                return; // ignore clicks that land on the Install / Cancel button

            if (sender is FrameworkElement fe && fe.DataContext is AppItem app)
            {
                DetailCard.DataContext = app;
                DetailOverlay.Visibility = Visibility.Visible;
            }
        }

        private void DetailClose_Click(object sender, RoutedEventArgs e)
        {
            DetailOverlay.Visibility = Visibility.Collapsed;
        }

        private static T? FindAncestor<T>(DependencyObject? d) where T : DependencyObject
        {
            while (d != null)
            {
                if (d is T t) return t;
                d = VisualTreeHelper.GetParent(d);
            }
            return null;
        }

        // ---------- Install flow ----------

        private async void InstallButton_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button button) || !(button.DataContext is AppItem app))
                return;
            if (app.IsBusy || app.IsInstalled) return;

            if (_settings.ConfirmBeforeInstall)
            {
                var answer = MessageBox.Show(
                    "Install " + app.Name + " now?",
                    "LOM_Noob Store", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes) return;
            }

            app.IsBusy = true;
            app.Progress = 0;
            app.ProgressText = "";
            app.Status = "Preparing...";

            var cts = new CancellationTokenSource();
            _downloads[app] = cts;
            string? downloadedPath = null;
            bool remote = false;

            try
            {
                bool isRemote = !string.IsNullOrEmpty(app.SourcePath) &&
                                app.SourcePath!.StartsWith("http", StringComparison.OrdinalIgnoreCase);
                remote = isRemote;
                string installerPath;

                if (isRemote)
                {
                    app.IsDownloading = true;
                    app.Status = "Downloading...";
                    installerPath = await DownloadAsync(app, app.SourcePath!, cts.Token);
                    downloadedPath = installerPath;
                    app.IsDownloading = false;

                    if (_settings.OpenFolderAfterDownload)
                        OpenFolderSelect(installerPath);
                }
                else
                {
                    installerPath = app.SourcePath ?? "";
                    if (string.IsNullOrEmpty(installerPath) || !File.Exists(installerPath))
                        throw new FileNotFoundException(
                            "The installer file is missing. Put it in the 'apps' folder.");
                    app.Progress = 100;
                    app.ProgressText = "Starting installer...";
                }

                string type = (app.Type ?? "").ToLowerInvariant();
                bool portable = type == "jar" || type == "zip" || type == "portable";
                app.Status = portable ? "Opening..." : "Installing...";
                app.ProgressText = portable
                    ? "Opening file..."
                    : (_settings.SilentInstall ? "Running silently..." : "Waiting for setup...");
                await RunInstallerAsync(installerPath, app, cts.Token);
                cts.Token.ThrowIfCancellationRequested();

                app.Status = portable ? "Opened" : "Installed";
                app.Progress = 100;
                app.ProgressText = portable ? "Portable / manual launch" : "";
                app.IsInstalled = true;
                InstalledStore.Mark(app.Id);

                if (remote && downloadedPath != null && !_settings.KeepInstaller)
                    TryDelete(downloadedPath);

                BuildCategories();

                if (_settings.AutoClosePreview &&
                    DetailOverlay.Visibility == Visibility.Visible &&
                    ReferenceEquals(DetailCard.DataContext, app))
                {
                    DetailOverlay.Visibility = Visibility.Collapsed;
                }
            }
            catch (OperationCanceledException)
            {
                app.Status = "Install";
                app.Progress = 0;
                app.ProgressText = "Cancelled";
                if (remote && downloadedPath != null) TryDelete(downloadedPath);
            }
            catch (Win32Exception)
            {
                app.Status = "Retry";
                app.ProgressText = "";
                MessageBox.Show("The installation was cancelled (administrator approval declined).",
                    "LOM_Noob Store", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                app.Status = "Retry";
                app.ProgressText = "";
                MessageBox.Show("Failed to install " + app.Name + ":\n\n" + ex.Message,
                    "LOM_Noob Store", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                app.IsDownloading = false;
                app.IsBusy = false;
                _downloads.Remove(app);
                cts.Dispose();
            }
        }

        private void CancelOperation_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.DataContext is AppItem app)
            {
                try
                {
                    if (_downloads.TryGetValue(app, out var cts)) cts.Cancel();

                    Process? proc = null;
                    lock (_processLock) _activeProcesses.TryGetValue(app, out proc);
                    if (proc != null) KillProcessTree(proc);

                    app.Status = "Cancelling...";
                    if (!app.IsDownloading) app.ProgressText = "Cancelling...";
                }
                catch { /* already finished */ }
            }
            e.Handled = true;
        }

        // ---------- Uninstall flow ----------

        private async void UninstallButton_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button button) || !(button.DataContext is AppItem app))
                return;
            if (app.IsBusy || !app.IsInstalled) return;

            if (_settings.ConfirmBeforeUninstall)
            {
                var answer = MessageBox.Show(
                    "Uninstall " + app.Name + "?\n\nThis runs the app's own uninstaller.",
                    "LOM_Noob Store", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes) return;
            }

            string detect = string.IsNullOrWhiteSpace(app.Detect) ? (app.Name ?? "") : app.Detect!;
            var entry = InstallationDetector.Find(detect);
            if (entry == null)
                entry = new UninstallEntry
                {
                    DisplayName = app.Name ?? "",
                    UninstallString = app.UninstallString ?? "",
                    QuietUninstallString = app.QuietUninstallString ?? ""
                };

            if (string.IsNullOrWhiteSpace(entry.UninstallString) &&
                string.IsNullOrWhiteSpace(entry.QuietUninstallString))
            {
                if (MessageBox.Show(
                        "No uninstaller was found for " + app.Name + ".\n\n" +
                        "It may be a portable app. Remove it from the store's installed list anyway?",
                        "LOM_Noob Store", MessageBoxButton.YesNo, MessageBoxImage.Question)
                    == MessageBoxResult.Yes)
                {
                    InstalledStore.Remove(app.Id);
                    app.IsInstalled = false;
                    app.Status = "Install";
                    app.Progress = 0;
                    app.ProgressText = "";
                    BuildCategories();
                    ApplyFilter();
                }
                return;
            }

            app.IsBusy = true;
            app.IsUninstalling = true;
            app.Progress = 0;
            app.ProgressText = "";
            app.Status = "Uninstalling...";

            var cts = new CancellationTokenSource();
            _downloads[app] = cts;

            try
            {
                await RunUninstallerAsync(entry, app, cts.Token);
                cts.Token.ThrowIfCancellationRequested();

                InstalledStore.Remove(app.Id);
                bool stillInstalled = InstallationDetector.IsInstalled(detect);
                app.IsInstalled = stillInstalled;
                app.Status = stillInstalled ? "Installed" : "Install";
                app.Progress = stillInstalled ? 100 : 0;
                app.ProgressText = stillInstalled ? "Uninstall did not complete" : "Uninstalled";

                if (!stillInstalled)
                {
                    app.UninstallString = null;
                    app.QuietUninstallString = null;
                    app.InstallLocation = null;
                }
                BuildCategories();
                ApplyFilter();
            }
            catch (OperationCanceledException)
            {
                app.Status = app.IsInstalled ? "Installed" : "Install";
                app.ProgressText = "Uninstall cancelled";
                app.Progress = app.IsInstalled ? 100 : 0;
            }
            catch (Win32Exception)
            {
                app.Status = app.IsInstalled ? "Installed" : "Install";
                app.ProgressText = "";
                MessageBox.Show("The uninstall was cancelled (administrator approval declined).",
                    "LOM_Noob Store", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                app.Status = app.IsInstalled ? "Installed" : "Install";
                app.ProgressText = "";
                MessageBox.Show("Failed to uninstall " + app.Name + ":\n\n" + ex.Message,
                    "LOM_Noob Store", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                app.IsUninstalling = false;
                app.IsBusy = false;
                _downloads.Remove(app);
                cts.Dispose();
            }
        }

        private async Task RunUninstallerAsync(UninstallEntry entry, AppItem app, CancellationToken token)
        {
            string command = _settings.SilentUninstall && !string.IsNullOrWhiteSpace(entry.QuietUninstallString)
                ? entry.QuietUninstallString!
                : entry.UninstallString!;
            command = command.Trim();
            if (command.Length == 0)
                command = entry.QuietUninstallString!;

            var psi = new ProcessStartInfo("cmd.exe", "/c " + command)
            {
                UseShellExecute = true,
                WorkingDirectory = string.IsNullOrWhiteSpace(entry.InstallLocation)
                    ? Environment.SystemDirectory
                    : entry.InstallLocation
            };

            if (_settings.RequireAdmin)
                psi.Verb = "runas";

            await RunTrackedProcessAsync(psi, app, token);
        }

        private async Task<string> DownloadAsync(AppItem app, string url, CancellationToken token)
        {
            await _downloadSemaphore.WaitAsync(token);
            string part = "";
            try
            {
                string folder = _settings.ResolveDownloadFolder();
                string dest;

                using (var resp = await _client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token))
                {
                    resp.EnsureSuccessStatusCode();
                    long? total = resp.Content.Headers.ContentLength;

                    string fileName = GuessFileName(app, url, resp);
                    dest = Path.Combine(folder, fileName);
                    part = dest + ".part";

                    using (var input = await resp.Content.ReadAsStreamAsync())
                    using (var output = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        byte[] buffer = new byte[81920];
                        long read = 0;
                        long lastRead = 0;
                        double lastTime = 0;
                        int maxKbps = _settings.MaxDownloadSpeedKBps;
                        var sw = Stopwatch.StartNew();

                        app.Progress = 0;
                        app.ProgressText = total.HasValue && total.Value > 0
                            ? "0% - " + FormatSizeShort(0) + "/" + FormatSizeShort(total.Value)
                            : "Starting download...";

                        int n;
                        while ((n = await input.ReadAsync(buffer, 0, buffer.Length, token)) > 0)
                        {
                            token.ThrowIfCancellationRequested();
                            await output.WriteAsync(buffer, 0, n, token);
                            read += n;

                            double elapsed = sw.Elapsed.TotalSeconds;
                            if (elapsed - lastTime >= 0.25)
                            {
                                double speed = (read - lastRead) / Math.Max(0.001, elapsed - lastTime);
                                app.Progress = total.HasValue && total.Value > 0
                                    ? read * 100.0 / total.Value
                                    : Math.Min(95.0, read / 1048576.0 * 10.0);
                                app.ProgressText = (total.HasValue && total.Value > 0
                                        ? ((int)Math.Min(100, read * 100.0 / total.Value)) + "% - "
                                        : "")
                                    + FormatSizeShort(read)
                                    + (total.HasValue && total.Value > 0 ? "/" + FormatSizeShort(total.Value) : "")
                                    + " - " + FormatSpeedShort(speed);
                                lastRead = read;
                                lastTime = elapsed;
                            }

                            if (maxKbps > 0)
                            {
                                double expected = read / (maxKbps * 1024.0);
                                double actual = sw.Elapsed.TotalSeconds;
                                if (expected > actual)
                                    await Task.Delay((int)((expected - actual) * 1000), token);
                            }
                        }
                    }
                }

                if (File.Exists(dest)) File.Delete(dest);
                File.Move(part, dest);
                app.Progress = 100;
                app.ProgressText = "Download complete";
                return dest;
            }
            catch
            {
                if (!string.IsNullOrEmpty(part)) TryDelete(part);
                throw;
            }
            finally
            {
                _downloadSemaphore.Release();
            }
        }

        private static string GuessFileName(AppItem app, string url, HttpResponseMessage resp)
        {
            string fileName = "";
            try
            {
                var cd = resp.Content.Headers.ContentDisposition;
                if (cd != null && !string.IsNullOrWhiteSpace(cd.FileName))
                    fileName = cd.FileName!.Trim().Trim('"');
            }
            catch { /* header missing */ }

            if (string.IsNullOrWhiteSpace(fileName))
            {
                try { fileName = Path.GetFileName(new Uri(url).AbsolutePath); }
                catch { fileName = ""; }
            }

            var invalid = Path.GetInvalidFileNameChars();
            var sb = new System.Text.StringBuilder(fileName ?? "");
            for (int i = 0; i < sb.Length; i++)
                if (Array.IndexOf(invalid, sb[i]) >= 0) sb[i] = '_';
            fileName = sb.ToString().Trim().Trim('.');

            if (string.IsNullOrWhiteSpace(fileName)) fileName = app.Id ?? "installer";

            if (string.IsNullOrEmpty(Path.GetExtension(fileName)))
            {
                string ext = ExtensionFor(app, resp.Content.Headers.ContentType?.MediaType);
                if (ext.Length > 0) fileName += ext;
            }
            return fileName;
        }

        private static string ExtensionFor(AppItem app, string? mediaType)
        {
            string type = (app.Type ?? "").ToLowerInvariant();
            if (type == "msi") return ".msi";
            if (type == "jar") return ".jar";
            if (type == "zip") return ".zip";

            string mt = (mediaType ?? "").ToLowerInvariant();
            if (mt.Contains("msi") || mt.Contains("msdownload")) return ".msi";
            if (mt.Contains("zip")) return ".zip";
            if (mt.Contains("java-archive")) return ".jar";
            return ".exe";
        }

        private async Task RunInstallerAsync(string path, AppItem app, CancellationToken token)
        {
            string type = (app.Type ?? "").ToLowerInvariant();
            bool isMsi = type == "msi" || path.EndsWith(".msi", StringComparison.OrdinalIgnoreCase);
            bool isCmd = path.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase)
                         || path.EndsWith(".bat", StringComparison.OrdinalIgnoreCase);
            bool isJar = type == "jar" || path.EndsWith(".jar", StringComparison.OrdinalIgnoreCase);
            bool isArchive = type == "zip" || type == "portable"
                         || path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);

            ProcessStartInfo psi;
            if (isMsi)
            {
                string args = _settings.SilentInstall
                    ? "/i \"" + path + "\" /qn /norestart"
                    : "/i \"" + path + "\" /qb /norestart";
                psi = new ProcessStartInfo("msiexec.exe", args)
                {
                    UseShellExecute = true
                };
            }
            else if (isCmd)
            {
                string args = "/c \"" + path + "\" " + (_settings.SilentInstall ? (app.InstallArgs ?? "") : "");
                psi = new ProcessStartInfo("cmd.exe", args.Trim())
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(path) ?? ""
                };
            }
            else if (isJar)
            {
                // Run a Java jar (requires Java installed). Falls back to opening the folder.
                string javaw = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Java", "jre", "bin", "javaw.exe");
                string exe = File.Exists(javaw) ? javaw : "javaw.exe";
                psi = new ProcessStartInfo(exe, "-jar \"" + path + "\"")
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(path) ?? ""
                };
            }
            else if (isArchive)
            {
                // Portable archive: open containing folder so the user can extract/run it.
                psi = new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"")
                {
                    UseShellExecute = true
                };
            }
            else
            {
                string args = _settings.SilentInstall ? (app.InstallArgs ?? "") : "";
                psi = new ProcessStartInfo(path, args)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(path) ?? ""
                };
            }

            if (_settings.RequireAdmin && !isArchive)
                psi.Verb = "runas";

            await RunTrackedProcessAsync(psi, app, token);
        }

        // Starts an installer/uninstaller and tracks the process so the Cancel
        // button can stop it. Also aborts immediately when the token is cancelled.
        private async Task RunTrackedProcessAsync(ProcessStartInfo psi, AppItem app, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();

            await Task.Run(() =>
            {
                using (var p = Process.Start(psi))
                {
                    if (p == null) return;
                    lock (_processLock) _activeProcesses[app] = p;
                    try
                    {
                        using (token.Register(() => KillProcessTree(p)))
                            p.WaitForExit();
                    }
                    finally
                    {
                        lock (_processLock) _activeProcesses.Remove(app);
                    }
                }
            });

            token.ThrowIfCancellationRequested();
        }

        // ---------- Window close ----------

        protected override void OnClosing(CancelEventArgs e)
        {
            bool busy = _allApps.Any(a => a.IsBusy);
            if (busy && _settings.WarnBeforeExit)
            {
                var answer = MessageBox.Show(
                    "Downloads or installations are still running.\n\n" +
                    "Close the store anyway and cancel them?",
                    "LOM_Noob Store", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (answer != MessageBoxResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
            }

            if (busy)
            {
                foreach (var cts in _downloads.Values.ToList())
                {
                    try { cts.Cancel(); } catch { }
                }
                lock (_processLock)
                {
                    foreach (var proc in _activeProcesses.Values.ToList())
                        KillProcessTree(proc);
                }
            }

            base.OnClosing(e);
        }

        private static void OpenFolderSelect(string path)
        {
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"")
                {
                    UseShellExecute = true
                });
            }
            catch { /* opening the folder is best effort */ }
        }

        private static void KillProcessTree(Process p)
        {
            try
            {
                if (p.HasExited) return;
                Process.Start(new ProcessStartInfo("taskkill.exe", "/PID " + p.Id + " /T /F")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
            }
            catch { /* best effort */ }

            try { if (!p.HasExited) p.Kill(); } catch { /* best effort */ }
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }

        private static string FormatSize(long bytes)
        {
            if (bytes >= 1024L * 1024 * 1024) return (bytes / 1073741824.0).ToString("0.00") + " GB";
            if (bytes >= 1024L * 1024) return (bytes / 1048576.0).ToString("0.0") + " MB";
            if (bytes >= 1024) return (bytes / 1024.0).ToString("0") + " KB";
            return bytes + " B";
        }

        private static string FormatSizeShort(long bytes)
        {
            if (bytes >= 1024L * 1024 * 1024) return (bytes / 1073741824.0).ToString("0.#") + "G";
            if (bytes >= 1024L * 1024) return (bytes / 1048576.0).ToString("0.#") + "M";
            if (bytes >= 1024) return (bytes / 1024.0).ToString("0") + "K";
            return bytes + "B";
        }

        private static string FormatSpeedShort(double bytesPerSecond)
        {
            if (bytesPerSecond >= 1024 * 1024) return (bytesPerSecond / 1048576.0).ToString("0.#") + "M/s";
            if (bytesPerSecond >= 1024) return (bytesPerSecond / 1024.0).ToString("0") + "K/s";
            return bytesPerSecond.ToString("0") + "B/s";
        }
    }
}
