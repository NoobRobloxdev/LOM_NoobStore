using System;
using System.Collections.Generic;

namespace LOM_NoobStore
{
    // Turns metadata.json text into AppItem objects using the dependency-free JsonLite
    // parser. Shared by the main window and the "Test connection" button.
    internal static class CatalogParser
    {
        public static List<AppItem> ParseApps(string json)
        {
            var list = new List<AppItem>();
            var root = JsonLite.Parse(json) as Dictionary<string, object?>;
            if (root == null) throw new FormatException("metadata.json is not a JSON object.");
            if (!root.TryGetValue("apps", out var appsObj) || appsObj is not List<object?> apps)
                throw new FormatException("metadata.json has no 'apps' array.");

            foreach (var item in apps)
            {
                if (item is not Dictionary<string, object?> d) continue;
                list.Add(new AppItem
                {
                    Id = JsonLite.Str(d, "id"),
                    Name = JsonLite.Str(d, "name"),
                    Version = JsonLite.Str(d, "version"),
                    Category = JsonLite.Str(d, "category"),
                    Description = JsonLite.Str(d, "description"),
                    Icon = JsonLite.Str(d, "icon"),
                    File = JsonLite.Str(d, "file"),
                    Url = JsonLite.Str(d, "url"),
                    // Accept both "install_args" (catalog) and "installArgs"/"InstallArgs".
                    InstallArgs = JsonLite.Str(d, "install_args") ?? JsonLite.Str(d, "installArgs"),
                    Type = JsonLite.Str(d, "type"),
                    Detect = JsonLite.Str(d, "detect"),
                    TileColor = JsonLite.Str(d, "tile_color") ?? JsonLite.Str(d, "tileColor")
                });
            }
            return list;
        }
    }
}
