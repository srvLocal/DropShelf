using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace DropShelf
{
    public sealed class DiscoveredGame
    {
        public string DisplayName { get; set; }
        public string ExeName { get; set; }
        public string Folder { get; set; }

        public override string ToString()
        {
            return DisplayName + " — " + ExeName;
        }
    }

    public static class GameDetector
    {
        private static readonly HashSet<string> IgnoredExactExes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "steam.exe", "steamwebhelper.exe", "steamerrorreporter.exe", "steamerrorreporter64.exe",
            "gameoverlayui.exe", "wallpaper32.exe", "wallpaper64.exe", "ui32.exe",
            "losslessscaling.exe", "soundpad.exe", "blender.exe", "aseprite.exe",
            "obs64.exe", "obs32.exe", "sharex.exe", "epicgameslauncher.exe", "epicwebhelper.exe",
            "riotclientservices.exe", "riotclientux.exe", "riotclientcrashhandler.exe",
            "battle.net.exe", "agent.exe", "upc.exe", "ubisoftconnect.exe",
            "eadesktop.exe", "eabackgroundservice.exe", "galaxyclient.exe",
            "playnite.desktopapp.exe", "playnite.fullscreenapp.exe", "discord.exe",
            "chrome.exe", "msedge.exe", "firefox.exe", "opera.exe", "brave.exe",
            "vlc.exe", "mpv.exe", "explorer.exe", "vgc.exe", "vgtray.exe",
            "dxsetup.exe", "vcredist_x64.exe", "vcredist_x86.exe", "vc_redist.x64.exe", "vc_redist.x86.exe",
            "unitycrashhandler64.exe", "unitycrashhandler32.exe", "unrealcefsubprocess.exe",
            "easyanticheat_eos_setup.exe", "start_protected_game.exe", "7z.exe", "7za.exe", "patcher.exe"
        };

        private static readonly string[] IgnoredSubstrings = new string[]
        {
            "unins", "setup", "redist", "crashreport", "crashhandler", "updater", "launcher",
            "anticheat", "beservice", "eac_", "prereq", "vc_redist", "vcredist",
            "installscript", "configurator", "benchmark"
        };

        private static readonly string[] GameDirectoryMarkers = new string[]
        {
            @"\steamapps\common\", @"\epic games\", @"\riot games\", @"\battle.net\",
            @"\gog games\", @"\gog galaxy\games\", @"\ea games\", @"\origin games\",
            @"\ubisoft game launcher\games\", @"\xboxgames\", @"\hoyoplay\games\",
            @"\wargaming.net\", @"\lesta\", @"\games\"
        };

        private static readonly HashSet<string> KnownProtectedGames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "valorant.exe", "valorant-win64-shipping.exe", "fortniteclient-win64-shipping.exe",
            "cs2.exe", "dota2.exe", "league of legends.exe", "r5apex.exe", "r5apex_dx12.exe",
            "tslgame.exe", "rainbowsix.exe", "rainbowsix_vulkan.exe", "destiny2.exe",
            "overwatch.exe", "escapefromtarkov.exe", "rustclient.exe", "helldivers2.exe",
            "deadlock.exe", "marvel-win64-shipping.exe", "genshinimpact.exe", "starrail.exe",
            "zenlesszonezero.exe", "worldoftanks.exe", "aces.exe", "cod.exe", "bf2042.exe",
            "eldenring.exe", "cyberpunk2077.exe", "gta5.exe", "gta5_enhanced.exe", "rdr2.exe"
        };

        private static readonly object CacheLock = new object();
        private static List<string> _cachedSteamRoots;
        private static DateTime _cacheExpiresUtc = DateTime.MinValue;

        public static List<string> ParseSteamLibraryPaths(string vdfContent)
        {
            List<string> results = new List<string>();
            if (string.IsNullOrEmpty(vdfContent)) return results;
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            MatchCollection matches = Regex.Matches(vdfContent, "\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
            for (int i = 0; i < matches.Count; i++)
            {
                string raw = matches[i].Groups[1].Value;
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string path = raw.Replace("\\\\", "\\").Replace('/', '\\').TrimEnd('\\');
                if (path.Length > 0 && seen.Add(path)) results.Add(path);
            }
            return results;
        }

        public static bool IsIgnoredUtilityExecutable(string exeName)
        {
            string normalized = AppSettings.NormalizeProcessName(exeName);
            if (normalized.Length == 0 || IgnoredExactExes.Contains(normalized)) return true;
            for (int i = 0; i < IgnoredSubstrings.Length; i++)
            {
                if (normalized.IndexOf(IgnoredSubstrings[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        public static bool IsKnownProtectedGameExecutable(string exeName)
        {
            string normalized = AppSettings.NormalizeProcessName(exeName);
            return normalized.Length > 0 && !IsIgnoredUtilityExecutable(normalized) && KnownProtectedGames.Contains(normalized);
        }

        public static bool IsGameExecutablePath(string fullPath, IList<string> extraLibraryRoots)
        {
            if (string.IsNullOrWhiteSpace(fullPath)) return false;
            string normalizedPath = fullPath.Trim().Trim('"').Replace('/', '\\');
            string exeName = AppSettings.NormalizeProcessName(normalizedPath);
            if (exeName.Length == 0 || IsIgnoredUtilityExecutable(exeName)) return false;

            string lowerPath = normalizedPath.ToLowerInvariant();
            if (extraLibraryRoots != null)
            {
                for (int i = 0; i < extraLibraryRoots.Count; i++)
                {
                    string root = extraLibraryRoots[i];
                    if (string.IsNullOrWhiteSpace(root)) continue;
                    string normRoot = root.Trim().Replace('/', '\\').TrimEnd('\\').ToLowerInvariant() + "\\";
                    if (lowerPath.StartsWith(normRoot, StringComparison.Ordinal)) return true;
                }
            }

            for (int i = 0; i < GameDirectoryMarkers.Length; i++)
            {
                if (lowerPath.IndexOf(GameDirectoryMarkers[i], StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }

        public static List<string> GetSteamLibraryRootsCached()
        {
            lock (CacheLock)
            {
                if (_cachedSteamRoots != null && DateTime.UtcNow < _cacheExpiresUtc) return _cachedSteamRoots;
                _cachedSteamRoots = GetSteamLibraryRoots();
                _cacheExpiresUtc = DateTime.UtcNow.AddMinutes(5);
                return _cachedSteamRoots;
            }
        }

        public static List<string> GetSteamLibraryRoots()
        {
            List<string> roots = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> steamInstalls = new List<string>();
            TryAddRegistryPath(Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath", steamInstalls);
            TryAddRegistryPath(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", steamInstalls);
            TryAddRegistryPath(Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath", steamInstalls);

            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (!string.IsNullOrEmpty(pf86)) steamInstalls.Add(Path.Combine(pf86, "Steam"));

            for (int i = 0; i < steamInstalls.Count; i++)
            {
                string dir = steamInstalls[i].Replace('/', '\\').TrimEnd('\\');
                AddRoot(Path.Combine(dir, "steamapps", "common"), seen, roots);
                string vdfPath = Path.Combine(dir, "steamapps", "libraryfolders.vdf");
                try
                {
                    if (File.Exists(vdfPath))
                    {
                        List<string> libs = ParseSteamLibraryPaths(File.ReadAllText(vdfPath));
                        for (int j = 0; j < libs.Count; j++) AddRoot(Path.Combine(libs[j], "steamapps", "common"), seen, roots);
                    }
                }
                catch { }
            }
            return roots;
        }

        private static void TryAddRegistryPath(RegistryKey hive, string subKey, string name, List<string> target)
        {
            try
            {
                using (RegistryKey key = hive.OpenSubKey(subKey, false))
                {
                    if (key == null) return;
                    object val = key.GetValue(name);
                    if (val != null && !string.IsNullOrWhiteSpace(val.ToString())) target.Add(val.ToString().Trim());
                }
            }
            catch { }
        }

        private static void AddRoot(string path, HashSet<string> seen, List<string> target)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            string norm = path.Replace('/', '\\').TrimEnd('\\');
            if (seen.Add(norm)) target.Add(norm);
        }

        public static List<DiscoveredGame> ScanInstalledGames()
        {
            List<string> scanRoots = new List<string>();
            HashSet<string> seenRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            List<string> steamRoots = GetSteamLibraryRoots();
            for (int i = 0; i < steamRoots.Count; i++) AddExistingRoot(steamRoots[i], seenRoots, scanRoots);

            try
            {
                DriveInfo[] drives = DriveInfo.GetDrives();
                string[] rel = new string[]
                {
                    "Games", "Epic Games", "Riot Games", "GOG Games", "XboxGames",
                    @"Program Files\Epic Games", @"Program Files (x86)\Epic Games",
                    @"Program Files (x86)\GOG Galaxy\Games", @"Program Files\EA Games",
                    @"Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games"
                };
                for (int d = 0; d < drives.Length; d++)
                {
                    if (drives[d].DriveType != DriveType.Fixed || !drives[d].IsReady) continue;
                    string root = drives[d].RootDirectory.FullName;
                    for (int r = 0; r < rel.Length; r++) AddExistingRoot(Path.Combine(root, rel[r]), seenRoots, scanRoots);
                }
            }
            catch { }

            List<DiscoveredGame> found = new List<DiscoveredGame>();
            HashSet<string> seenExes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int scanned = 0;

            for (int r = 0; r < scanRoots.Count && scanned < 350; r++)
            {
                string[] gameDirs;
                try { gameDirs = Directory.GetDirectories(scanRoots[r]); } catch { continue; }
                for (int g = 0; g < gameDirs.Length && scanned < 350; g++)
                {
                    string dir = gameDirs[g];
                    string folderName = Path.GetFileName(dir);
                    if (string.IsNullOrWhiteSpace(folderName)) continue;
                    string lower = folderName.ToLowerInvariant();
                    if (lower.Contains("steamworks") || lower.Contains("redistributable") || lower == "wallpaper_engine" || lower == "common") continue;

                    scanned++;
                    string bestExe = null;
                    long bestScore = -1;
                    CollectCandidates(dir, 0, 2, folderName.Replace(" ", "").ToLowerInvariant(), ref bestExe, ref bestScore);
                    if (string.IsNullOrEmpty(bestExe)) continue;

                    string exeName = AppSettings.NormalizeProcessName(bestExe);
                    if (exeName.Length > 0 && seenExes.Add(exeName))
                    {
                        DiscoveredGame item = new DiscoveredGame();
                        item.DisplayName = folderName;
                        item.ExeName = exeName;
                        item.Folder = dir;
                        found.Add(item);
                    }
                }
            }

            found.Sort(delegate(DiscoveredGame a, DiscoveredGame b)
            {
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });
            return found;
        }

        private static void AddExistingRoot(string path, HashSet<string> seen, List<string> target)
        {
            string norm = path.Replace('/', '\\').TrimEnd('\\');
            try
            {
                if (seen.Add(norm) && Directory.Exists(norm)) target.Add(norm);
            }
            catch { }
        }

        private static void CollectCandidates(string dir, int depth, int maxDepth, string folderHint, ref string bestPath, ref long bestScore)
        {
            string[] files;
            try { files = Directory.GetFiles(dir, "*.exe"); } catch { return; }
            for (int i = 0; i < files.Length; i++)
            {
                string file = files[i];
                if (IsIgnoredUtilityExecutable(Path.GetFileName(file))) continue;
                long len;
                try { len = new FileInfo(file).Length; } catch { continue; }
                if (len < 100 * 1024) continue;

                long score = len;
                string stem = Path.GetFileNameWithoutExtension(file).Replace(" ", "").ToLowerInvariant();
                if (depth == 0) score += 50L * 1024 * 1024;
                if (folderHint.Length >= 3 && (stem.Contains(folderHint) || folderHint.Contains(stem))) score += 100L * 1024 * 1024;
                if (stem.EndsWith("-win64-shipping", StringComparison.Ordinal)) score += 150L * 1024 * 1024;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestPath = file;
                }
            }

            if (depth >= maxDepth) return;
            string[] subs;
            try { subs = Directory.GetDirectories(dir); } catch { return; }
            int limit = Math.Min(subs.Length, 16);
            for (int i = 0; i < limit; i++)
            {
                string subName = (Path.GetFileName(subs[i]) ?? string.Empty).ToLowerInvariant();
                if (subName == "_commonredist" || subName == "redist" || subName == "directx" || subName == "logs" || subName == "content") continue;
                CollectCandidates(subs[i], depth + 1, maxDepth, folderHint, ref bestPath, ref bestScore);
            }
        }
    }
}
