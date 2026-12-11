using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace LOM_NoobStore
{
    // Windows 8.1 Start-screen style tile colours, grouped by category.
    internal static class TilePalette
    {
        private static readonly Dictionary<string, string> ByCategory =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Browsers", "#0F6CBD" },
                { "Development", "#68217A" },
                { "Documents", "#B71C1C" },
                { "Internet", "#2E7D32" },
                { "Media", "#E64A19" },
                { "Utilities", "#0078D7" },
                { "Security", "#F57C00" },
                { "Recording", "#C2185B" },
                { "Social", "#1976D2" },
                { "Games", "#388E3C" },
                { "Education", "#00838F" }
            };

        private static readonly string[] Fallback =
        {
            "#4617B4", "#0078D7", "#E64A19", "#2E7D32", "#C2185B", "#68217A", "#00838F", "#B71C1C"
        };

        public static Brush Get(AppItem app)
        {
            string? hex = app.TileColor;
            if (string.IsNullOrWhiteSpace(hex) && !string.IsNullOrEmpty(app.Category))
                ByCategory.TryGetValue(app.Category!, out hex);
            if (string.IsNullOrWhiteSpace(hex))
            {
                string key = app.Id ?? app.Name ?? "";
                int hash = 0;
                foreach (char c in key) hash = (hash * 31 + c) & 0x7FFFFFFF;
                hex = Fallback[hash % Fallback.Length];
            }

            try
            {
                var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
                brush.Freeze();
                return brush;
            }
            catch
            {
                return new SolidColorBrush(Color.FromRgb(0x46, 0x17, 0xB4));
            }
        }
    }
}
