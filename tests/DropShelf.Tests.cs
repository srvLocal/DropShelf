using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Text;
using DropShelf;

namespace DropShelf.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        private static int Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("Running DropShelf unit tests...");

            Run("Test_AppVersion_Formatting", Test_AppVersion_Formatting);
            Run("Test_DragShake_TriggersOnlyWhenLmbDown", Test_DragShake_TriggersOnlyWhenLmbDown);
            Run("Test_DragShake_HorizontalAndDiagonal_Trigger", Test_DragShake_HorizontalAndDiagonal_Trigger);
            Run("Test_DragShake_StraightDragAndJitter_Rejected", Test_DragShake_StraightDragAndJitter_Rejected);
            Run("Test_DragShake_SensitivityScaling", Test_DragShake_SensitivityScaling);
            Run("Test_DragShake_LmbReleaseResetsState", Test_DragShake_LmbReleaseResetsState);
            Run("Test_EdgeDwell_RightLeftBoth_AndCooldown", Test_EdgeDwell_RightLeftBoth_AndCooldown);
            Run("Test_EdgeDwell_ReleaseOrLeaveEdge_Resets", Test_EdgeDwell_ReleaseOrLeaveEdge_Resets);
            Run("Test_ShelfCollection_AddDeduplicateAndRemove", Test_ShelfCollection_AddDeduplicateAndRemove);
            Run("Test_ShelfCollection_TextSnippetAndImageClip", Test_ShelfCollection_TextSnippetAndImageClip);
            Run("Test_ShelfCollection_FormatByteSize_RuEn", Test_ShelfCollection_FormatByteSize_RuEn);
            Run("Test_ShelfStorage_CreateZipArchive_ValidEntries", Test_ShelfStorage_CreateZipArchive_ValidEntries);
            Run("Test_HotkeySpec_ParseFormatAndSafety", Test_HotkeySpec_ParseFormatAndSafety);
            Run("Test_AppSettings_DefaultsSaveLoadClamping", Test_AppSettings_DefaultsSaveLoadClamping);
            Run("Test_AppSettings_CorruptFallbackAndPortableMode", Test_AppSettings_CorruptFallbackAndPortableMode);
            Run("Test_AppSettings_ExportImportAndReset", Test_AppSettings_ExportImportAndReset);
            Run("Test_AppSettings_ExclusionsAndWhitelist", Test_AppSettings_ExclusionsAndWhitelist);
            Run("Test_GameGuard_FullscreenRect", Test_GameGuard_FullscreenRect);
            Run("Test_GameGuard_ProcessExclusionAndElevatedShell", Test_GameGuard_ProcessExclusionAndElevatedShell);
            Run("Test_GameDetector_SteamVdfAndPaths", Test_GameDetector_SteamVdfAndPaths);
            Run("Test_Localizer_ParityAndItemPlurals", Test_Localizer_ParityAndItemPlurals);
            Run("Test_ThemePalette_Modes", Test_ThemePalette_Modes);
            Run("Test_UpdateChecker_VersionAndAssetUrl", Test_UpdateChecker_VersionAndAssetUrl);
            Run("Test_AppLogger_WritesAndRotates", Test_AppLogger_WritesAndRotates);

            Console.WriteLine();
            Console.WriteLine(string.Format("Results: {0} passed, {1} failed", _passed, _failed));
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine("  [PASS] " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("  [FAIL] " + name + ": " + ex.Message);
            }
        }

        private static void AssertTrue(bool cond, string msg) { if (!cond) throw new Exception(msg); }
        private static void AssertFalse(bool cond, string msg) { if (cond) throw new Exception(msg); }
        private static void AssertEqual<T>(T exp, T act, string msg)
        {
            if (!EqualityComparer<T>.Default.Equals(exp, act))
                throw new Exception(string.Format("{0} (expected: {1}, actual: {2})", msg, exp, act));
        }

        private static bool FeedShake(DragShakeDetector det, double sx, double sy, double ax, double ay, int halves, int stepMs, double dpi, int sens, bool lmb)
        {
            long t = 1000;
            bool trig = false;
            det.Feed(sx, sy, dpi, t, sens, lmb);
            for (int c = 1; c <= halves; c++)
            {
                double tx = (c % 2 == 1) ? sx + ax : sx;
                double ty = (c % 2 == 1) ? sy + ay : sy;
                double px = (c % 2 == 1) ? sx : sx + ax;
                double py = (c % 2 == 1) ? sy : sy + ay;
                for (int s = 1; s <= 4; s++)
                {
                    t += stepMs;
                    double f = s / 4.0;
                    if (det.Feed(px + (tx - px) * f, py + (ty - py) * f, dpi, t, sens, lmb)) trig = true;
                }
            }
            return trig;
        }

        private static void Test_AppVersion_Formatting()
        {
            AssertEqual("1.0.0.0", AppVersion.Full, "Full");
            AssertEqual("1.0.0", AppVersion.Display, "Display");
            AssertEqual("v1.0", AppVersion.Badge, "Badge");
            AssertEqual("v1.2.3", AppVersion.FormatBadge(new Version(1, 2, 3, 0)), "Patch badge");
        }

        private static void Test_DragShake_TriggersOnlyWhenLmbDown()
        {
            DragShakeDetector det = new DragShakeDetector();
            AssertFalse(FeedShake(det, 500, 400, 140, 0, 5, 10, 1.0, 6, false), "Shake without LMB must NOT trigger");
            AssertTrue(FeedShake(det, 500, 400, 140, 0, 5, 10, 1.0, 6, true), "Shake with LMB MUST trigger");
        }

        private static void Test_DragShake_HorizontalAndDiagonal_Trigger()
        {
            DragShakeDetector h = new DragShakeDetector();
            DragShakeDetector d = new DragShakeDetector();
            AssertTrue(FeedShake(h, 600, 500, 140, 0, 5, 10, 1.0, 6, true), "Horizontal drag-shake");
            AssertTrue(FeedShake(d, 600, 500, 110, 90, 5, 10, 1.25, 6, true), "Diagonal DPI-scaled drag-shake");
        }

        private static void Test_DragShake_StraightDragAndJitter_Rejected()
        {
            DragShakeDetector straight = new DragShakeDetector();
            long t = 1000;
            bool trig = false;
            for (int x = 0; x <= 1800; x += 40)
            {
                if (straight.Feed(x, 400, 1.0, t, 10, true)) trig = true;
                t += 10;
            }
            AssertFalse(trig, "Straight drag across screen must not trigger");

            DragShakeDetector jitter = new DragShakeDetector();
            t = 1000;
            for (int i = 0; i < 40; i++)
            {
                if (jitter.Feed(500 + (i % 2 == 0 ? -4 : 4), 500 + (i % 3 == 0 ? -3 : 3), 1.0, t, 10, true)) trig = true;
                t += 10;
            }
            AssertFalse(trig, "Small jitter must not trigger");
        }

        private static void Test_DragShake_SensitivityScaling()
        {
            DragShakeDetector low = new DragShakeDetector();
            DragShakeDetector high = new DragShakeDetector();
            AssertFalse(FeedShake(low, 500, 500, 80, 0, 5, 10, 1.0, 1, true), "Low sens rejects small shake");
            AssertTrue(FeedShake(high, 500, 500, 80, 0, 5, 10, 1.0, 10, true), "High sens accepts small shake");
        }

        private static void Test_DragShake_LmbReleaseResetsState()
        {
            DragShakeDetector det = new DragShakeDetector();
            FeedShake(det, 500, 500, 120, 0, 2, 10, 1.0, 6, true);
            det.Feed(620, 500, 1.0, 1100, 6, false); // release
            AssertFalse(det.Feed(500, 500, 1.0, 1120, 6, true), "Must not trigger immediately after release");
        }

        private static void Test_EdgeDwell_RightLeftBoth_AndCooldown()
        {
            ScreenEdgeDwellDetector det = new ScreenEdgeDwellDetector();
            List<MonitorBounds> mons = new List<MonitorBounds> { new MonitorBounds(0, 0, 1920, 1080) };
            int side;
            AssertFalse(det.Feed(1918, 500, mons, 1000, true, "Right", 200, out side), "Start dwell right");
            AssertFalse(det.Feed(1918, 500, mons, 1150, true, "Right", 200, out side), "Not yet elapsed");
            AssertTrue(det.Feed(1918, 500, mons, 1220, true, "Right", 200, out side), "Triggers at right edge");
            AssertEqual(1, side, "Side = right (1)");
            AssertFalse(det.Feed(1918, 500, mons, 1500, true, "Right", 200, out side), "Cooldown prevents spam");

            ScreenEdgeDwellDetector leftDet = new ScreenEdgeDwellDetector();
            AssertFalse(leftDet.Feed(2, 500, mons, 2000, true, "Right", 200, out side), "Left ignored when Right only");
            AssertFalse(leftDet.Feed(2, 500, mons, 2300, true, "Right", 200, out side), "Left still ignored");
            leftDet.Reset();
            AssertFalse(leftDet.Feed(2, 500, mons, 3000, true, "Both", 200, out side), "Both starts left dwell");
            AssertTrue(leftDet.Feed(2, 500, mons, 3250, true, "Both", 200, out side), "Both triggers left");
            AssertEqual(-1, side, "Side = left (-1)");
        }

        private static void Test_EdgeDwell_ReleaseOrLeaveEdge_Resets()
        {
            ScreenEdgeDwellDetector det = new ScreenEdgeDwellDetector();
            List<MonitorBounds> mons = new List<MonitorBounds> { new MonitorBounds(0, 0, 1920, 1080) };
            int side;
            det.Feed(1919, 500, mons, 1000, true, "Right", 200, out side);
            det.Feed(1800, 500, mons, 1100, true, "Right", 200, out side); // leave edge
            AssertFalse(det.Feed(1919, 500, mons, 1250, true, "Right", 200, out side), "Re-entering restarts dwell timer");
        }

        private static void Test_ShelfCollection_AddDeduplicateAndRemove()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "ds_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                string f1 = Path.Combine(tmp, "alpha.txt");
                string f2 = Path.Combine(tmp, "beta.bin");
                File.WriteAllText(f1, "hello");
                File.WriteAllBytes(f2, new byte[2048]);

                using (ShelfCollection col = new ShelfCollection())
                {
                    AssertEqual(2, col.AddFilePaths(new string[] { f1, f2, f1 }, false), "Deduplicates duplicate path");
                    AssertEqual(2, col.Count, "Count=2");
                    AssertEqual(2053L, col.TotalSizeBytes, "Total size exact");
                    AssertTrue(col.RemoveById(col.Items[0].Id), "Removes by id");
                    AssertEqual(1, col.Count, "Count=1");
                    col.Clear();
                    AssertEqual(0, col.Count, "Count=0");
                }
            }
            finally { Directory.Delete(tmp, true); }
        }

        private static void Test_ShelfCollection_TextSnippetAndImageClip()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "ds_clip_" + Guid.NewGuid().ToString("N"));
            try
            {
                using (ShelfCollection col = new ShelfCollection())
                using (Bitmap bmp = new Bitmap(64, 64, PixelFormat.Format32bppArgb))
                {
                    ShelfItem note = col.AddTextSnippet("Hello DropShelf note", tmp, false);
                    AssertTrue(note != null && File.Exists(note.FilePath), "Note saved to temp .txt");
                    ShelfItem clip = col.AddImageClip(bmp, tmp, false);
                    AssertTrue(clip != null && File.Exists(clip.FilePath), "Image clip saved to temp .png");
                    AssertEqual(2, col.Count, "2 items on shelf");
                }
                ShelfStorage.CleanupOwnedTempFiles();
            }
            finally { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); }
        }

        private static void Test_ShelfCollection_FormatByteSize_RuEn()
        {
            AssertEqual("512 B", ShelfCollection.FormatByteSize(512, false), "Bytes EN");
            AssertEqual("512 Б", ShelfCollection.FormatByteSize(512, true), "Bytes RU");
            AssertEqual("1.5 KB", ShelfCollection.FormatByteSize(1536, false), "KB EN");
            AssertEqual("2.0 МБ", ShelfCollection.FormatByteSize(2 * 1024 * 1024, true), "MB RU");
        }

        private static void Test_ShelfStorage_CreateZipArchive_ValidEntries()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "ds_zip_" + Guid.NewGuid().ToString("N"));
            string sub = Path.Combine(tmp, "folder");
            Directory.CreateDirectory(sub);
            try
            {
                string f1 = Path.Combine(tmp, "one.txt");
                string f2 = Path.Combine(sub, "two.txt");
                File.WriteAllText(f1, "111");
                File.WriteAllText(f2, "222");

                using (ShelfCollection col = new ShelfCollection())
                {
                    col.AddFilePaths(new string[] { f1, sub }, false);
                    string zip = ShelfStorage.CreateZipArchive(col.Items, tmp);
                    AssertTrue(!string.IsNullOrEmpty(zip) && File.Exists(zip), "ZIP created");
                    using (ZipArchive ar = ZipFile.OpenRead(zip))
                    {
                        AssertEqual(2, ar.Entries.Count, "ZIP contains 2 entries");
                    }
                }
                ShelfStorage.CleanupOwnedTempFiles();
            }
            finally { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); }
        }

        private static void Test_HotkeySpec_ParseFormatAndSafety()
        {
            HotkeySpec spec;
            AssertTrue(HotkeySpec.TryParse("Ctrl+Alt+D", out spec), "Parse Ctrl+Alt+D");
            AssertEqual("Ctrl + Alt + D", spec.FormatDisplay(), "Display Ctrl + Alt + D");
            AssertFalse(HotkeySpec.TryParse("Shift+A", out spec), "Bare Shift+letter rejected");
            AssertTrue(HotkeySpec.TryParse("Shift+F10", out spec), "Shift+F10 allowed");
            AssertFalse(HotkeySpec.TryParse("Ctrl+Alt+Escape", out spec), "Escape rejected");
        }

        private static void Test_AppSettings_DefaultsSaveLoadClamping()
        {
            string file = Path.Combine(Path.GetTempPath(), "ds_cfg_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                AppSettings s = new AppSettings();
                s.ShakeSensitivity = 99;
                s.ScreenEdgeDelayMs = 5;
                s.ScreenEdgeSide = "Invalid";
                s.HotkeyOpenShelf = "bad";
                AppSettings.Save(s, file);

                AppSettings loaded = AppSettings.Load(file);
                AssertEqual(10, loaded.ShakeSensitivity, "Sens clamped to 10");
                AssertEqual(100, loaded.ScreenEdgeDelayMs, "Edge delay clamped to 100");
                AssertEqual("Right", loaded.ScreenEdgeSide, "Side defaults to Right");
                AssertEqual("Ctrl+Alt+D", loaded.HotkeyOpenShelf, "Hotkey falls back safely");
            }
            finally { if (File.Exists(file)) File.Delete(file); }
        }

        private static void Test_AppSettings_CorruptFallbackAndPortableMode()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ds_port_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string bad = Path.Combine(dir, "bad.json");
                File.WriteAllText(bad, "{ corrupt!");
                AppSettings def = AppSettings.Load(bad);
                AssertTrue(def.Enabled && def.ShakeWhileDragging, "Corrupt JSON falls back to defaults");

                AssertEqual(Path.Combine(@"C:\AppData", "DropShelf", "settings.json"), AppSettings.ResolveSettingsPath(dir, @"C:\AppData"), "Non-portable uses AppData");
                File.WriteAllText(Path.Combine(dir, "portable.txt"), "");
                AssertEqual(Path.Combine(dir, "settings.json"), AppSettings.ResolveSettingsPath(dir, @"C:\AppData"), "Portable uses exe dir");
            }
            finally { Directory.Delete(dir, true); }
        }

        private static void Test_AppSettings_ExportImportAndReset()
        {
            string f = Path.Combine(Path.GetTempPath(), "ds_exp_" + Guid.NewGuid().ToString("N") + ".json");
            string bad = Path.Combine(Path.GetTempPath(), "ds_bad_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                AppSettings s = new AppSettings();
                s.ShakeSensitivity = 9;
                s.ScreenEdgeSide = "Left";
                s.ThemeMode = "Dark";
                s.HotkeyOpenShelf = "Ctrl+Shift+D";
                s.AddManualExclusion("cs2.exe");
                AppSettings.Export(s, f);

                AppSettings imp;
                string err;
                AssertTrue(AppSettings.TryImport(f, out imp, out err), "Export->Import ok: " + err);
                AssertEqual(9, imp.ShakeSensitivity, "Sens matched");
                AssertEqual("Left", imp.ScreenEdgeSide, "Edge matched");
                AssertEqual("Ctrl+Shift+D", imp.HotkeyOpenShelf, "Hotkey matched");
                AssertEqual(1, imp.ExcludedProcesses.Count, "Exclusions matched");

                File.WriteAllText(bad, "{\"foo\":\"bar\"}");
                AssertFalse(AppSettings.TryImport(bad, out imp, out err), "Unrelated JSON rejected");

                s.ResetToDefaults();
                AssertEqual(6, s.ShakeSensitivity, "Reset restores default sens");
                AssertEqual("Right", s.ScreenEdgeSide, "Reset restores default edge");
            }
            finally
            {
                if (File.Exists(f)) File.Delete(f);
                if (File.Exists(bad)) File.Delete(bad);
            }
        }

        private static void Test_AppSettings_ExclusionsAndWhitelist()
        {
            AppSettings s = new AppSettings();
            AssertTrue(s.AddAutoExclusion("cs2.exe"), "Auto-add cs2");
            AssertTrue(s.IsAutoAdded("cs2.exe"), "Marked auto");
            AssertTrue(s.RemoveExclusion("cs2.exe"), "Remove cs2");
            AssertFalse(s.AddAutoExclusion("cs2.exe"), "Whitelisted blocks re-add");
            AssertTrue(s.AddManualExclusion("cs2.exe"), "Manual re-add clears whitelist");
            AssertFalse(s.IsAutoAdded("cs2.exe"), "No longer auto");
        }

        private static void Test_GameGuard_FullscreenRect()
        {
            AssertFalse(GameGuard.IsFullscreenRect(0, 0, 1920, 1032, 0, 0, 1920, 1080, 0, 0, 1920, 1032, true), "Maximized not fullscreen");
            AssertTrue(GameGuard.IsFullscreenRect(0, 0, 1920, 1080, 0, 0, 1920, 1080, 0, 0, 1920, 1032, false), "Borderless is fullscreen");
        }

        private static void Test_GameGuard_ProcessExclusionAndElevatedShell()
        {
            AssertTrue(GameGuard.IsProcessExcluded("CS2.EXE", new List<string> { "cs2.exe" }), "Exclusion match");
            AssertTrue(GameGuard.IsElevatedShellProcess("StartMenuExperienceHost.exe"), "Start menu detected");
            AssertFalse(GameGuard.IsElevatedShellProcess("explorer.exe"), "Explorer allowed");
        }

        private static void Test_GameDetector_SteamVdfAndPaths()
        {
            string vdf = "\"libraryfolders\" { \"0\" { \"path\" \"D:\\\\SteamLibrary\" } }";
            AssertEqual(1, GameDetector.ParseSteamLibraryPaths(vdf).Count, "VDF parsed");
            AssertTrue(GameDetector.IsGameExecutablePath(@"D:\SteamLibrary\steamapps\common\Hades\Hades.exe", null), "Game detected");
            AssertFalse(GameDetector.IsGameExecutablePath(@"C:\Program Files\Google\Chrome\chrome.exe", null), "Browser rejected");
            AssertTrue(GameDetector.IsKnownProtectedGameExecutable("VALORANT-Win64-Shipping.exe"), "Protected game detected");
        }

        private static void Test_Localizer_ParityAndItemPlurals()
        {
            HashSet<string> ru = new HashSet<string>(Localizer.GetKeys("ru"));
            HashSet<string> en = new HashSet<string>(Localizer.GetKeys("en"));
            AssertTrue(ru.SetEquals(en), "RU/EN key sets must match identically");
            Localizer.SetLanguage("ru");
            AssertEqual("1 элемент", Localizer.FormatItemCount(1), "RU 1");
            AssertEqual("3 элемента", Localizer.FormatItemCount(3), "RU 3");
            AssertEqual("5 элементов", Localizer.FormatItemCount(5), "RU 5");
            Localizer.SetLanguage("en");
            AssertEqual("1 item", Localizer.FormatItemCount(1), "EN 1");
            AssertEqual("3 items", Localizer.FormatItemCount(3), "EN 3");
            Localizer.SetLanguage("ru");
        }

        private static void Test_ThemePalette_Modes()
        {
            AssertTrue(ThemePalette.Create("Dark").IsDark, "Dark palette");
            AssertFalse(ThemePalette.Create("Light").IsDark, "Light palette");
            AssertEqual("Auto", ThemePalette.NormalizeThemeMode("bogus"), "Fallback Auto");
        }

        private static void Test_UpdateChecker_VersionAndAssetUrl()
        {
            AssertTrue(UpdateChecker.IsNewerVersion("1.0.0.0", "v1.1.0"), "Newer detected");
            AssertFalse(UpdateChecker.IsNewerVersion("1.1.0.0", "v1.0.9"), "Older rejected");
            string json = "{\"tag_name\":\"v1.1.0\",\"assets\":[{\"browser_download_url\":\"https://x/DropShelf.exe\"},{\"browser_download_url\":\"https://x/DropShelf-Setup.exe\"}]}";
            AssertEqual("https://x/DropShelf-Setup.exe", UpdateChecker.ExtractAssetDownloadUrl(json, false, "fb"), "Setup asset");
            AssertEqual("https://x/DropShelf.exe", UpdateChecker.ExtractAssetDownloadUrl(json, true, "fb"), "Portable asset");
        }

        private static void Test_AppLogger_WritesAndRotates()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ds_log_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "dropshelf.log");
                File.WriteAllText(path, new string('X', 52 * 1024));
                AppLogger.Initialize(path);
                AppLogger.LogInfo("DropShelf rotate check");
                AssertTrue(File.Exists(path + ".old"), "Rotated .old created");
            }
            finally
            {
                AppLogger.Initialize(null);
                Directory.Delete(dir, true);
            }
        }
    }
}
