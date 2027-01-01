using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DropShelf
{
    public sealed class TrayAppContext : ApplicationContext
    {
        private const int MaxActiveShelves = 4;

        private readonly string _settingsPath;
        private readonly string _exePath;
        private readonly uint _ownProcessId;

        private ThemePalette _theme;
        private readonly AppSettings _settings;
        private readonly DragShakeDetector _shakeDetector = new DragShakeDetector();
        private readonly ScreenEdgeDwellDetector _edgeDetector = new ScreenEdgeDwellDetector();
        private readonly InputMonitorWindow _inputMonitor;
        private readonly List<ShelfWindow> _shelves = new List<ShelfWindow>();
        private List<MonitorBounds> _cachedMonitors;
        private long _monitorsExpireMs;

        private readonly Icon _activeIcon;
        private readonly Icon _pausedIcon;
        private readonly NotifyIcon _notifyIcon;
        private readonly ContextMenuStrip _trayMenu;
        private ThemedMenuRenderer _menuRenderer;
        private readonly TrayMenuHeaderControl _menuHeader;
        private readonly ToolStripControlHost _menuHeaderHost;
        private readonly ToolStripMenuItem _menuUpdateAvailable;
        private readonly ToolStripMenuItem _menuOpenShelf;
        private readonly ToolStripMenuItem _menuSettings;
        private readonly ToolStripMenuItem _menuTogglePause;
        private readonly ToolStripMenuItem _menuPauseTimed;
        private readonly ToolStripMenuItem _menuPause15m;
        private readonly ToolStripMenuItem _menuPause30m;
        private readonly ToolStripMenuItem _menuPause1h;
        private readonly ToolStripMenuItem _menuAutoStart;
        private readonly ToolStripMenuItem _menuCheckUpdates;
        private readonly ToolStripMenuItem _menuExit;

        private readonly Timer _pauseResumeTimer;
        private readonly Timer _startupUpdateTimer;
        private DateTime? _timedPauseUntilUtc;
        private string _availableUpdateVersion;
        private string _availableUpdateUrl;
        private SettingsForm _settingsForm;
        private bool _disposed;

        public TrayAppContext()
        {
            _settingsPath = AppSettings.GetDefaultSettingsPath();
            _exePath = Assembly.GetExecutingAssembly().Location;
            _ownProcessId = NativeMethods.GetCurrentProcessId();

            _settings = AppSettings.Load(_settingsPath);
            Localizer.SetLanguage(_settings.Language);
            _theme = ThemePalette.Create(_settings.ThemeMode);
            if (_settings.AutoStart != AppSettings.IsAutoStartEnabled())
            {
                _settings.AutoStart = AppSettings.IsAutoStartEnabled();
            }

            _inputMonitor = new InputMonitorWindow();
            _inputMonitor.MouseSampled += OnMouseSampled;
            _inputMonitor.OpenShelfHotkeyRequested += delegate { SpawnShelfNearCursor(false); };
            _inputMonitor.TogglePauseHotkeyRequested += TogglePaused;
            _inputMonitor.ShowSettingsRequested += ShowSettingsWindow;
            _inputMonitor.SessionEnding += ExitApplication;
            _inputMonitor.SetQuickHotkeys(_settings.QuickHotkeys, _settings.HotkeyOpenShelf, _settings.HotkeyPause, _settings.HotkeySettings);

            _activeIcon = AppIconRenderer.CreateTrayIcon(false);
            _pausedIcon = AppIconRenderer.CreateTrayIcon(true);

            _trayMenu = new ContextMenuStrip();
            _menuRenderer = new ThemedMenuRenderer(_theme);
            _trayMenu.Renderer = _menuRenderer;
            _trayMenu.ShowImageMargin = false;
            _trayMenu.ShowCheckMargin = false;
            _trayMenu.Padding = new Padding(0, 5, 0, 5);
            _trayMenu.MinimumSize = new Size(232, 0);
            _trayMenu.Font = new Font("Segoe UI", 9.0F, FontStyle.Regular);

            _menuHeader = new TrayMenuHeaderControl(_theme);
            _menuHeaderHost = new ToolStripControlHost(_menuHeader);
            _menuHeaderHost.AutoSize = false;
            _menuHeaderHost.Margin = Padding.Empty;
            _menuHeaderHost.Padding = Padding.Empty;
            _menuHeaderHost.Size = new Size(232, 46);

            Padding pad = new Padding(16, 6, 14, 6);

            _menuUpdateAvailable = new ToolStripMenuItem();
            _menuUpdateAvailable.Tag = TrayMenuIconKind.Update;
            _menuUpdateAvailable.Font = new Font(_trayMenu.Font, FontStyle.Bold);
            _menuUpdateAvailable.Padding = pad;
            _menuUpdateAvailable.Visible = false;
            _menuUpdateAvailable.Click += delegate { OpenPendingUpdateUrl(); };

            _menuOpenShelf = new ToolStripMenuItem();
            _menuOpenShelf.Tag = TrayMenuIconKind.Shelf;
            _menuOpenShelf.Font = new Font(_trayMenu.Font, FontStyle.Bold);
            _menuOpenShelf.Padding = pad;
            _menuOpenShelf.Click += delegate { SpawnShelfNearCursor(false); };

            _menuSettings = new ToolStripMenuItem();
            _menuSettings.Tag = TrayMenuIconKind.Settings;
            _menuSettings.Padding = pad;
            _menuSettings.Click += delegate { ShowSettingsWindow(); };

            _menuTogglePause = new ToolStripMenuItem();
            _menuTogglePause.Tag = TrayMenuIconKind.Pause;
            _menuTogglePause.Padding = pad;
            _menuTogglePause.Click += delegate { TogglePaused(); };

            _menuPauseTimed = new ToolStripMenuItem();
            _menuPauseTimed.Tag = TrayMenuIconKind.Clock;
            _menuPauseTimed.Padding = pad;

            _menuPause15m = new ToolStripMenuItem(); _menuPause15m.Tag = TrayMenuIconKind.Clock; _menuPause15m.Padding = pad; _menuPause15m.Click += delegate { StartTimedPause(15); };
            _menuPause30m = new ToolStripMenuItem(); _menuPause30m.Tag = TrayMenuIconKind.Clock; _menuPause30m.Padding = pad; _menuPause30m.Click += delegate { StartTimedPause(30); };
            _menuPause1h = new ToolStripMenuItem(); _menuPause1h.Tag = TrayMenuIconKind.Clock; _menuPause1h.Padding = pad; _menuPause1h.Click += delegate { StartTimedPause(60); };
            _menuPauseTimed.DropDownItems.Add(_menuPause15m);
            _menuPauseTimed.DropDownItems.Add(_menuPause30m);
            _menuPauseTimed.DropDownItems.Add(_menuPause1h);

            _menuAutoStart = new ToolStripMenuItem();
            _menuAutoStart.Tag = TrayMenuIconKind.Autostart;
            _menuAutoStart.Padding = pad;
            _menuAutoStart.Click += delegate
            {
                _settings.AutoStart = !_settings.AutoStart;
                AppSettings.ApplyAutoStart(_settings.AutoStart, _exePath);
                AppSettings.Save(_settings, _settingsPath);
                UpdateTrayStatus();
                if (_settingsForm != null && !_settingsForm.IsDisposed) _settingsForm.RefreshFromExternalChange();
            };

            _menuCheckUpdates = new ToolStripMenuItem();
            _menuCheckUpdates.Tag = TrayMenuIconKind.Refresh;
            _menuCheckUpdates.Padding = pad;
            _menuCheckUpdates.Click += OnCheckUpdatesFromTray;

            _menuExit = new ToolStripMenuItem();
            _menuExit.Tag = TrayMenuIconKind.Exit;
            _menuExit.Padding = pad;
            _menuExit.Click += delegate { ExitApplication(); };

            _trayMenu.Items.Add(_menuHeaderHost);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(_menuUpdateAvailable);
            _trayMenu.Items.Add(_menuOpenShelf);
            _trayMenu.Items.Add(_menuSettings);
            _trayMenu.Items.Add(_menuTogglePause);
            _trayMenu.Items.Add(_menuPauseTimed);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(_menuAutoStart);
            _trayMenu.Items.Add(_menuCheckUpdates);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(_menuExit);

            _trayMenu.Opening += delegate
            {
                UpdateTrayStatus();
                _menuRenderer.NativeRoundedCorners = ThemePalette.ApplyMenuChrome(_trayMenu.Handle, _theme.IsDark, _theme.MenuBorder);
            };
            _trayMenu.Opened += delegate
            {
                int w = Math.Max(232, _trayMenu.ClientSize.Width);
                _menuHeader.Width = w;
                _menuHeaderHost.Width = w;
            };

            _pauseResumeTimer = new Timer();
            _pauseResumeTimer.Interval = 15000;
            _pauseResumeTimer.Tick += OnPauseResumeTick;

            _startupUpdateTimer = new Timer();
            _startupUpdateTimer.Interval = 4000;
            _startupUpdateTimer.Tick += OnStartupUpdateTick;
            _startupUpdateTimer.Start();

            _notifyIcon = new NotifyIcon();
            _notifyIcon.ContextMenuStrip = _trayMenu;
            _notifyIcon.DoubleClick += delegate { SpawnShelfNearCursor(false); };
            _notifyIcon.MouseClick += delegate(object s, MouseEventArgs me) { if (me.Button == MouseButtons.Middle) TogglePaused(); };
            _notifyIcon.Visible = _settings.ShowTrayIcon;

            SystemEvents.DisplaySettingsChanged += delegate { _cachedMonitors = null; _monitorsExpireMs = 0; };
            SystemEvents.UserPreferenceChanged += delegate
            {
                ThemePalette next = ThemePalette.Create(_settings.ThemeMode);
                if (next.IsDark != _theme.IsDark) ApplyTheme(next);
            };

            UpdateTrayStatus();
        }

        private List<MonitorBounds> GetMonitorsCached(long nowMs)
        {
            if (_cachedMonitors == null || nowMs >= _monitorsExpireMs)
            {
                _cachedMonitors = new List<MonitorBounds>();
                try
                {
                    NativeMethods.MonitorEnumProc cb = delegate(IntPtr hMon, IntPtr hdc, ref NativeMethods.RECT rc, IntPtr data)
                    {
                        _cachedMonitors.Add(new MonitorBounds(rc.Left, rc.Top, rc.Right, rc.Bottom));
                        return true;
                    };
                    NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, cb, IntPtr.Zero);
                }
                catch { }
                _monitorsExpireMs = nowMs + 5000;
            }
            return _cachedMonitors;
        }

        private void OnMouseSampled(int x, int y, long nowMs)
        {
            if (_disposed || !_settings.Enabled)
            {
                _shakeDetector.Reset();
                _edgeDetector.Reset();
                return;
            }

            bool lmbDown = NativeMethods.IsLeftMouseButtonDown();
            if (!lmbDown)
            {
                _shakeDetector.Reset();
                _edgeDetector.Reset();
                return;
            }

            // Do not spawn another shelf while already hovering over one of our shelves
            for (int i = 0; i < _shelves.Count; i++)
            {
                if (_shelves[i].Visible && _shelves[i].Bounds.Contains(x, y))
                {
                    return;
                }
            }

            bool triggeredShake = false;
            bool triggeredEdge = false;
            int edgeSide = 1;

            if (_settings.ShakeWhileDragging)
            {
                double dpi = NativeMethods.GetDpiScaleAtPoint(x, y);
                triggeredShake = _shakeDetector.Feed(x, y, dpi, nowMs, _settings.ShakeSensitivity, true);
            }

            if (!triggeredShake && _settings.ScreenEdgeTrigger)
            {
                triggeredEdge = _edgeDetector.Feed(x, y, GetMonitorsCached(nowMs), nowMs, true, _settings.ScreenEdgeSide, _settings.ScreenEdgeDelayMs, out edgeSide);
            }

            if (!triggeredShake && !triggeredEdge) return;

            string autoGame;
            if (GameGuard.ShouldSuppress(_settings, _ownProcessId, out autoGame))
            {
                if (autoGame != null && _settings.AddAutoExclusion(autoGame))
                {
                    AppSettings.Save(_settings, _settingsPath);
                    if (_settingsForm != null && !_settingsForm.IsDisposed) _settingsForm.RefreshFromExternalChange();
                    if (_notifyIcon.Visible)
                    {
                        try { _notifyIcon.ShowBalloonTip(2800, "DropShelf", Localizer.F("toast.auto_game_added", autoGame), ToolTipIcon.Info); } catch { }
                    }
                }
                return;
            }

            if (triggeredEdge)
            {
                SpawnShelfAtEdge(y, edgeSide);
            }
            else
            {
                SpawnShelfNearCursor(true);
            }
        }

        private ShelfWindow CreateOrReuseShelf(bool armAutoHide)
        {
            for (int i = 0; i < _shelves.Count; i++)
            {
                if (_shelves[i].ItemCount == 0 && !_shelves[i].IsPinned)
                {
                    return _shelves[i];
                }
            }

            if (_shelves.Count >= MaxActiveShelves)
            {
                _shelves[0].BringToFront();
                return _shelves[0];
            }

            ShelfWindow shelf = new ShelfWindow(_theme, _settings, armAutoHide);
            shelf.ShelfClosed += delegate(ShelfWindow closed) { _shelves.Remove(closed); };
            _shelves.Add(shelf);
            return shelf;
        }

        public void SpawnShelfNearCursor(bool armAutoHide)
        {
            if (_disposed) return;
            NativeMethods.POINT pt;
            int x = Screen.PrimaryScreen.Bounds.Left + Screen.PrimaryScreen.Bounds.Width / 2;
            int y = Screen.PrimaryScreen.Bounds.Top + Screen.PrimaryScreen.Bounds.Height / 2;
            if (NativeMethods.GetCursorPos(out pt)) { x = pt.X; y = pt.Y; }

            ShelfWindow shelf = CreateOrReuseShelf(armAutoHide);
            shelf.PositionNearPoint(x, y);
            shelf.Show();
            shelf.BringToFront();
        }

        private void SpawnShelfAtEdge(int cursorY, int edgeSide)
        {
            if (_disposed) return;
            ShelfWindow shelf = CreateOrReuseShelf(true);
            shelf.PositionAtEdge(cursorY, edgeSide);
            shelf.Show();
            shelf.BringToFront();
        }

        private void TogglePaused()
        {
            _timedPauseUntilUtc = null;
            _pauseResumeTimer.Stop();
            _settings.Enabled = !_settings.Enabled;
            _shakeDetector.Reset();
            _edgeDetector.Reset();
            AppSettings.Save(_settings, _settingsPath);
            UpdateTrayStatus();
            if (_settingsForm != null && !_settingsForm.IsDisposed) _settingsForm.RefreshFromExternalChange();
        }

        private void StartTimedPause(int minutes)
        {
            _timedPauseUntilUtc = DateTime.UtcNow.AddMinutes(minutes);
            _settings.Enabled = false;
            _shakeDetector.Reset();
            _edgeDetector.Reset();
            AppSettings.Save(_settings, _settingsPath);
            if (!_pauseResumeTimer.Enabled) _pauseResumeTimer.Start();
            UpdateTrayStatus();
            if (_settingsForm != null && !_settingsForm.IsDisposed) _settingsForm.RefreshFromExternalChange();
        }

        private void OnPauseResumeTick(object sender, EventArgs e)
        {
            if (!_timedPauseUntilUtc.HasValue || _settings.Enabled)
            {
                _timedPauseUntilUtc = null;
                _pauseResumeTimer.Stop();
                return;
            }
            if (DateTime.UtcNow >= _timedPauseUntilUtc.Value)
            {
                _timedPauseUntilUtc = null;
                _pauseResumeTimer.Stop();
                _settings.Enabled = true;
                AppSettings.Save(_settings, _settingsPath);
                UpdateTrayStatus();
                if (_settingsForm != null && !_settingsForm.IsDisposed) _settingsForm.RefreshFromExternalChange();
            }
            else
            {
                UpdateTrayStatus();
            }
        }

        private void ApplyTheme(ThemePalette next)
        {
            _theme = next;
            _menuRenderer = new ThemedMenuRenderer(_theme);
            _trayMenu.Renderer = _menuRenderer;
            _menuHeader.UpdateTheme(_theme);
            for (int i = 0; i < _shelves.Count; i++) _shelves[i].ApplyTheme(_theme);
            RecreateSettingsFormIfOpen();
        }

        private void ShowSettingsWindow()
        {
            if (_disposed) return;
            if (_settingsForm == null || _settingsForm.IsDisposed) CreateSettingsForm("General");
            else _settingsForm.RefreshFromExternalChange();

            if (!_settingsForm.Visible) _settingsForm.Show();
            if (!string.IsNullOrEmpty(_availableUpdateVersion)) _settingsForm.ShowUpdateBanner(_availableUpdateVersion, _availableUpdateUrl);
            if (_settingsForm.WindowState == FormWindowState.Minimized) _settingsForm.WindowState = FormWindowState.Normal;
            _settingsForm.BringToFront();
            _settingsForm.Activate();
        }

        private void CreateSettingsForm(string tab)
        {
            _settingsForm = new SettingsForm(_settings, _activeIcon, _ownProcessId, _theme, tab);
            _settingsForm.SettingsChanged += OnSettingsChanged;
            _settingsForm.OpenShelfRequested += delegate { SpawnShelfNearCursor(false); };
            _settingsForm.TogglePauseRequested += TogglePaused;
            _settingsForm.LanguageSwitchRequested += delegate(string lang)
            {
                _settings.Language = Localizer.NormalizeLanguageSetting(lang);
                Localizer.SetLanguage(_settings.Language);
                AppSettings.Save(_settings, _settingsPath);
                UpdateTrayStatus();
                RecreateSettingsFormIfOpen();
            };
            _settingsForm.ThemeSwitchRequested += delegate(string mode)
            {
                _settings.ThemeMode = ThemePalette.NormalizeThemeMode(mode);
                AppSettings.Save(_settings, _settingsPath);
                ThemePalette next = ThemePalette.Create(_settings.ThemeMode);
                if (next.IsDark != _theme.IsDark) ApplyTheme(next);
                else if (_settingsForm != null && !_settingsForm.IsDisposed) _settingsForm.RefreshFromExternalChange();
            };
            _settingsForm.HotkeyRecordingChanged += delegate(bool isRec)
            {
                if (isRec) _inputMonitor.SetQuickHotkeys(false, _settings.HotkeyOpenShelf, _settings.HotkeyPause, _settings.HotkeySettings);
                else _inputMonitor.SetQuickHotkeys(_settings.QuickHotkeys, _settings.HotkeyOpenShelf, _settings.HotkeyPause, _settings.HotkeySettings);
            };
            _settingsForm.ResetRequested += delegate
            {
                string prevLang = Localizer.ActiveLanguage;
                bool prevDark = _theme.IsDark;
                _settings.ResetToDefaults();
                ApplyFullState(prevLang, prevDark);
            };
            _settingsForm.ImportRequested += delegate(AppSettings imp)
            {
                string prevLang = Localizer.ActiveLanguage;
                bool prevDark = _theme.IsDark;
                AppSettings copy = imp.Clone();
                _settings.Enabled = copy.Enabled;
                _settings.AutoStart = copy.AutoStart;
                _settings.ShowTrayIcon = copy.ShowTrayIcon;
                _settings.ShakeWhileDragging = copy.ShakeWhileDragging;
                _settings.ScreenEdgeTrigger = copy.ScreenEdgeTrigger;
                _settings.ScreenEdgeSide = copy.ScreenEdgeSide;
                _settings.ScreenEdgeDelayMs = copy.ScreenEdgeDelayMs;
                _settings.ShakeSensitivity = copy.ShakeSensitivity;
                _settings.AutoCloseAfterDragOut = copy.AutoCloseAfterDragOut;
                _settings.AutoHideEmptyShelf = copy.AutoHideEmptyShelf;
                _settings.AlwaysOnTop = copy.AlwaysOnTop;
                _settings.QuickHotkeys = copy.QuickHotkeys;
                _settings.HotkeyOpenShelf = copy.HotkeyOpenShelf;
                _settings.HotkeyPause = copy.HotkeyPause;
                _settings.HotkeySettings = copy.HotkeySettings;
                _settings.Language = copy.Language;
                _settings.ThemeMode = copy.ThemeMode;
                _settings.PauseInFullscreen = copy.PauseInFullscreen;
                _settings.AutoDetectGames = copy.AutoDetectGames;
                _settings.ExcludedProcesses = copy.ExcludedProcesses;
                _settings.AutoExcludedWhitelist = copy.AutoExcludedWhitelist;
                _settings.AutoAddedProcesses = copy.AutoAddedProcesses;
                _settings.Normalize();
                ApplyFullState(prevLang, prevDark);
            };
            _settingsForm.ExitRequested += ExitApplication;
        }

        private void ApplyFullState(string prevLang, bool prevDark)
        {
            Localizer.SetLanguage(_settings.Language);
            AppSettings.Save(_settings, _settingsPath);
            AppSettings.ApplyAutoStart(_settings.AutoStart, _exePath);
            _inputMonitor.SetQuickHotkeys(_settings.QuickHotkeys, _settings.HotkeyOpenShelf, _settings.HotkeyPause, _settings.HotkeySettings);
            for (int i = 0; i < _shelves.Count; i++) _shelves[i].ApplySettings(_settings);

            ThemePalette next = ThemePalette.Create(_settings.ThemeMode);
            bool themeChanged = next.IsDark != prevDark;
            if (themeChanged) ApplyTheme(next);
            UpdateTrayStatus();
            if (!themeChanged)
            {
                if (!string.Equals(prevLang, Localizer.ActiveLanguage, StringComparison.OrdinalIgnoreCase)) RecreateSettingsFormIfOpen();
                else if (_settingsForm != null && !_settingsForm.IsDisposed) _settingsForm.RefreshFromExternalChange();
            }
        }

        private void RecreateSettingsFormIfOpen()
        {
            if (_settingsForm == null || _settingsForm.IsDisposed) return;
            bool vis = _settingsForm.Visible;
            Point loc = _settingsForm.Location;
            string tab = _settingsForm.ActiveTabKey;
            _settingsForm.Dispose();
            _settingsForm = null;
            if (vis)
            {
                CreateSettingsForm(tab);
                _settingsForm.StartPosition = FormStartPosition.Manual;
                _settingsForm.Location = loc;
                _settingsForm.Show();
                if (!string.IsNullOrEmpty(_availableUpdateVersion)) _settingsForm.ShowUpdateBanner(_availableUpdateVersion, _availableUpdateUrl);
            }
        }

        private void OnSettingsChanged(AppSettings updated)
        {
            AppSettings.Save(updated, _settingsPath);
            AppSettings.ApplyAutoStart(updated.AutoStart, _exePath);
            _inputMonitor.SetQuickHotkeys(updated.QuickHotkeys, updated.HotkeyOpenShelf, updated.HotkeyPause, updated.HotkeySettings);
            for (int i = 0; i < _shelves.Count; i++) _shelves[i].ApplySettings(updated);
            UpdateTrayStatus();
        }

        private void UpdateTrayStatus()
        {
            _menuOpenShelf.Text = Localizer.T("tray.open_shelf");
            _menuSettings.Text = Localizer.T("tray.settings");
            _menuPauseTimed.Text = Localizer.T("tray.pause_for");
            _menuPause15m.Text = Localizer.T("tray.pause_15m");
            _menuPause30m.Text = Localizer.T("tray.pause_30m");
            _menuPause1h.Text = Localizer.T("tray.pause_1h");
            _menuAutoStart.Text = Localizer.T("tray.autostart");
            _menuAutoStart.Checked = _settings.AutoStart;
            _menuCheckUpdates.Text = Localizer.T("tray.check_updates");
            _menuExit.Text = Localizer.T("tray.exit");
            _notifyIcon.Visible = _settings.ShowTrayIcon;

            bool hasUpd = !string.IsNullOrEmpty(_availableUpdateVersion);
            _menuUpdateAvailable.Visible = hasUpd;
            if (hasUpd) _menuUpdateAvailable.Text = Localizer.F("tray.update_available", _availableUpdateVersion);

            if (_settings.Enabled)
            {
                _notifyIcon.Icon = _activeIcon;
                _notifyIcon.Text = Localizer.T("tray.active_tooltip");
                _menuTogglePause.Text = Localizer.T("tray.pause");
                _menuTogglePause.Tag = TrayMenuIconKind.Pause;
                _menuHeader.SetStatus(true, Localizer.T("status.active"));
            }
            else
            {
                _notifyIcon.Icon = _pausedIcon;
                _menuTogglePause.Text = Localizer.T("tray.resume");
                _menuTogglePause.Tag = TrayMenuIconKind.Play;
                int rem = _timedPauseUntilUtc.HasValue ? Math.Max(1, (int)Math.Ceiling((_timedPauseUntilUtc.Value - DateTime.UtcNow).TotalMinutes)) : 0;
                if (rem > 0)
                {
                    _notifyIcon.Text = Localizer.F("tray.timed_pause_tooltip", rem);
                    _menuHeader.SetStatus(false, Localizer.F("tray.status_timed_pause", rem));
                }
                else
                {
                    _notifyIcon.Text = Localizer.T("tray.paused_tooltip");
                    _menuHeader.SetStatus(false, Localizer.T("status.paused"));
                }
            }
        }

        private void OnStartupUpdateTick(object sender, EventArgs e)
        {
            _startupUpdateTimer.Stop();
            UpdateChecker.CheckAsync(AppVersion.Full, AppSettings.IsCurrentProcessPortable(), delegate(UpdateCheckResult res)
            {
                if (_disposed || !res.Success || !res.UpdateAvailable) return;
                _availableUpdateVersion = res.LatestVersion;
                _availableUpdateUrl = res.DirectDownloadUrl ?? res.ReleaseUrl;
                try
                {
                    _trayMenu.BeginInvoke(new Action(delegate
                    {
                        UpdateTrayStatus();
                        if (_settingsForm != null && !_settingsForm.IsDisposed && _settingsForm.Visible) _settingsForm.ShowUpdateBanner(_availableUpdateVersion, _availableUpdateUrl);
                    }));
                }
                catch { }
            });
        }

        private void OnCheckUpdatesFromTray(object sender, EventArgs e)
        {
            UpdateChecker.CheckAsync(AppVersion.Full, AppSettings.IsCurrentProcessPortable(), delegate(UpdateCheckResult res)
            {
                if (_disposed) return;
                Action ui = delegate
                {
                    if (!res.Success) MessageBox.Show(Localizer.T("update.unavailable"), "DropShelf", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    else if (res.UpdateAvailable)
                    {
                        _availableUpdateVersion = res.LatestVersion;
                        _availableUpdateUrl = res.DirectDownloadUrl ?? res.ReleaseUrl;
                        UpdateTrayStatus();
                        if (MessageBox.Show(Localizer.F("update.available", _availableUpdateVersion), "DropShelf", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                        {
                            OpenPendingUpdateUrl();
                        }
                    }
                    else MessageBox.Show(Localizer.F("update.latest", AppVersion.Display), "DropShelf", MessageBoxButtons.OK, MessageBoxIcon.Information);
                };
                if (_trayMenu.IsHandleCreated) _trayMenu.BeginInvoke(ui); else ui();
            });
        }

        private void OpenPendingUpdateUrl()
        {
            if (string.IsNullOrEmpty(_availableUpdateUrl)) return;
            try { Process.Start(_availableUpdateUrl); } catch (Exception ex) { AppLogger.LogError("OpenUpdate", ex); }
        }

        private void ExitApplication()
        {
            ExitThread();
        }

        protected override void ExitThreadCore()
        {
            CleanupResources();
            base.ExitThreadCore();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) CleanupResources();
            base.Dispose(disposing);
        }

        private void CleanupResources()
        {
            if (_disposed) return;
            _disposed = true;
            for (int i = _shelves.Count - 1; i >= 0; i--) { try { _shelves[i].Close(); _shelves[i].Dispose(); } catch { } }
            _shelves.Clear();
            ShelfStorage.CleanupOwnedTempFiles();
            if (_settingsForm != null && !_settingsForm.IsDisposed) _settingsForm.Dispose();
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _pauseResumeTimer.Dispose();
            _startupUpdateTimer.Dispose();
            _trayMenu.Dispose();
            _activeIcon.Dispose();
            _pausedIcon.Dispose();
            _inputMonitor.Dispose();
        }
    }
}
