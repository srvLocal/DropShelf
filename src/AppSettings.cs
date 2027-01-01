using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using Microsoft.Win32;

namespace DropShelf
{
    [DataContract]
    public class AppSettings
    {
        private const string AutoStartRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AutoStartValueName = "DropShelf";

        [DataMember]
        public bool Enabled { get; set; }

        [DataMember]
        public bool AutoStart { get; set; }

        [DataMember]
        public bool ShowTrayIcon { get; set; }

        [DataMember]
        public bool ShakeWhileDragging { get; set; }

        [DataMember]
        public bool ScreenEdgeTrigger { get; set; }

        [DataMember]
        public string ScreenEdgeSide { get; set; }

        [DataMember]
        public int ScreenEdgeDelayMs { get; set; }

        [DataMember]
        public int ShakeSensitivity { get; set; }

        [DataMember]
        public bool AutoCloseAfterDragOut { get; set; }

        [DataMember]
        public bool AutoHideEmptyShelf { get; set; }

        [DataMember]
        public bool AlwaysOnTop { get; set; }

        [DataMember]
        public bool QuickHotkeys { get; set; }

        [DataMember]
        public string HotkeyOpenShelf { get; set; }

        [DataMember]
        public string HotkeyPause { get; set; }

        [DataMember]
        public string HotkeySettings { get; set; }

        [DataMember]
        public string Language { get; set; }

        [DataMember]
        public string ThemeMode { get; set; }

        [DataMember]
        public bool PauseInFullscreen { get; set; }

        [DataMember]
        public bool AutoDetectGames { get; set; }

        [DataMember]
        public List<string> ExcludedProcesses { get; set; }

        [DataMember]
        public List<string> AutoExcludedWhitelist { get; set; }

        [DataMember]
        public List<string> AutoAddedProcesses { get; set; }

        public AppSettings()
        {
            ApplyDefaults();
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            ApplyDefaults();
        }

        private void ApplyDefaults()
        {
            Enabled = true;
            AutoStart = false;
            ShowTrayIcon = true;
            ShakeWhileDragging = true;
            ScreenEdgeTrigger = true;
            ScreenEdgeSide = "Right";
            ScreenEdgeDelayMs = 240;
            ShakeSensitivity = 6;
            AutoCloseAfterDragOut = true;
            AutoHideEmptyShelf = true;
            AlwaysOnTop = true;
            QuickHotkeys = true;
            HotkeyOpenShelf = "Ctrl+Alt+D";
            HotkeyPause = "Ctrl+Alt+P";
            HotkeySettings = "Ctrl+Alt+S";
            Language = "Auto";
            ThemeMode = "Auto";
            PauseInFullscreen = true;
            AutoDetectGames = true;
            ExcludedProcesses = new List<string>();
            AutoExcludedWhitelist = new List<string>();
            AutoAddedProcesses = new List<string>();
        }

        public void ResetToDefaults()
        {
            ApplyDefaults();
            Normalize();
        }

        public void Normalize()
        {
            if (ShakeSensitivity < 1) ShakeSensitivity = 1;
            else if (ShakeSensitivity > 10) ShakeSensitivity = 10;

            if (ScreenEdgeDelayMs < 100) ScreenEdgeDelayMs = 100;
            else if (ScreenEdgeDelayMs > 600) ScreenEdgeDelayMs = 600;

            ScreenEdgeSide = NormalizeEdgeSide(ScreenEdgeSide);
            Language = Localizer.NormalizeLanguageSetting(Language);
            ThemeMode = ThemePalette.NormalizeThemeMode(ThemeMode);

            HotkeyOpenShelf = HotkeySpec.NormalizeOrDefault(HotkeyOpenShelf, "Ctrl+Alt+D");
            HotkeyPause = HotkeySpec.NormalizeOrDefault(HotkeyPause, "Ctrl+Alt+P");
            HotkeySettings = HotkeySpec.NormalizeOrDefault(HotkeySettings, "Ctrl+Alt+S");

            ExcludedProcesses = NormalizeProcessList(ExcludedProcesses);
            AutoExcludedWhitelist = NormalizeProcessList(AutoExcludedWhitelist);
            AutoAddedProcesses = NormalizeProcessList(AutoAddedProcesses);
        }

        public static string NormalizeEdgeSide(string raw)
        {
            if (string.Equals(raw, "Left", StringComparison.OrdinalIgnoreCase)) return "Left";
            if (string.Equals(raw, "Both", StringComparison.OrdinalIgnoreCase)) return "Both";
            return "Right";
        }

        private static List<string> NormalizeProcessList(List<string> source)
        {
            List<string> normalized = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (source != null)
            {
                for (int i = 0; i < source.Count; i++)
                {
                    string item = NormalizeProcessName(source[i]);
                    if (item.Length > 0 && seen.Add(item))
                    {
                        normalized.Add(item);
                    }
                }
            }
            normalized.Sort(StringComparer.OrdinalIgnoreCase);
            return normalized;
        }

