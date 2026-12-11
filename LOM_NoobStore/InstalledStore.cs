using System;
using System.Collections.Generic;
using System.IO;

namespace LOM_NoobStore
{
    // Remembers which apps this store has installed, so the "Installed" state
    // survives restarts even if a vendor does not register an uninstall entry.
    internal static class InstalledStore
    {
        private static readonly object Sync = new object();

        private static string FilePath
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "LOM_NoobStore");
                return Path.Combine(dir, "installed.txt");
            }
        }

        public static HashSet<string> Load()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            lock (Sync)
            {
                try
                {
                    if (!File.Exists(FilePath)) return set;
                    foreach (var raw in File.ReadAllLines(FilePath))
                    {
                        string line = raw.Trim();
                        if (line.Length > 0 && !line.StartsWith("#")) set.Add(line);
                    }
                }
                catch { /* ignore */ }
            }
            return set;
        }

        public static bool Contains(string? id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            return Load().Contains(id!);
        }

        public static void Mark(string? id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            lock (Sync)
            {
                try
                {
                    var set = Load();
                    if (!set.Add(id!)) return;
                    Write(set);
                }
                catch { /* ignore */ }
            }
        }

        public static void Remove(string? id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            lock (Sync)
            {
                try
                {
                    var set = Load();
                    if (!set.Remove(id!)) return;
                    Write(set);
                }
                catch { /* ignore */ }
            }
        }

        private static void Write(HashSet<string> set)
        {
            string? dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var lines = new List<string>(set);
            lines.Sort(StringComparer.OrdinalIgnoreCase);
            File.WriteAllLines(FilePath, lines);
        }

        public static void Clear()
        {
            lock (Sync)
            {
                try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch { }
            }
        }
    }
}
