using System;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace AntigravityHud
{
    internal sealed class UserConfig
    {
        public string AnchorMode = "taskbar-auto"; // "taskbar-auto" | "custom" | "window-follow"
        public int CustomX;
        public int CustomY;
        public string HorizontalAlign = "right"; // "right" | "left"
        public string VerticalAlign = "bottom"; // "top" | "bottom"
        public int WinOffsetX = 240;
        public int WinOffsetY = 28;
        public string MonitorDeviceName = "";
        public bool PositionLocked = false;
        public string Language = "auto"; // "auto" | "zh" | "en"
        public bool AutoMemoryGuard = false; // Opt-in only
        public string ScaleMode = "auto"; // "auto" | "256k" | "1m"
        public string BarStyle = "compact"; // "short" | "minimal" | "compact" | "labeled" | "full" | "custom"
        public int BarCustomWidth = 0; // Uncapped free logical width when user stretches capsule; 0 = preset auto
        public int BarCustomHeight = 0; // Free logical height for dynamic font/icon scaling; 0 = default 30px
        public string ThemeMode = "auto"; // "auto" | "light" | "dark"
        public bool LiquidGlass = false; // Crisp solid surface by default; optional SDF Liquid Glass in right-click menu

        public bool IsWindowFollow
        {
            get { return string.Equals(AnchorMode, "window-follow", StringComparison.OrdinalIgnoreCase); }
        }

        public bool IsNonDefaultAnchor
        {
            get { return !string.Equals(AnchorMode, "taskbar-auto", StringComparison.OrdinalIgnoreCase); }
        }
    }

    internal static class ConfigStore
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "AntigravityHUD";

        public static string ConfigDir
        {
            get
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(localApp, "AntigravityHUD");
            }
        }

        public static string ConfigFilePath
        {
            get { return Path.Combine(ConfigDir, "config.json"); }
        }

        public static UserConfig Load()
        {
            var cfg = new UserConfig();
            try
            {
                string fp = ConfigFilePath;
                if (!File.Exists(fp)) return cfg;
                string raw = File.ReadAllText(fp, Encoding.UTF8);
                if (string.IsNullOrEmpty(raw)) return cfg;

                string anchor = JsonFastHelper.ExtractString(raw, "anchorMode", 0);
                if (anchor == "custom" || anchor == "taskbar-auto" || anchor == "window-follow") cfg.AnchorMode = anchor;

                long cx = JsonFastHelper.ExtractLong(raw, "customX");
                long cy = JsonFastHelper.ExtractLong(raw, "customY");
                cfg.CustomX = (int)cx;
                cfg.CustomY = (int)cy;

                string align = JsonFastHelper.ExtractString(raw, "horizontalAlign", 0);
                if (align == "left" || align == "right") cfg.HorizontalAlign = align;

                string valign = JsonFastHelper.ExtractString(raw, "verticalAlign", 0);
                if (valign == "top" || valign == "bottom") cfg.VerticalAlign = valign;

                if (raw.IndexOf("\"winOffsetX\"", StringComparison.Ordinal) >= 0)
                    cfg.WinOffsetX = (int)JsonFastHelper.ExtractLong(raw, "winOffsetX");
                if (raw.IndexOf("\"winOffsetY\"", StringComparison.Ordinal) >= 0)
                    cfg.WinOffsetY = (int)JsonFastHelper.ExtractLong(raw, "winOffsetY");

                string mon = JsonFastHelper.ExtractString(raw, "monitorDeviceName", 0);
                if (!string.IsNullOrEmpty(mon)) cfg.MonitorDeviceName = mon;

                cfg.PositionLocked = ExtractBool(raw, "positionLocked", false);

                string lang = JsonFastHelper.ExtractString(raw, "language", 0);
                if (lang == "auto" || lang == "zh" || lang == "en") cfg.Language = lang;

                cfg.AutoMemoryGuard = ExtractBool(raw, "autoMemoryGuard", false);

                string scale = JsonFastHelper.ExtractString(raw, "scaleMode", 0);
                if (scale == "auto" || scale == "256k" || scale == "1m") cfg.ScaleMode = scale;

                string barStyle = JsonFastHelper.ExtractString(raw, "barStyle", 0);
                if (barStyle == "short" || barStyle == "compact" || barStyle == "labeled" ||
                    barStyle == "minimal" || barStyle == "full" || barStyle == "custom")
                {
                    cfg.BarStyle = barStyle;
                }

                if (raw.IndexOf("\"barCustomWidth\"", StringComparison.Ordinal) >= 0)
                {
                    int bw = (int)JsonFastHelper.ExtractLong(raw, "barCustomWidth");
                    cfg.BarCustomWidth = bw > 0 ? Math.Max(56, Math.Min(3840, bw)) : 0;
                }

                if (raw.IndexOf("\"barCustomHeight\"", StringComparison.Ordinal) >= 0)
                {
                    int bh = (int)JsonFastHelper.ExtractLong(raw, "barCustomHeight");
                    cfg.BarCustomHeight = bh > 0 ? Math.Max(22, Math.Min(60, bh)) : 0;
                }

                string theme = JsonFastHelper.ExtractString(raw, "themeMode", 0);
                if (theme == "auto" || theme == "light" || theme == "dark") cfg.ThemeMode = theme;

                cfg.LiquidGlass = ExtractBool(raw, "liquidGlass", false);
            }
            catch { }
            return cfg;
        }

        public static void Save(UserConfig cfg)
        {
            if (cfg == null) return;
            try
            {
                string dir = ConfigDir;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                var sb = new StringBuilder(460);
                sb.AppendLine("{");
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"anchorMode\": \"{0}\",\n", EscapeJson(cfg.AnchorMode ?? "taskbar-auto"));
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"customX\": {0},\n", cfg.CustomX);
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"customY\": {0},\n", cfg.CustomY);
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"horizontalAlign\": \"{0}\",\n", EscapeJson(cfg.HorizontalAlign ?? "right"));
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"verticalAlign\": \"{0}\",\n", EscapeJson(cfg.VerticalAlign ?? "bottom"));
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"winOffsetX\": {0},\n", cfg.WinOffsetX);
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"winOffsetY\": {0},\n", cfg.WinOffsetY);
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"monitorDeviceName\": \"{0}\",\n", EscapeJson(cfg.MonitorDeviceName ?? ""));
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"positionLocked\": {0},\n", cfg.PositionLocked ? "true" : "false");
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"language\": \"{0}\",\n", EscapeJson(cfg.Language ?? "auto"));
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"autoMemoryGuard\": {0},\n", cfg.AutoMemoryGuard ? "true" : "false");
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"scaleMode\": \"{0}\",\n", EscapeJson(cfg.ScaleMode ?? "auto"));
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"barStyle\": \"{0}\",\n", EscapeJson(cfg.BarStyle ?? "compact"));
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"barCustomWidth\": {0},\n", cfg.BarCustomWidth);
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"barCustomHeight\": {0},\n", cfg.BarCustomHeight);
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"themeMode\": \"{0}\",\n", EscapeJson(cfg.ThemeMode ?? "auto"));
                sb.AppendFormat(CultureInfo.InvariantCulture, "  \"liquidGlass\": {0}\n", cfg.LiquidGlass ? "true" : "false");
                sb.AppendLine("}");

                string fp = ConfigFilePath;
                string tmp = fp + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(fp))
                {
                    File.Delete(fp);
                }
                File.Move(tmp, fp);
            }
            catch { }
        }

        public static bool IsAutostartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(RunValueName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool SetAutostart(bool enable, string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return false;
                    if (enable)
                    {
                        if (string.IsNullOrEmpty(exePath)) return false;
                        key.SetValue(RunValueName, "\"" + exePath + "\"", RegistryValueKind.String);
                    }
                    else
                    {
                        if (key.GetValue(RunValueName) != null)
                            key.DeleteValue(RunValueName, false);
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool ExtractBool(string raw, string key, bool fallback)
        {
            string needle = "\"" + key + "\"";
            int idx = raw.IndexOf(needle, StringComparison.Ordinal);
            if (idx < 0) return fallback;
            int colon = raw.IndexOf(':', idx + needle.Length);
            if (colon < 0) return fallback;
            int p = colon + 1;
            while (p < raw.Length && (raw[p] == ' ' || raw[p] == '\t' || raw[p] == '\r' || raw[p] == '\n')) p++;
            if (p + 4 <= raw.Length && string.Compare(raw, p, "true", 0, 4, StringComparison.OrdinalIgnoreCase) == 0) return true;
            if (p + 5 <= raw.Length && string.Compare(raw, p, "false", 0, 5, StringComparison.OrdinalIgnoreCase) == 0) return false;
            return fallback;
        }

        private static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "");
        }
    }
}
