using System;
using System.Text;
using Microsoft.Win32;

namespace LOM_NoobStore
{
    // Details from a Windows uninstall registry entry.
    internal sealed class UninstallEntry
    {
        public string DisplayName { get; set; } = "";
        public string UninstallString { get; set; } = "";
        public string QuietUninstallString { get; set; } = "";
        public string InstallLocation { get; set; } = "";
    }

    // Detects an installed app by scanning the Windows uninstall registry keys.
    internal static class InstallationDetector
    {
        private const string UninstallPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

        public static bool IsInstalled(string? detectName)
            => Find(detectName) != null;

        // Returns the first uninstall entry whose DisplayName matches the app.
        public static UninstallEntry? Find(string? detectName)
        {
            if (string.IsNullOrWhiteSpace(detectName)) return null;
            string wanted = Normalize(detectName!);
            if (wanted.Length < 2) return null;

            try
            {
                foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
                {
                    foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                    {
                        try
                        {
                            var found = Scan(hive, view, wanted);
                            if (found != null) return found;
                        }
                        catch { /* keep scanning */ }
                    }
                }
            }
            catch { /* registry unavailable */ }
            return null;
        }

        private static UninstallEntry? Scan(RegistryHive hive, RegistryView view, string wanted)
        {
            using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
            using (var uninstall = baseKey.OpenSubKey(UninstallPath))
            {
                if (uninstall == null) return null;
                foreach (var subName in uninstall.GetSubKeyNames())
                {
                    using (var sub = uninstall.OpenSubKey(subName))
                    {
                        if (sub == null) continue;
                        var display = sub.GetValue("DisplayName") as string;
                        if (string.IsNullOrWhiteSpace(display)) continue;
                        if (Normalize(display!).IndexOf(wanted, StringComparison.Ordinal) < 0) continue;

                        return new UninstallEntry
                        {
                            DisplayName = display!,
                            UninstallString = (sub.GetValue("UninstallString") as string) ?? "",
                            QuietUninstallString = (sub.GetValue("QuietUninstallString") as string) ?? "",
                            InstallLocation = (sub.GetValue("InstallLocation") as string) ?? ""
                        };
                    }
                }
            }
            return null;
        }

        public static string Normalize(string value)
        {
            string lower = value.ToLowerInvariant()
                                .Replace("++", "plusplus")
                                .Replace("+", "plus");
            var sb = new StringBuilder(lower.Length);
            foreach (char c in lower)
                if (char.IsLetterOrDigit(c)) sb.Append(c);
            return sb.ToString();
        }
    }
}
