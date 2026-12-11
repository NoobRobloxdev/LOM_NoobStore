using System;
using System.Collections.Generic;
using System.IO;

namespace LOM_NoobStore
{
    public class AppSettings
    {
        // ---- Catalog ----
        // "Local" = bundled library, "Server" = fetch catalog from a host.
        public string Mode { get; set; } = "Local";
        public string ServerBaseUrl { get; set; } = "http://192.168.1.50:8088";
        public int ServerTimeoutSeconds { get; set; } = 30;
        public bool FallbackToLocal { get; set; } = true;

        // ---- Install ----
        public bool SilentInstall { get; set; } = true;
        public bool RequireAdmin { get; set; } = true;
        public bool ConfirmBeforeInstall { get; set; } = false;
        public bool ConfirmBeforeUninstall { get; set; } = true;
        public bool SilentUninstall { get; set; } = true;
        public bool AutoClosePreview { get; set; } = true;

        // ---- Account sync ----
        // Optional cloud copy of the local account. Only the profile and the salted
        // SHA-256 password hash are uploaded; the plain password never leaves the PC.
        public bool AccountSyncEnabled { get; set; } = false;
        public string AccountSyncUrl { get; set; } = "";
        public string AccountSyncToken { get; set; } = "";
        public bool AccountAutoUpload { get; set; } = true;
        public bool AccountRequireHttps { get; set; } = true;

        // ---- Downloads ----
        public string DownloadFolder { get; set; } = "";
        public bool KeepInstaller { get; set; } = false;
        public bool OpenFolderAfterDownload { get; set; } = false;
        public int MaxConcurrentDownloads { get; set; } = 2;
        public int MaxDownloadSpeedKBps { get; set; } = 0; // 0 = unlimited

        // ---- Appearance ----
        public string Theme { get; set; } = "Light";       // Light | Dark
        public string Accent { get; set; } = "Purple";     // Purple | Blue | Teal | Green | Orange | Red | Pink
        public string Density { get; set; } = "Comfortable"; // Comfortable | Compact
        public string ViewMode { get; set; } = "Tiles";    // Tiles | List
        public string TileSize { get; set; } = "Medium";   // Small | Medium | Large

        // ---- Behavior ----
        public string DefaultCategory { get; set; } = "All Apps";
        public int AutoRefreshMinutes { get; set; } = 0;   // 0 = off
        public bool RememberLastCategory { get; set; } = false;
        public bool WarnBeforeExit { get; set; } = true;
        public bool CheckForUpdates { get; set; } = true;
        public bool MinimizeToTray { get; set; } = false;
        public bool ShowVersionOnTiles { get; set; } = true;
        public bool AnimateTransitions { get; set; } = true;
        public bool ShowOnlyCompatible { get; set; } = false;
        public bool CacheServerCatalog { get; set; } = true;
        public bool VerifyChecksums { get; set; } = true;

        public static string SettingsDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LOM_NoobStore");

        public static string SettingsFilePath => Path.Combine(SettingsDir, "settings.ini");

        public string ResolveDownloadFolder()
        {
            string p = DownloadFolder;
            if (string.IsNullOrWhiteSpace(p))
                p = Path.Combine(Path.GetTempPath(), "LOM_NoobStore");
            try { p = Environment.ExpandEnvironmentVariables(p.Trim()); } catch { }
            try
            {
                Directory.CreateDirectory(p);
                return p;
            }
            catch
            {
                string fallback = Path.Combine(Path.GetTempPath(), "LOM_NoobStore");
                try { Directory.CreateDirectory(fallback); } catch { }
                return fallback;
            }
        }

