using System;
using System.Windows;
using System.Windows.Media;

namespace LOM_NoobStore
{
    // Applies the Light/Dark theme, accent colour and row density by replacing
    // application-level resources. XAML uses DynamicResource so everything updates live.
    internal static class ThemeManager
    {
        public static void Apply(AppSettings s)
        {
            bool dark = string.Equals(s.Theme, "Dark", StringComparison.OrdinalIgnoreCase);
            string accent, accentDark;
            AccentColors(s.Accent, out accent, out accentDark);

            if (dark)
            {
                Set("Brush.Window", "#1B1B21");
                Set("Brush.Text", "#ECECF1");
                Set("Brush.Muted", "#A8A8B8");
                Set("Brush.Subtle", "#8C8C9C");
                Set("Brush.Card", "#25252D");
                Set("Brush.Panel", "#2E2E38");
                Set("Brush.Border", "#3A3A46");
                Set("Brush.Input", "#2A2A33");
                Set("Brush.Overlay", "#CC000000");
                Set("Brush.ProgressBg", "#3A3A46");
                Set("Brush.SidebarMuted", "#C9C9DA");
                Set("Brush.Danger", "#EF5350");
            }
            else
            {
                Set("Brush.Window", "#FFFFFF");
                Set("Brush.Text", "#333333");
                Set("Brush.Muted", "#777777");
                Set("Brush.Subtle", "#999999");
                Set("Brush.Card", "#FFFFFF");
                Set("Brush.Panel", "#F3F0FB");
                Set("Brush.Border", "#EEEEEE");
                Set("Brush.Input", "#FFFFFF");
                Set("Brush.Overlay", "#B31A1A2E");
                Set("Brush.ProgressBg", "#EDE7F6");
                Set("Brush.SidebarMuted", "#B39DDB");
                Set("Brush.Danger", "#C62828");
            }

            Set("Brush.Accent", accent);
            Set("Brush.AccentDark", accentDark);
            Set("Brush.Sidebar", accentDark);
            Set("Brush.SidebarText", "#FFFFFF");
            Set("Brush.OnAccent", "#FFFFFF");

            ApplyDensity(s.Density);
            ApplyTileScale(s.TileSize);
        }

        public static void ApplyTileScale(string? scale)
        {
            var r = Application.Current.Resources;
            switch ((scale ?? "Medium").Trim().ToLowerInvariant())
            {
                case "small":
                    r["TileSize"] = 140.0;
                    r["TileIcon"] = 42.0;
                    break;
                case "large":
                    r["TileSize"] = 210.0;
                    r["TileIcon"] = 72.0;
                    break;
                default:
                    r["TileSize"] = 168.0;
                    r["TileIcon"] = 56.0;
                    break;
            }
        }

        public static void ApplyDensity(string density)
        {
            bool compact = string.Equals(density, "Compact", StringComparison.OrdinalIgnoreCase);
            var r = Application.Current.Resources;

            r["RowMargin"] = compact ? new Thickness(0, 7, 0, 9) : new Thickness(0, 14, 0, 22);
            r["RowPadding"] = compact ? new Thickness(0, 0, 0, 9) : new Thickness(0, 0, 0, 22);
            r["IconBox"] = compact ? 64.0 : 90.0;
            r["IconImg"] = compact ? 44.0 : 64.0;
            r["RowNameFont"] = compact ? 18.0 : 22.0;
            r["RowDescFont"] = compact ? 12.0 : 13.0;
            // Tile dimensions are controlled by the separate Tile size setting.
        }

        private static void AccentColors(string? name, out string accent, out string dark)
        {
            switch ((name ?? "Purple").Trim().ToLowerInvariant())
            {
                case "blue": accent = "#1565C0"; dark = "#0D3F7A"; break;
                case "teal": accent = "#00796B"; dark = "#005048"; break;
                case "green": accent = "#2E7D32"; dark = "#1B5120"; break;
                case "orange": accent = "#E65100"; dark = "#A83A00"; break;
                case "red": accent = "#C62828"; dark = "#8A1717"; break;
                case "pink": accent = "#AD1457"; dark = "#7A0E3D"; break;
                default: accent = "#4617B4"; dark = "#31107F"; break;
            }
        }

        private static void Set(string key, string hex)
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(hex);
                Application.Current.Resources[key] = new SolidColorBrush(color);
            }
            catch { /* ignore bad colour */ }
        }
    }
}