        public bool AddManualExclusion(string rawName)
        {
            string normalized = NormalizeProcessName(rawName);
            if (normalized.Length == 0) return false;

            bool changed = false;
            if (AutoExcludedWhitelist != null) changed = RemoveCaseInsensitive(AutoExcludedWhitelist, normalized) || changed;
            if (AutoAddedProcesses != null) changed = RemoveCaseInsensitive(AutoAddedProcesses, normalized) || changed;
            if (ExcludedProcesses == null) ExcludedProcesses = new List<string>();

            if (!ContainsCaseInsensitive(ExcludedProcesses, normalized))
            {
                ExcludedProcesses.Add(normalized);
                changed = true;
            }
            Normalize();
            return changed;
        }

        public bool AddAutoExclusion(string rawName)
        {
            string normalized = NormalizeProcessName(rawName);
            if (normalized.Length == 0) return false;

            if (ExcludedProcesses == null) ExcludedProcesses = new List<string>();
            if (ContainsCaseInsensitive(ExcludedProcesses, normalized)) return false;
            if (AutoExcludedWhitelist != null && ContainsCaseInsensitive(AutoExcludedWhitelist, normalized)) return false;
            if (AutoAddedProcesses == null) AutoAddedProcesses = new List<string>();

            ExcludedProcesses.Add(normalized);
            if (!ContainsCaseInsensitive(AutoAddedProcesses, normalized)) AutoAddedProcesses.Add(normalized);
            Normalize();
            return true;
        }

        public bool RemoveExclusion(string rawName)
        {
            string normalized = NormalizeProcessName(rawName);
            if (normalized.Length == 0) return false;

            bool removed = false;
            if (ExcludedProcesses != null) removed = RemoveCaseInsensitive(ExcludedProcesses, normalized);
            if (AutoAddedProcesses != null) RemoveCaseInsensitive(AutoAddedProcesses, normalized);
            if (AutoExcludedWhitelist == null) AutoExcludedWhitelist = new List<string>();
            if (!ContainsCaseInsensitive(AutoExcludedWhitelist, normalized)) AutoExcludedWhitelist.Add(normalized);
            Normalize();
            return removed;
        }

        public bool IsAutoAdded(string exeName)
        {
            if (AutoAddedProcesses == null || AutoAddedProcesses.Count == 0) return false;
            string normalized = NormalizeProcessName(exeName);
            return normalized.Length > 0 && ContainsCaseInsensitive(AutoAddedProcesses, normalized);
        }

