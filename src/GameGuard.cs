using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace DropShelf
{
    public static class GameGuard
    {
        private static readonly HashSet<string> ShellWindowClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Progman",
            "WorkerW",
            "Shell_TrayWnd",
            "Shell_SecondaryTrayWnd"
        };

        private static readonly HashSet<string> ElevatedShellProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "startmenuexperiencehost.exe",
            "searchhost.exe",
            "searchapp.exe",
            "shellexperiencehost.exe"
        };

        public static bool IsElevatedShellProcess(string processName)
        {
            string normalized = AppSettings.NormalizeProcessName(processName);
            return normalized.Length > 0 && ElevatedShellProcesses.Contains(normalized);
        }

        public static bool IsFullscreenRect(
            int winLeft, int winTop, int winRight, int winBottom,
            int monLeft, int monTop, int monRight, int monBottom,
            int workLeft, int workTop, int workRight, int workBottom,
            bool hasCaption)
        {
            const int tolerance = 2;
            bool coversMonitor =
                winLeft <= monLeft + tolerance &&
                winTop <= monTop + tolerance &&
                winRight >= monRight - tolerance &&
                winBottom >= monBottom - tolerance;
            if (!coversMonitor) return false;

            bool monitorHasTaskbar =
                workLeft != monLeft || workTop != monTop ||
                workRight != monRight || workBottom != monBottom;
            return monitorHasTaskbar || !hasCaption;
        }

        public static bool IsProcessExcluded(string processName, IList<string> exclusions)
        {
            if (exclusions == null || exclusions.Count == 0) return false;
            string normalized = AppSettings.NormalizeProcessName(processName);
            if (normalized.Length == 0) return false;
            for (int i = 0; i < exclusions.Count; i++)
            {
                if (string.Equals(normalized, AppSettings.NormalizeProcessName(exclusions[i]), StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool ShouldSuppress(AppSettings settings, uint ownProcessId, out string autoDetectedGameExe)
        {
            autoDetectedGameExe = null;
            if (settings == null) return false;

            // Never summon a shelf while dragging/resizing a window titlebar
            if (NativeMethods.IsWindowMoveOrSizeActive())
            {
                return true;
            }

            IntPtr hwnd = NativeMethods.GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return false;

            uint pid = 0;
            NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
            if (pid != 0 && pid == ownProcessId) return true;

            string exePath = null;
            string wtsName = null;
            if (pid != 0 && ((settings.ExcludedProcesses != null && settings.ExcludedProcesses.Count > 0) || settings.AutoDetectGames))
            {
                exePath = TryGetProcessExecutableName(pid);
                if (exePath == null) wtsName = NativeMethods.TryGetProcessNameViaWts(pid);
            }

            string candidateName = exePath ?? wtsName;
            if (candidateName != null && IsProcessExcluded(candidateName, settings.ExcludedProcesses))
            {
                return true;
            }

            if (settings.AutoDetectGames && candidateName != null && !IsProcessExcluded(candidateName, settings.AutoExcludedWhitelist))
            {
                if (exePath != null)
                {
                    if (GameDetector.IsGameExecutablePath(exePath, GameDetector.GetSteamLibraryRootsCached()))
                    {
                        autoDetectedGameExe = AppSettings.NormalizeProcessName(exePath);
                        return true;
                    }
                }
                else if (GameDetector.IsKnownProtectedGameExecutable(wtsName))
                {
                    autoDetectedGameExe = AppSettings.NormalizeProcessName(wtsName);
                    return true;
                }
            }

            if (settings.PauseInFullscreen)
            {
                if (IsNotificationStateFullscreen()) return true;
                if (IsForegroundWindowFullscreen(hwnd)) return true;
            }

            return false;
        }

        private static bool IsNotificationStateFullscreen()
        {
            try
            {
                int state = 0;
                if (NativeMethods.SHQueryUserNotificationState(out state) == 0)
                {
                    return state == NativeMethods.QUNS_RUNNING_D3D_FULL_SCREEN ||
                           state == NativeMethods.QUNS_PRESENTATION_MODE ||
                           state == NativeMethods.QUNS_BUSY;
                }
            }
            catch { }
            return false;
        }

        private static bool IsForegroundWindowFullscreen(IntPtr hwnd)
        {
            StringBuilder className = new StringBuilder(128);
            int classLen = NativeMethods.GetClassName(hwnd, className, className.Capacity);
            if (classLen > 0 && ShellWindowClasses.Contains(className.ToString())) return false;

            NativeMethods.RECT winRect;
            int dwmHr = -1;
            try
            {
                dwmHr = NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS, out winRect, Marshal.SizeOf(typeof(NativeMethods.RECT)));
            }
            catch
            {
                winRect = new NativeMethods.RECT();
            }

            if (dwmHr != 0 && !NativeMethods.GetWindowRect(hwnd, out winRect)) return false;

            IntPtr monitor = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
            if (monitor == IntPtr.Zero) return false;

            NativeMethods.MONITORINFO mi = new NativeMethods.MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(NativeMethods.MONITORINFO));
            if (!NativeMethods.GetMonitorInfo(monitor, ref mi)) return false;

            long style = NativeMethods.GetWindowLongPtrCompat(hwnd, NativeMethods.GWL_STYLE);
            bool hasCaption = (style & NativeMethods.WS_CAPTION) == NativeMethods.WS_CAPTION;

            return IsFullscreenRect(
                winRect.Left, winRect.Top, winRect.Right, winRect.Bottom,
                mi.rcMonitor.Left, mi.rcMonitor.Top, mi.rcMonitor.Right, mi.rcMonitor.Bottom,
                mi.rcWork.Left, mi.rcWork.Top, mi.rcWork.Right, mi.rcWork.Bottom,
                hasCaption);
        }

        private static string TryGetProcessExecutableName(uint processId)
        {
            IntPtr hProcess = IntPtr.Zero;
            try
            {
                hProcess = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
                if (hProcess == IntPtr.Zero) return null;
                StringBuilder buf = new StringBuilder(1024);
                int size = buf.Capacity;
                if (NativeMethods.QueryFullProcessImageName(hProcess, 0, buf, ref size) && size > 0)
                {
                    return buf.ToString(0, size);
                }
                return null;
            }
            catch
            {
                return null;
            }
            finally
            {
                if (hProcess != IntPtr.Zero) NativeMethods.CloseHandle(hProcess);
            }
        }
    }
}