        public static AppSettings Load()
        {
            var s = new AppSettings();
            try
            {
                if (!File.Exists(SettingsFilePath)) return s;
                foreach (var raw in File.ReadAllLines(SettingsFilePath))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        case "mode": s.Mode = val; break;
                        case "server_base_url": s.ServerBaseUrl = val; break;
                        case "server_timeout_seconds": s.ServerTimeoutSeconds = Int(val, 30); break;
                        case "fallback_to_local": s.FallbackToLocal = Bool(val, true); break;

                        case "account_sync_enabled": s.AccountSyncEnabled = Bool(val, false); break;
                        case "account_sync_url": s.AccountSyncUrl = val; break;
                        case "account_sync_token": s.AccountSyncToken = val; break;
                        case "account_auto_upload": s.AccountAutoUpload = Bool(val, true); break;
                        case "account_require_https": s.AccountRequireHttps = Bool(val, true); break;

                        case "silent_install": s.SilentInstall = Bool(val, true); break;
                        case "require_admin": s.RequireAdmin = Bool(val, true); break;
                        case "confirm_before_install": s.ConfirmBeforeInstall = Bool(val, false); break;
                        case "confirm_before_uninstall": s.ConfirmBeforeUninstall = Bool(val, true); break;
                        case "silent_uninstall": s.SilentUninstall = Bool(val, true); break;
                        case "auto_close_preview": s.AutoClosePreview = Bool(val, true); break;

                        case "download_folder": s.DownloadFolder = val; break;
                        case "keep_installer": s.KeepInstaller = Bool(val, false); break;
                        case "open_folder_after_download": s.OpenFolderAfterDownload = Bool(val, false); break;
                        case "max_concurrent_downloads": s.MaxConcurrentDownloads = Int(val, 2); break;
                        case "max_download_speed_kbps": s.MaxDownloadSpeedKBps = Int(val, 0); break;

                        case "theme": s.Theme = val; break;
                        case "accent": s.Accent = val; break;
                        case "density": s.Density = val; break;
                        case "view_mode": s.ViewMode = val; break;
                        case "tile_size": s.TileSize = val; break;

                        case "default_category": s.DefaultCategory = val; break;
                        case "auto_refresh_minutes": s.AutoRefreshMinutes = Int(val, 0); break;
                        case "remember_last_category": s.RememberLastCategory = Bool(val, false); break;
                        case "warn_before_exit": s.WarnBeforeExit = Bool(val, true); break;
                        case "check_for_updates": s.CheckForUpdates = Bool(val, true); break;
                        case "minimize_to_tray": s.MinimizeToTray = Bool(val, false); break;
                        case "show_version_on_tiles": s.ShowVersionOnTiles = Bool(val, true); break;
                        case "animate_transitions": s.AnimateTransitions = Bool(val, true); break;
                        case "show_only_compatible": s.ShowOnlyCompatible = Bool(val, false); break;
                        case "cache_server_catalog": s.CacheServerCatalog = Bool(val, true); break;
                        case "verify_checksums": s.VerifyChecksums = Bool(val, true); break;
                    }
                }
            }
            catch { /* keep defaults */ }
            if (s.MaxConcurrentDownloads < 1) s.MaxConcurrentDownloads = 1;
            if (s.MaxConcurrentDownloads > 8) s.MaxConcurrentDownloads = 8;
            if (s.MaxDownloadSpeedKBps < 0) s.MaxDownloadSpeedKBps = 0;
            if (s.ServerTimeoutSeconds < 5) s.ServerTimeoutSeconds = 5;
            if (s.ServerTimeoutSeconds > 300) s.ServerTimeoutSeconds = 300;
            if (s.AutoRefreshMinutes < 0) s.AutoRefreshMinutes = 0;
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(SettingsDir);
                var lines = new List<string>
                {
                    "# LOM_Noob Store settings",
                    "mode=" + (string.IsNullOrEmpty(Mode) ? "Local" : Mode),
                    "server_base_url=" + (ServerBaseUrl ?? ""),
                    "server_timeout_seconds=" + ServerTimeoutSeconds,
                    "fallback_to_local=" + BoolStr(FallbackToLocal),
                    "account_sync_enabled=" + BoolStr(AccountSyncEnabled),
                    "account_sync_url=" + (AccountSyncUrl ?? ""),
                    "account_sync_token=" + (AccountSyncToken ?? ""),
                    "account_auto_upload=" + BoolStr(AccountAutoUpload),
                    "account_require_https=" + BoolStr(AccountRequireHttps),
                    "silent_install=" + BoolStr(SilentInstall),
                    "require_admin=" + BoolStr(RequireAdmin),
                    "confirm_before_install=" + BoolStr(ConfirmBeforeInstall),
                    "confirm_before_uninstall=" + BoolStr(ConfirmBeforeUninstall),
                    "silent_uninstall=" + BoolStr(SilentUninstall),
                    "auto_close_preview=" + BoolStr(AutoClosePreview),
                    "download_folder=" + (DownloadFolder ?? ""),
                    "keep_installer=" + BoolStr(KeepInstaller),
                    "open_folder_after_download=" + BoolStr(OpenFolderAfterDownload),
                    "max_concurrent_downloads=" + MaxConcurrentDownloads,
                    "max_download_speed_kbps=" + MaxDownloadSpeedKBps,
                    "theme=" + (string.IsNullOrEmpty(Theme) ? "Light" : Theme),
                    "accent=" + (string.IsNullOrEmpty(Accent) ? "Purple" : Accent),
                    "density=" + (string.IsNullOrEmpty(Density) ? "Comfortable" : Density),
                    "view_mode=" + (string.IsNullOrEmpty(ViewMode) ? "Tiles" : ViewMode),
                    "tile_size=" + (string.IsNullOrEmpty(TileSize) ? "Medium" : TileSize),
                    "default_category=" + (string.IsNullOrEmpty(DefaultCategory) ? "All Apps" : DefaultCategory),
                    "auto_refresh_minutes=" + AutoRefreshMinutes,
                    "remember_last_category=" + BoolStr(RememberLastCategory),
                    "warn_before_exit=" + BoolStr(WarnBeforeExit),
                    "check_for_updates=" + BoolStr(CheckForUpdates),
                    "minimize_to_tray=" + BoolStr(MinimizeToTray),
                    "show_version_on_tiles=" + BoolStr(ShowVersionOnTiles),
                    "animate_transitions=" + BoolStr(AnimateTransitions),
                    "show_only_compatible=" + BoolStr(ShowOnlyCompatible),
                    "cache_server_catalog=" + BoolStr(CacheServerCatalog),
                    "verify_checksums=" + BoolStr(VerifyChecksums)
                };
                File.WriteAllLines(SettingsFilePath, lines);
            }
            catch { /* ignore write failures */ }
        }

        public AppSettings Clone() => new AppSettings
        {
            Mode = Mode,
            ServerBaseUrl = ServerBaseUrl,
            ServerTimeoutSeconds = ServerTimeoutSeconds,
            FallbackToLocal = FallbackToLocal,
            AccountSyncEnabled = AccountSyncEnabled,
            AccountSyncUrl = AccountSyncUrl,
            AccountSyncToken = AccountSyncToken,
            AccountAutoUpload = AccountAutoUpload,
            AccountRequireHttps = AccountRequireHttps,
            SilentInstall = SilentInstall,
            RequireAdmin = RequireAdmin,
            ConfirmBeforeInstall = ConfirmBeforeInstall,
            ConfirmBeforeUninstall = ConfirmBeforeUninstall,
            SilentUninstall = SilentUninstall,
            AutoClosePreview = AutoClosePreview,
            DownloadFolder = DownloadFolder,
            KeepInstaller = KeepInstaller,
            OpenFolderAfterDownload = OpenFolderAfterDownload,
            MaxConcurrentDownloads = MaxConcurrentDownloads,
            MaxDownloadSpeedKBps = MaxDownloadSpeedKBps,
            Theme = Theme,
            Accent = Accent,
            Density = Density,
            ViewMode = ViewMode,
            TileSize = TileSize,
            DefaultCategory = DefaultCategory,
            AutoRefreshMinutes = AutoRefreshMinutes,
            RememberLastCategory = RememberLastCategory,
            WarnBeforeExit = WarnBeforeExit,
            CheckForUpdates = CheckForUpdates,
            MinimizeToTray = MinimizeToTray,
            ShowVersionOnTiles = ShowVersionOnTiles,
            AnimateTransitions = AnimateTransitions,
            ShowOnlyCompatible = ShowOnlyCompatible,
            CacheServerCatalog = CacheServerCatalog,
            VerifyChecksums = VerifyChecksums
        };

        private static bool Bool(string v, bool fallback)
        {
            if (v.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
            if (v.Equals("false", StringComparison.OrdinalIgnoreCase)) return false;
            if (v == "1") return true;
            if (v == "0") return false;
            return fallback;
        }

        private static int Int(string v, int fallback)
        {
            int r;
            return int.TryParse(v, out r) ? r : fallback;
        }

        private static string BoolStr(bool b) => b ? "true" : "false";
    }
}