        private static bool ContainsCaseInsensitive(List<string> list, string target)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], target, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static bool RemoveCaseInsensitive(List<string> list, string target)
        {
            bool removed = false;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (string.Equals(list[i], target, StringComparison.OrdinalIgnoreCase))
                {
                    list.RemoveAt(i);
                    removed = true;
                }
            }
            return removed;
        }

        public static string NormalizeProcessName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string trimmed = raw.Trim().Trim('"');
            if (trimmed.Length == 0) return string.Empty;

            int slashIdx = trimmed.LastIndexOfAny(new char[] { '\\', '/' });
            if (slashIdx >= 0 && slashIdx < trimmed.Length - 1)
            {
                trimmed = trimmed.Substring(slashIdx + 1);
            }

            trimmed = trimmed.Trim().ToLowerInvariant();
            if (trimmed.Length == 0) return string.Empty;
            if (!trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed + ".exe";
            }
            return trimmed;
        }

        public AppSettings Clone()
        {
            AppSettings copy = new AppSettings();
            copy.Enabled = Enabled;
            copy.AutoStart = AutoStart;
            copy.ShowTrayIcon = ShowTrayIcon;
            copy.ShakeWhileDragging = ShakeWhileDragging;
            copy.ScreenEdgeTrigger = ScreenEdgeTrigger;
            copy.ScreenEdgeSide = ScreenEdgeSide;
            copy.ScreenEdgeDelayMs = ScreenEdgeDelayMs;
            copy.ShakeSensitivity = ShakeSensitivity;
            copy.AutoCloseAfterDragOut = AutoCloseAfterDragOut;
            copy.AutoHideEmptyShelf = AutoHideEmptyShelf;
            copy.AlwaysOnTop = AlwaysOnTop;
            copy.QuickHotkeys = QuickHotkeys;
            copy.HotkeyOpenShelf = HotkeyOpenShelf;
            copy.HotkeyPause = HotkeyPause;
            copy.HotkeySettings = HotkeySettings;
            copy.Language = Language;
            copy.ThemeMode = ThemeMode;
            copy.PauseInFullscreen = PauseInFullscreen;
            copy.AutoDetectGames = AutoDetectGames;
            copy.ExcludedProcesses = new List<string>(ExcludedProcesses ?? new List<string>());
            copy.AutoExcludedWhitelist = new List<string>(AutoExcludedWhitelist ?? new List<string>());
            copy.AutoAddedProcesses = new List<string>(AutoAddedProcesses ?? new List<string>());
            copy.Normalize();
            return copy;
        }

        public static bool IsPortableMode(string exeDirectory)
        {
            if (string.IsNullOrEmpty(exeDirectory)) return false;
            try
            {
                return File.Exists(Path.Combine(exeDirectory, "portable.txt"));
            }
            catch
            {
                return false;
            }
        }

        public static bool IsCurrentProcessPortable()
        {
            try
            {
                return IsPortableMode(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location));
            }
            catch
            {
                return false;
            }
        }

        public static string ResolveSettingsPath(string exeDirectory, string appDataDirectory)
        {
            if (IsPortableMode(exeDirectory))
            {
                return Path.Combine(exeDirectory, "settings.json");
            }
            return Path.Combine(appDataDirectory, "DropShelf", "settings.json");
        }

        public static string GetDefaultSettingsPath()
        {
            string exeDir = null;
            try
            {
                exeDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            }
            catch
            {
                exeDir = null;
            }
            return ResolveSettingsPath(exeDir, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
        }

        public static AppSettings Load(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    AppSettings defaults = new AppSettings();
                    defaults.Normalize();
                    return defaults;
                }

                byte[] bytes = File.ReadAllBytes(path);
                if (bytes.Length == 0)
                {
                    AppSettings defaults = new AppSettings();
                    defaults.Normalize();
                    return defaults;
                }

                int offset = 0;
                if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                {
                    offset = 3;
                }

                using (MemoryStream ms = new MemoryStream(bytes, offset, bytes.Length - offset))
                {
                    DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppSettings));
                    AppSettings loaded = serializer.ReadObject(ms) as AppSettings;
                    if (loaded == null) loaded = new AppSettings();
                    loaded.Normalize();
                    return loaded;
                }
            }
            catch
            {
                AppSettings defaults = new AppSettings();
                defaults.Normalize();
                return defaults;
            }
        }

        public static void Save(AppSettings settings, string path)
        {
            if (settings == null || string.IsNullOrEmpty(path)) return;
            settings.Normalize();

            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string tempPath = path + ".tmp";
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppSettings));
            using (MemoryStream ms = new MemoryStream())
            {
                serializer.WriteObject(ms, settings);
                File.WriteAllBytes(tempPath, ms.ToArray());
            }

            try
            {
                if (File.Exists(path))
                {
                    File.Replace(tempPath, path, null);
                }
                else
                {
                    File.Move(tempPath, path);
                }
            }
            catch
            {
                try
                {
                    File.Copy(tempPath, path, true);
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                }
                catch { }
            }
        }

        public static void Export(AppSettings settings, string path)
        {
            if (settings == null || string.IsNullOrEmpty(path))
            {
                throw new ArgumentException("Invalid settings export target.");
            }
            settings.Normalize();
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppSettings));
            using (MemoryStream ms = new MemoryStream())
            {
                serializer.WriteObject(ms, settings);
                File.WriteAllBytes(path, ms.ToArray());
            }
        }

        public static bool TryImport(string path, out AppSettings imported, out string error)
        {
            imported = null;
            error = null;

            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    error = "File not found.";
                    return false;
                }

                byte[] bytes = File.ReadAllBytes(path);
                if (bytes.Length == 0)
                {
                    error = "File is empty.";
                    return false;
                }

                int offset = (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) ? 3 : 0;
                string text = System.Text.Encoding.UTF8.GetString(bytes, offset, bytes.Length - offset).Trim();
                if (!text.StartsWith("{", StringComparison.Ordinal))
                {
                    error = "Invalid JSON object.";
                    return false;
                }

                string[] keys = new string[]
                {
                    "\"ShakeWhileDragging\"",
                    "\"ScreenEdgeTrigger\"",
                    "\"ScreenEdgeSide\"",
                    "\"ShakeSensitivity\"",
                    "\"HotkeyOpenShelf\"",
                    "\"HotkeyPause\"",
                    "\"HotkeySettings\"",
                    "\"Enabled\"",
                    "\"ThemeMode\"",
                    "\"AutoCloseAfterDragOut\""
                };

                bool recognized = false;
                for (int i = 0; i < keys.Length; i++)
                {
                    if (text.IndexOf(keys[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        recognized = true;
                        break;
                    }
                }

                if (!recognized)
                {
                    error = "JSON does not contain DropShelf settings.";
                    return false;
                }

                using (MemoryStream ms = new MemoryStream(bytes, offset, bytes.Length - offset))
                {
                    DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppSettings));
                    AppSettings loaded = serializer.ReadObject(ms) as AppSettings;
                    if (loaded == null)
                    {
                        error = "Could not deserialize settings.";
                        return false;
                    }
                    loaded.Normalize();
                    imported = loaded;
                    return true;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static void ApplyAutoStart(bool enable, string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AutoStartRegistryPath, true))
                {
                    if (key == null) return;
                    if (enable && !string.IsNullOrEmpty(exePath))
                    {
                        key.SetValue(AutoStartValueName, "\"" + exePath + "\"", RegistryValueKind.String);
                    }
                    else if (key.GetValue(AutoStartValueName) != null)
                    {
                        key.DeleteValue(AutoStartValueName, false);
                    }
                }
            }
            catch { }
        }

        public static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AutoStartRegistryPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(AutoStartValueName);
                    return val != null && !string.IsNullOrWhiteSpace(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
