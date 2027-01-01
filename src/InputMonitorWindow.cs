using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DropShelf
{
    public sealed class InputMonitorWindow : NativeWindow, IDisposable
    {
        public const string ShowSettingsMessageName = "DropShelf_ShowSettings";
        private const long MinSampleIntervalMs = 8;
        private const int HotkeyOpenShelfId = 1;
        private const int HotkeyTogglePauseId = 2;
        private const int HotkeyOpenSettingsId = 3;

        private readonly uint _showSettingsMessage;
        private readonly Stopwatch _clock;
        private long _lastSampleMs = -100;
        private bool _mouseRegistered;
        private bool _hotkeysRegistered;
        private string _regOpen = string.Empty;
        private string _regPause = string.Empty;
        private string _regSettings = string.Empty;
        private bool _disposed;

        public event Action<int, int, long> MouseSampled;
        public event Action OpenShelfHotkeyRequested;
        public event Action TogglePauseHotkeyRequested;
        public event Action ShowSettingsRequested;
        public event Action SessionEnding;

        public long NowMs { get { return _clock.ElapsedMilliseconds; } }

        public InputMonitorWindow()
        {
            _clock = Stopwatch.StartNew();
            _showSettingsMessage = NativeMethods.RegisterWindowMessage(ShowSettingsMessageName);

            CreateParams cp = new CreateParams();
            cp.Caption = "DropShelfInputMonitor";
            cp.Style = NativeMethods.WS_POPUP;
            cp.ExStyle = NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
            cp.X = 0;
            cp.Y = 0;
            cp.Width = 0;
            cp.Height = 0;
            cp.Parent = IntPtr.Zero;

            CreateHandle(cp);
            RegisterMouseRawInput();
        }

        private void RegisterMouseRawInput()
        {
            NativeMethods.RAWINPUTDEVICE[] rid = new NativeMethods.RAWINPUTDEVICE[1];
            rid[0].usUsagePage = NativeMethods.HID_USAGE_PAGE_GENERIC;
            rid[0].usUsage = NativeMethods.HID_USAGE_GENERIC_MOUSE;
            rid[0].dwFlags = NativeMethods.RIDEV_INPUTSINK;
            rid[0].hwndTarget = Handle;

            _mouseRegistered = NativeMethods.RegisterRawInputDevices(rid, (uint)rid.Length, (uint)Marshal.SizeOf(typeof(NativeMethods.RAWINPUTDEVICE)));
        }

        public void SetQuickHotkeys(bool enabled, string openHotkey, string pauseHotkey, string settingsHotkey)
        {
            if (_disposed || Handle == IntPtr.Zero) return;

            string normOpen = HotkeySpec.NormalizeOrDefault(openHotkey, "Ctrl+Alt+D");
            string normPause = HotkeySpec.NormalizeOrDefault(pauseHotkey, "Ctrl+Alt+P");
            string normSettings = HotkeySpec.NormalizeOrDefault(settingsHotkey, "Ctrl+Alt+S");

            if (!enabled)
            {
                UnregisterHotkeys();
                return;
            }

            if (_hotkeysRegistered &&
                string.Equals(_regOpen, normOpen, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(_regPause, normPause, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(_regSettings, normSettings, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            UnregisterHotkeys();

            HotkeySpec sOpen;
            HotkeySpec sPause;
            HotkeySpec sSettings;
            if (HotkeySpec.TryParse(normOpen, out sOpen)) NativeMethods.RegisterHotKey(Handle, HotkeyOpenShelfId, sOpen.Modifiers | NativeMethods.MOD_NOREPEAT, sOpen.VirtualKey);
            if (HotkeySpec.TryParse(normPause, out sPause)) NativeMethods.RegisterHotKey(Handle, HotkeyTogglePauseId, sPause.Modifiers | NativeMethods.MOD_NOREPEAT, sPause.VirtualKey);
            if (HotkeySpec.TryParse(normSettings, out sSettings)) NativeMethods.RegisterHotKey(Handle, HotkeyOpenSettingsId, sSettings.Modifiers | NativeMethods.MOD_NOREPEAT, sSettings.VirtualKey);

            _regOpen = normOpen;
            _regPause = normPause;
            _regSettings = normSettings;
            _hotkeysRegistered = true;
        }

        private void UnregisterHotkeys()
        {
            if (!_hotkeysRegistered) return;
            _hotkeysRegistered = false;
            _regOpen = string.Empty;
            _regPause = string.Empty;
            _regSettings = string.Empty;
            try
            {
                if (Handle != IntPtr.Zero)
                {
                    NativeMethods.UnregisterHotKey(Handle, HotkeyOpenShelfId);
                    NativeMethods.UnregisterHotKey(Handle, HotkeyTogglePauseId);
                    NativeMethods.UnregisterHotKey(Handle, HotkeyOpenSettingsId);
                }
            }
            catch { }
        }

        private void UnregisterMouseRawInput()
        {
            if (!_mouseRegistered) return;
            _mouseRegistered = false;
            try
            {
                NativeMethods.RAWINPUTDEVICE[] rid = new NativeMethods.RAWINPUTDEVICE[1];
                rid[0].usUsagePage = NativeMethods.HID_USAGE_PAGE_GENERIC;
                rid[0].usUsage = NativeMethods.HID_USAGE_GENERIC_MOUSE;
                rid[0].dwFlags = NativeMethods.RIDEV_REMOVE;
                rid[0].hwndTarget = IntPtr.Zero;
                NativeMethods.RegisterRawInputDevices(rid, (uint)rid.Length, (uint)Marshal.SizeOf(typeof(NativeMethods.RAWINPUTDEVICE)));
            }
            catch { }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_INPUT)
            {
                long nowMs = _clock.ElapsedMilliseconds;
                if ((nowMs - _lastSampleMs) >= MinSampleIntervalMs)
                {
                    _lastSampleMs = nowMs;
                    NativeMethods.POINT pt;
                    if (NativeMethods.GetCursorPos(out pt) && MouseSampled != null)
                    {
                        MouseSampled(pt.X, pt.Y, nowMs);
                    }
                }
            }
            else if (m.Msg == NativeMethods.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HotkeyOpenShelfId && OpenShelfHotkeyRequested != null) OpenShelfHotkeyRequested();
                else if (id == HotkeyTogglePauseId && TogglePauseHotkeyRequested != null) TogglePauseHotkeyRequested();
                else if (id == HotkeyOpenSettingsId && ShowSettingsRequested != null) ShowSettingsRequested();
            }
            else if (_showSettingsMessage != 0 && (uint)m.Msg == _showSettingsMessage)
            {
                if (ShowSettingsRequested != null) ShowSettingsRequested();
            }
            else if (m.Msg == NativeMethods.WM_ENDSESSION || m.Msg == NativeMethods.WM_QUERYENDSESSION)
            {
                if (SessionEnding != null) SessionEnding();
            }

            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            UnregisterHotkeys();
            UnregisterMouseRawInput();
            if (Handle != IntPtr.Zero) DestroyHandle();
        }
    }
}
