using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace LOM_NoobStore
{
    public partial class SettingsWindow : Window
    {
        public AppSettings Result { get; private set; }
        private readonly AppSettings _original;
        private UserAccount? _account;
        private string? _pendingAvatarPath;
        private bool _pendingAvatarCleared;
        private string _section = "Catalog";

        public SettingsWindow(AppSettings settings, string initialSection = "Catalog")
        {
            InitializeComponent();

            _original = settings.Clone();
            Result = settings.Clone();
            _account = AccountStore.Load();

            ApplySettingsToUi(settings);
            UpdateModeUi();
            UpdateAccountUi();
            UpdateAbout();
            ShowSection(initialSection);
        }

        // ---------- Section navigation ----------

        private void Nav_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is string tag)
                ShowSection(tag);
        }

        private void ShowSection(string section)
        {
            _section = section;
            AccountPanel.Visibility = Hidden("Account", section);
            CatalogPanel.Visibility = Hidden("Catalog", section);
            DownloadsPanel.Visibility = Hidden("Downloads", section);
            InstallationPanel.Visibility = Hidden("Installation", section);
            AppearancePanel.Visibility = Hidden("Appearance", section);
            BehaviourPanel.Visibility = Hidden("Behaviour", section);
            AboutPanel.Visibility = Hidden("About", section);

            var accent = (Brush)FindResource("Brush.Accent");
            var onAccent = (Brush)FindResource("Brush.OnAccent");
            var text = (Brush)FindResource("Brush.Text");

            foreach (var pair in new[] {
                new { Button = NavAccount, Key = "Account" },
                new { Button = NavCatalog, Key = "Catalog" },
                new { Button = NavDownloads, Key = "Downloads" },
                new { Button = NavInstallation, Key = "Installation" },
                new { Button = NavAppearance, Key = "Appearance" },
                new { Button = NavBehaviour, Key = "Behaviour" },
                new { Button = NavAbout, Key = "About" } })
            {
                bool selected = pair.Key.Equals(section, StringComparison.OrdinalIgnoreCase);
                pair.Button.Background = selected ? accent : Brushes.Transparent;
                pair.Button.Foreground = selected ? onAccent : text;
                pair.Button.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }

        private static Visibility Hidden(string panel, string current)
            => panel.Equals(current, StringComparison.OrdinalIgnoreCase)
                ? Visibility.Visible : Visibility.Collapsed;

        // ---------- Load / reset settings into the controls ----------

        private void ApplySettingsToUi(AppSettings settings)
        {
            if (settings.Mode == "Server") ServerRadio.IsChecked = true;
            else LocalRadio.IsChecked = true;

            ServerUrlBox.Text = settings.ServerBaseUrl ?? "";
            SelectTag(TimeoutBox, settings.ServerTimeoutSeconds.ToString());
            FallbackBox.IsChecked = settings.FallbackToLocal;

            AccountSyncEnabledBox.IsChecked = settings.AccountSyncEnabled;
            AccountSyncUrlBox.Text = settings.AccountSyncUrl ?? "";
            AccountSyncTokenBox.Password = settings.AccountSyncToken ?? "";
            AccountAutoUploadBox.IsChecked = settings.AccountAutoUpload;
            AccountRequireHttpsBox.IsChecked = settings.AccountRequireHttps;

            DownloadFolderBox.Text = settings.DownloadFolder ?? "";
            KeepInstallerBox.IsChecked = settings.KeepInstaller;
            OpenFolderBox.IsChecked = settings.OpenFolderAfterDownload;
            VerifyChecksumsBox.IsChecked = settings.VerifyChecksums;
            SelectTag(ConcurrentBox, settings.MaxConcurrentDownloads.ToString());
            SpeedLimitBox.Text = settings.MaxDownloadSpeedKBps.ToString();

            SilentBox.IsChecked = settings.SilentInstall;
            AdminBox.IsChecked = settings.RequireAdmin;
            ConfirmBox.IsChecked = settings.ConfirmBeforeInstall;
            ConfirmUninstallBox.IsChecked = settings.ConfirmBeforeUninstall;
            SilentUninstallBox.IsChecked = settings.SilentUninstall;
            AutoCloseBox.IsChecked = settings.AutoClosePreview;

            SelectTag(ThemeBox, settings.Theme);
            SelectTag(AccentBox, settings.Accent);
            SelectTag(DensityBox, settings.Density);
            SelectTag(ViewModeBox, settings.ViewMode);
            SelectTag(TileSizeBox, settings.TileSize);
            ShowVersionOnTilesBox.IsChecked = settings.ShowVersionOnTiles;
            AnimateTransitionsBox.IsChecked = settings.AnimateTransitions;

            PopulateCategories(settings.DefaultCategory);
            AutoRefreshBox.Text = settings.AutoRefreshMinutes.ToString();
            RememberCategoryBox.IsChecked = settings.RememberLastCategory;
            WarnExitBox.IsChecked = settings.WarnBeforeExit;
            CheckForUpdatesBox.IsChecked = settings.CheckForUpdates;
            MinimizeToTrayBox.IsChecked = settings.MinimizeToTray;
            ShowOnlyCompatibleBox.IsChecked = settings.ShowOnlyCompatible;
            CacheServerCatalogBox.IsChecked = settings.CacheServerCatalog;

            UpdateModeUi();
            UpdateSyncUi();
        }

        private void ResetDefaults_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(
                    "Reset all settings to their defaults?\n\nYour account and installed-apps list are not touched.",
                    "LOM_Noob Store", MessageBoxButton.YesNo, MessageBoxImage.Question)
                != MessageBoxResult.Yes)
                return;

            Result = new AppSettings();
            ApplySettingsToUi(Result);
            ShowSection(_section);
            MessageBox.Show("Settings reset to defaults. Click Save to apply them.",
                "LOM_Noob Store", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void PopulateCategories(string current)
        {
            var cats = new List<string> { "All Apps", "Installed" };
            try
            {
                var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
                for (int i = 0; i < 8 && dir != null; i++)
                {
                    string meta = Path.Combine(dir.FullName, "metadata.json");
                    if (File.Exists(meta))
                    {
                        foreach (var a in CatalogParser.ParseApps(File.ReadAllText(meta)))
                        {
                            if (!string.IsNullOrWhiteSpace(a.Category) && !cats.Contains(a.Category!))
                                cats.Add(a.Category!);
                        }
                        break;
                    }
                    dir = dir.Parent;
                }
            }
            catch { /* ignore */ }

            cats.Sort(StringComparer.OrdinalIgnoreCase);
            cats.Remove("All Apps");
            cats.Remove("Installed");
            cats.Insert(0, "Installed");
            cats.Insert(0, "All Apps");

            DefaultCategoryBox.ItemsSource = cats;
            DefaultCategoryBox.Text = string.IsNullOrWhiteSpace(current) ? "All Apps" : current;
        }

        private void UpdateAbout()
        {
            var v = typeof(SettingsWindow).Assembly.GetName().Version;
            AboutVersionText.Text = "Version " + (v == null ? "2.7" : v.ToString());

            int count = 0;
            try
            {
                var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
                for (int i = 0; i < 8 && dir != null; i++)
                {
                    string meta = Path.Combine(dir.FullName, "metadata.json");
                    if (File.Exists(meta))
                    {
                        count = CatalogParser.ParseApps(File.ReadAllText(meta)).Count;
                        break;
                    }
                    dir = dir.Parent;
                }
            }
            catch { /* ignore */ }
            AboutAppsText.Text = count + " apps in the local catalog";

            PathHint.Text = "Settings file: " + AppSettings.SettingsFilePath;
            AccountPathHint.Text = "Account file: " + AccountStore.FilePath +
                (File.Exists(AccountStore.FilePath) ? "" : " (not created yet)");
        }

        // ---------- Account ----------

        private void SetAccountStatus(string message, bool error = false, bool scroll = true)
        {
            AccountStatusText.Text = message;
            AccountStatusText.Foreground = (Brush)FindResource(error ? "Brush.Danger" : "Brush.Accent");
            AccountStatusBanner.Visibility = Visibility.Visible;

            if (scroll)
                SettingsScroll.ScrollToTop();
        }

        // ---------- Server account sync ----------

        private AccountSyncOptions ReadSyncOptions()
        {
            string url = (AccountSyncUrlBox.Text ?? "").Trim();
            if (url.Length == 0) url = (ServerUrlBox.Text ?? "").Trim();
            if (url.Length == 0) url = (_original.ServerBaseUrl ?? "").Trim();

            return new AccountSyncOptions
            {
                Enabled = AccountSyncEnabledBox.IsChecked == true,
                BaseUrl = url.TrimEnd('/'),
                Token = AccountSyncTokenBox.Password ?? "",
                AutoUpload = AccountAutoUploadBox.IsChecked == true,
                RequireHttps = AccountRequireHttpsBox.IsChecked == true,
                TimeoutSeconds = SelectedInt(TimeoutBox, 30)
            };
        }

        private void UpdateSyncUi()
        {
            if (AccountSyncEnabledBox == null) return;

            bool enabled = AccountSyncEnabledBox.IsChecked == true;
            bool signedIn = _account != null && _account.SignedIn;

            AccountSyncUrlBox.IsEnabled = enabled;
            AccountSyncTokenBox.IsEnabled = enabled;
            AccountAutoUploadBox.IsEnabled = enabled;
            AccountRequireHttpsBox.IsEnabled = enabled;
            SyncTestButton.IsEnabled = enabled;
            UploadAccountButton.IsEnabled = enabled && signedIn;
            DownloadAccountButton.IsEnabled = enabled && !signedIn;
        }

        private void AccountSyncEnabled_Changed(object sender, RoutedEventArgs e)
        {
            UpdateSyncUi();
        }

        private void UseCatalogServerForAccounts_Click(object sender, RoutedEventArgs e)
        {
            AccountSyncUrlBox.Text = (ServerUrlBox.Text ?? "").Trim();
            SetAccountStatus("Account sync will use the Catalog server URL.", scroll: false);
        }

        private async void TestAccountServer_Click(object sender, RoutedEventArgs e)
        {
            var options = ReadSyncOptions();
            AccountSyncStatusText.Text = "Testing account server...";
            SyncTestButton.IsEnabled = false;
            try
            {
                AccountSyncStatusText.Text = await AccountSyncService.TestAsync(options, CancellationToken.None);
            }
            catch (Exception ex)
            {
                AccountSyncStatusText.Text = "Failed: " + ex.Message;
            }
            finally
            {
                UpdateSyncUi();
            }
        }

        private async void UploadAccount_Click(object sender, RoutedEventArgs e)
        {
            if (_account == null)
            {
                SetAccountStatus("Create or sign in to a local account before uploading it.", true);
                return;
            }

            var options = ReadSyncOptions();
            if (!options.Enabled)
            {
                SetAccountStatus("Enable server sync first.", true);
                return;
            }

            AccountSyncStatusText.Text = "Uploading account...";
            UploadAccountButton.IsEnabled = false;
            try
            {
                await AccountSyncService.UploadAsync(options, _account, _account.PasswordHash,
                    CancellationToken.None);
                AccountSyncStatusText.Text = "Uploaded at " + DateTime.Now.ToString("HH:mm:ss") + ".";
                SetAccountStatus("Account info and salted password hash uploaded to the server. The plain password never leaves this PC.");
            }
            catch (Exception ex)
            {
                AccountSyncStatusText.Text = "Upload failed: " + ex.Message;
                SetAccountStatus("Upload failed: " + ex.Message, true);
            }
            finally
            {
                UpdateSyncUi();
            }
        }

        // Uploads automatically after a create/profile/password change when the user
        // enabled both server sync and automatic uploads. Failures never block the
        // local save; they only show a warning.
        private async Task TryAutoUploadAsync(string previousPasswordHash)
        {
            if (_account == null) return;

            var options = ReadSyncOptions();
            if (!options.Enabled || !options.AutoUpload) return;

            try
            {
                await AccountSyncService.UploadAsync(options, _account, previousPasswordHash,
                    CancellationToken.None);
                AccountSyncStatusText.Text = "Synced to server at " + DateTime.Now.ToString("HH:mm:ss") + ".";
            }
            catch (Exception ex)
            {
                AccountSyncStatusText.Text = "Sync failed: " + ex.Message;
                SetAccountStatus("Saved locally, but server sync failed: " + ex.Message, true, false);
            }
        }

        private async void DownloadAccount_Click(object sender, RoutedEventArgs e)
        {
            string email = (SignInEmailBox.Text ?? "").Trim();
            string password = SignInPasswordBox.Password ?? "";

            if (!LooksLikeEmail(email))
            {
                SetAccountStatus("Enter the email address of the account to restore.", true);
                SignInEmailBox.Focus();
                return;
            }
            if (password.Length == 0)
            {
                SetAccountStatus("Enter the password for that account.", true);
                SignInPasswordBox.Focus();
                return;
            }

            var options = ReadSyncOptions();
            if (!options.Enabled)
            {
                SetAccountStatus("Enable server sync first.", true);
                return;
            }

            if (AccountStore.Load() != null &&
                MessageBox.Show(
                    "A local account already exists on this PC.\n\nReplace it with the account from the server?",
                    "LOM_Noob Store", MessageBoxButton.YesNo, MessageBoxImage.Warning)
                != MessageBoxResult.Yes)
                return;

            DownloadAccountButton.IsEnabled = false;
            AccountSyncStatusText.Text = "Downloading account...";
            try
            {
                var serverAccount = await AccountSyncService.DownloadAsync(options, email, CancellationToken.None);

                if (!AccountStore.VerifyPassword(serverAccount, password))
                {
                    SetAccountStatus("Incorrect email or password for the server account.", true);
                    SignInPasswordBox.Focus();
                    return;
                }

                serverAccount.SignedIn = true;
                AccountStore.Save(serverAccount);
                _account = serverAccount;
                SignInPasswordBox.Password = "";
                _pendingAvatarPath = null;
                _pendingAvatarCleared = false;

                UpdateAccountUi();
                AccountSyncStatusText.Text = "Restored from server at " + DateTime.Now.ToString("HH:mm:ss") + ".";
                SetAccountStatus("Account restored from the server. You are signed in as " +
                    serverAccount.DisplayName + ".");
            }
            catch (Exception ex)
            {
                AccountSyncStatusText.Text = "Download failed: " + ex.Message;
                SetAccountStatus("Could not restore the account: " + ex.Message, true);
            }
            finally
            {
                UpdateSyncUi();
            }
        }

        private void UpdateAccountUi()
        {
            bool signedIn = _account != null && _account.SignedIn;

            AccountSignedInPanel.Visibility = signedIn ? Visibility.Visible : Visibility.Collapsed;
            AccountSignedOutPanel.Visibility = signedIn ? Visibility.Collapsed : Visibility.Visible;

            if (_account == null)
            {
                SignUpRadio.IsChecked = true;
                SignInEmailBox.Text = "";
            }
            else
            {
                SignInEmailBox.Text = _account.Email;
                ProfileNameBox.Text = _account.DisplayName;
                ProfileEmailBox.Text = _account.Email;
                ProfileHeaderName.Text = string.IsNullOrWhiteSpace(_account.DisplayName)
                    ? "Local account" : _account.DisplayName;
                ProfileHeaderEmail.Text = _account.Email;

                if (!signedIn) SignInRadio.IsChecked = true;
            }

            UpdateAvatarPreviews();
            UpdateAbout();
            UpdateSyncUi();
        }

        private void UpdateAvatarPreviews()
        {
            string? signupPath = _pendingAvatarPath;
            if (signupPath == null && !_pendingAvatarCleared)
                signupPath = _account?.AvatarPath;

            SetAvatar(SignUpAvatarBrush, SignUpInitialText, signupPath,
                _account?.DisplayName ?? SignUpNameBox.Text);
            SetAvatar(ProfileAvatarBrush, ProfileInitialText, _account?.AvatarPath,
                _account?.DisplayName ?? "");
        }

        private void SetAvatar(ImageBrush brush, TextBlock initial, string? path, string? name)
        {
            var image = MainWindow.LoadImageSafe(path);
            brush.ImageSource = image;
            initial.Visibility = image == null ? Visibility.Visible : Visibility.Collapsed;

            string s = (name ?? "").Trim();
            initial.Text = s.Length == 0 ? "?" : s.Substring(0, 1).ToUpperInvariant();
        }

        private void AccountMode_Changed(object sender, RoutedEventArgs e)
        {
            if (SignUpPanel == null || SignInPanel == null) return;
            bool signIn = SignInRadio != null && SignInRadio.IsChecked == true;
            SignUpPanel.Visibility = signIn ? Visibility.Collapsed : Visibility.Visible;
            SignInPanel.Visibility = signIn ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void ChooseAvatar_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Choose a profile picture",
                Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All files|*.*"
            };
            if (dlg.ShowDialog() != true) return;

            _pendingAvatarPath = dlg.FileName;
            _pendingAvatarCleared = false;

            // A signed-in account saves the picture immediately so it also updates
            // the sidebar as soon as Settings closes.
            if (_account != null)
            {
                string imported = AccountStore.ImportAvatar(dlg.FileName);
                if (!string.IsNullOrEmpty(imported))
                {
                    _account.AvatarPath = imported;
                    AccountStore.Save(_account);
                    _pendingAvatarPath = null;
                    await TryAutoUploadAsync(_account.PasswordHash);
                }
            }

            UpdateAvatarPreviews();
            SetAccountStatus("Profile picture updated.", scroll: false);
        }

        private async void RemoveAvatar_Click(object sender, RoutedEventArgs e)
        {
            _pendingAvatarPath = null;
            _pendingAvatarCleared = true;

            if (_account != null)
            {
                AccountStore.ClearAvatar();
                _account.AvatarPath = "";
                AccountStore.Save(_account);
                await TryAutoUploadAsync(_account.PasswordHash);
            }

            UpdateAvatarPreviews();
            SetAccountStatus("Profile picture removed.", scroll: false);
        }

        private async void CreateAccount_Click(object sender, RoutedEventArgs e)
        {
            var syncOpts = ReadSyncOptions();
            if (!syncOpts.Enabled || string.IsNullOrWhiteSpace(syncOpts.BaseUrl))
            {
                SetAccountStatus("Account creation requires a server. Enable \"Enable account sync with a server\" and enter a server URL first.", true);
                return;
            }

            string name = (SignUpNameBox.Text ?? "").Trim();
            string email = (SignUpEmailBox.Text ?? "").Trim();
            string pass = SignUpPasswordBox.Password ?? "";
            string confirm = SignUpConfirmBox.Password ?? "";

            if (AccountStore.Load() != null)
            {
                if (MessageBox.Show(
                        "A local account already exists on this PC.\n\nReplace it with the new account?",
                        "LOM_Noob Store", MessageBoxButton.YesNo, MessageBoxImage.Warning)
                    != MessageBoxResult.Yes)
                    return;
            }

            if (name.Length < 2)
            {
                SetAccountStatus("Enter a display name (at least 2 characters).", true);
                SignUpNameBox.Focus();
                return;
            }
            if (!LooksLikeEmail(email))
            {
                SetAccountStatus("Enter a valid email address, e.g. you@example.com.", true);
                SignUpEmailBox.Focus();
                return;
            }
            if (pass.Length < 8)
            {
                SetAccountStatus("Choose a password with at least 8 characters.", true);
                SignUpPasswordBox.Focus();
                return;
            }
            if (pass != confirm)
            {
                SetAccountStatus("The two passwords do not match.", true);
                SignUpConfirmBox.Focus();
                return;
            }

            string salt = AccountStore.NewSalt();
            var account = new UserAccount
            {
                DisplayName = name,
                Email = email,
                PasswordSalt = salt,
                PasswordHash = AccountStore.HashPassword(pass, salt),
                CreatedUtc = DateTime.UtcNow.ToString("o"),
                SignedIn = true
            };

            if (!string.IsNullOrEmpty(_pendingAvatarPath))
            {
                account.AvatarPath = AccountStore.ImportAvatar(_pendingAvatarPath!);
                _pendingAvatarPath = null;
            }
            _pendingAvatarCleared = false;

            AccountStore.Save(account);
            _account = account;

            SignUpPasswordBox.Password = "";
            SignUpConfirmBox.Password = "";
            UpdateAccountUi();
            SetAccountStatus("Account created. You are signed in as " + name +
                ". Password stored as a salted SHA-256 hash.");

            // Upload to server immediately since server is required
            await TryAutoUploadAsync(account.PasswordHash);
        }

        private void SignIn_Click(object sender, RoutedEventArgs e)
        {
            var account = AccountStore.Load();
            if (account == null)
            {
                SetAccountStatus("No local account exists yet. Choose \"Create account\".", true);
                return;
            }

            string email = (SignInEmailBox.Text ?? "").Trim();
            if (!string.Equals(email, account.Email, StringComparison.OrdinalIgnoreCase) ||
                !AccountStore.VerifyPassword(account, SignInPasswordBox.Password ?? ""))
            {
                SetAccountStatus("Incorrect email or password.", true);
                SignInPasswordBox.Focus();
                return;
            }

            account.SignedIn = true;
            AccountStore.Save(account);
            _account = account;
            SignInPasswordBox.Password = "";
            UpdateAccountUi();
            SetAccountStatus("Signed in as " + account.DisplayName + ".");
        }

        private async void SaveProfile_Click(object sender, RoutedEventArgs e)
        {
            if (_account == null) return;

            string name = (ProfileNameBox.Text ?? "").Trim();
            string email = (ProfileEmailBox.Text ?? "").Trim();
            if (name.Length < 2)
            {
                SetAccountStatus("Enter a display name (at least 2 characters).", true);
                SignUpNameBox.Focus();
                return;
            }
            if (!LooksLikeEmail(email))
            {
                SetAccountStatus("Enter a valid email address.", true);
                ProfileEmailBox.Focus();
                return;
            }

            string oldEmail = _account.Email ?? "";
            bool emailChanged = !string.Equals(oldEmail.Trim(), email, StringComparison.OrdinalIgnoreCase);

            _account.DisplayName = name;
            _account.Email = email;

            if (!string.IsNullOrEmpty(_pendingAvatarPath))
            {
                _account.AvatarPath = AccountStore.ImportAvatar(_pendingAvatarPath!);
                _pendingAvatarPath = null;
                _pendingAvatarCleared = false;
            }

            string previousHash = _account.PasswordHash;
            AccountStore.Save(_account);
            UpdateAccountUi();

            if (emailChanged)
            {
                SetAccountStatus("Profile saved. The email changed, so click \"Upload account\" to create the new server record.", scroll: false);
                return;
            }

            SetAccountStatus("Profile saved.", scroll: false);
            await TryAutoUploadAsync(previousHash);
        }

        private async void ChangePassword_Click(object sender, RoutedEventArgs e)
        {
            if (_account == null) return;

            if (_account.HasPassword &&
                !AccountStore.VerifyPassword(_account, CurrentPasswordBox.Password ?? ""))
            {
                SetAccountStatus("The current password is incorrect.", true);
                CurrentPasswordBox.Focus();
                return;
            }

            string newPass = NewPasswordBox.Password ?? "";
            string confirm = ConfirmNewPasswordBox.Password ?? "";
            if (newPass.Length < 8)
            {
                SetAccountStatus("Choose a new password with at least 8 characters.", true);
                NewPasswordBox.Focus();
                return;
            }
            if (newPass != confirm)
            {
                SetAccountStatus("The two new passwords do not match.", true);
                ConfirmNewPasswordBox.Focus();
                return;
            }

            string salt = AccountStore.NewSalt();
            string previousHash = _account.PasswordHash;
            _account.PasswordSalt = salt;
            _account.PasswordHash = AccountStore.HashPassword(newPass, salt);
            AccountStore.Save(_account);

            CurrentPasswordBox.Password = "";
            NewPasswordBox.Password = "";
            ConfirmNewPasswordBox.Password = "";
            SetAccountStatus("Password updated.", scroll: false);

            // The server checks previous_password_hash so a password change can
            // update an existing record without allowing silent overwrites.
            await TryAutoUploadAsync(previousHash);
        }

        private void SignOut_Click(object sender, RoutedEventArgs e)
        {
            if (_account == null) return;
            _account.SignedIn = false;
            AccountStore.Save(_account);
            UpdateAccountUi();
            SetAccountStatus("Signed out. Your local account and picture are kept.");
        }

        private void DeleteAccount_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(
                    "Delete the local account, password hash and profile picture?\n\nThis cannot be undone.",
                    "LOM_Noob Store", MessageBoxButton.YesNo, MessageBoxImage.Warning)
                != MessageBoxResult.Yes)
                return;

            AccountStore.Delete();
            _account = null;
            _pendingAvatarPath = null;
            _pendingAvatarCleared = false;
            SignUpNameBox.Text = "";
            SignUpEmailBox.Text = "";
            UpdateAccountUi();
            SetAccountStatus("Local account deleted.");
        }

        // ---------- Catalog / downloads / behaviour ----------

        private void UpdateModeUi()
        {
            bool server = ServerRadio != null && ServerRadio.IsChecked == true;
            if (ServerUrlBox != null) ServerUrlBox.IsEnabled = server;
            if (TestButton != null) TestButton.IsEnabled = server;
        }

        private void Mode_Changed(object sender, RoutedEventArgs e)
        {
            UpdateModeUi();
        }

        private async void TestConnection_Click(object sender, RoutedEventArgs e)
        {
            string url = (ServerUrlBox.Text ?? "").Trim().TrimEnd('/');
            if (!IsHttpUrl(url))
            {
                TestStatusText.Text = "Enter a valid URL, e.g. http://192.168.1.50:8088";
                return;
            }

            TestButton.IsEnabled = false;
            TestStatusText.Text = "Testing " + url + " ...";
            try
            {
                int timeout = SelectedInt(TimeoutBox, 30);
                using (var hc = new HttpClient { Timeout = TimeSpan.FromSeconds(timeout) })
                {
                    string json = await hc.GetStringAsync(url + "/metadata.json");
                    var apps = CatalogParser.ParseApps(json);
                    TestStatusText.Text = "Connected - " + apps.Count + " app(s) found.";
                }
            }
            catch (Exception ex)
            {
                TestStatusText.Text = "Failed: " + ex.Message;
            }
            finally
            {
                TestButton.IsEnabled = ServerRadio.IsChecked == true;
            }
        }

        private void BrowseFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dlg = new System.Windows.Forms.FolderBrowserDialog
                {
                    Description = "Choose where downloaded installers are saved",
                    ShowNewFolderButton = true
                };
                string current = (DownloadFolderBox.Text ?? "").Trim();
                if (current.Length > 0 && Directory.Exists(current))
                    dlg.SelectedPath = current;

                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    DownloadFolderBox.Text = dlg.SelectedPath;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not open the folder picker:\n\n" + ex.Message,
                    "LOM_Noob Store", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void ResetInstalled_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(
                    "Forget the saved list of installed apps?\n\n" +
                    "Apps will still be detected from the Windows uninstall registry.",
                    "LOM_Noob Store", MessageBoxButton.YesNo, MessageBoxImage.Question)
                == MessageBoxResult.Yes)
            {
                InstalledStore.Clear();
                MessageBox.Show("Installed-apps list cleared.",
                    "LOM_Noob Store", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void OpenSettingsFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Directory.CreateDirectory(AppSettings.SettingsDir);
                Process.Start("explorer.exe", AppSettings.SettingsDir);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not open the settings folder:\n\n" + ex.Message,
                    "LOM_Noob Store", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // ---------- Save / cancel ----------

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            string mode = ServerRadio.IsChecked == true ? "Server" : "Local";
            string url = (ServerUrlBox.Text ?? "").Trim();

            if (mode == "Server")
            {
                if (!IsHttpUrl(url))
                {
                    MessageBox.Show("Please enter a valid server URL, for example:\nhttp://192.168.1.50:8088",
                        "Invalid server URL", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                Result.ServerBaseUrl = url.TrimEnd('/');
            }
            else
            {
                Result.ServerBaseUrl = string.IsNullOrEmpty(url)
                    ? _original.ServerBaseUrl
                    : url.TrimEnd('/');
            }

            Result.Mode = mode;
            Result.ServerTimeoutSeconds = SelectedInt(TimeoutBox, 30);
            Result.FallbackToLocal = FallbackBox.IsChecked == true;

            Result.AccountSyncEnabled = AccountSyncEnabledBox.IsChecked == true;
            Result.AccountSyncUrl = (AccountSyncUrlBox.Text ?? "").Trim().TrimEnd('/');
            Result.AccountSyncToken = AccountSyncTokenBox.Password ?? "";
            Result.AccountAutoUpload = AccountAutoUploadBox.IsChecked == true;
            Result.AccountRequireHttps = AccountRequireHttpsBox.IsChecked == true;

            Result.DownloadFolder = (DownloadFolderBox.Text ?? "").Trim();
            Result.KeepInstaller = KeepInstallerBox.IsChecked == true;
            Result.OpenFolderAfterDownload = OpenFolderBox.IsChecked == true;
            Result.VerifyChecksums = VerifyChecksumsBox.IsChecked == true;
            Result.MaxConcurrentDownloads = SelectedInt(ConcurrentBox, 2);
            Result.MaxDownloadSpeedKBps = ParseInt(SpeedLimitBox.Text, 0);

            Result.SilentInstall = SilentBox.IsChecked == true;
            Result.RequireAdmin = AdminBox.IsChecked == true;
            Result.ConfirmBeforeInstall = ConfirmBox.IsChecked == true;
            Result.ConfirmBeforeUninstall = ConfirmUninstallBox.IsChecked == true;
            Result.SilentUninstall = SilentUninstallBox.IsChecked == true;
            Result.AutoClosePreview = AutoCloseBox.IsChecked == true;

            Result.Theme = SelectedTag(ThemeBox, "Light");
            Result.Accent = SelectedTag(AccentBox, "Purple");
            Result.Density = SelectedTag(DensityBox, "Comfortable");
            Result.ViewMode = SelectedTag(ViewModeBox, "Tiles");
            Result.TileSize = SelectedTag(TileSizeBox, "Medium");
            Result.ShowVersionOnTiles = ShowVersionOnTilesBox.IsChecked == true;
            Result.AnimateTransitions = AnimateTransitionsBox.IsChecked == true;

            string cat = (DefaultCategoryBox.Text ?? "").Trim();
            Result.DefaultCategory = cat.Length == 0 ? "All Apps" : cat;
            Result.AutoRefreshMinutes = Math.Max(0, ParseInt(AutoRefreshBox.Text, 0));
            Result.RememberLastCategory = RememberCategoryBox.IsChecked == true;
            Result.WarnBeforeExit = WarnExitBox.IsChecked == true;
            Result.CheckForUpdates = CheckForUpdatesBox.IsChecked == true;
            Result.MinimizeToTray = MinimizeToTrayBox.IsChecked == true;
            Result.ShowOnlyCompatible = ShowOnlyCompatibleBox.IsChecked == true;
            Result.CacheServerCatalog = CacheServerCatalogBox.IsChecked == true;

            Result.ResolveDownloadFolder();

            DialogResult = true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        // ---------- Helpers ----------

        private static bool LooksLikeEmail(string value)
            => !string.IsNullOrWhiteSpace(value) &&
               value.IndexOf('@') > 0 &&
               value.LastIndexOf('.') > value.IndexOf('@') + 1;

        private static bool IsHttpUrl(string url)
        {
            return Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                   (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }

        private static void SelectTag(ComboBox box, string? value)
        {
            if (box == null) return;
            foreach (var item in box.Items)
            {
                if (item is ComboBoxItem cbi && cbi.Tag is string tag &&
                    string.Equals(tag, value, StringComparison.OrdinalIgnoreCase))
                {
                    box.SelectedItem = cbi;
                    return;
                }
            }
            if (box.Items.Count > 0) box.SelectedIndex = 0;
        }

        private static string SelectedTag(ComboBox box, string fallback)
        {
            if (box?.SelectedItem is ComboBoxItem cbi && cbi.Tag is string tag) return tag;
            return fallback;
        }

        private static int SelectedInt(ComboBox box, int fallback)
            => ParseInt(SelectedTag(box, fallback.ToString()), fallback);

        private static int ParseInt(string? text, int fallback)
        {
            int v;
            return int.TryParse((text ?? "").Trim(), out v) ? v : fallback;
        }
    }
}
