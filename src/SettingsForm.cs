using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace DropShelf
{
    public sealed class SettingsForm : Form
    {
        private readonly AppSettings _settings;
        private readonly uint _ownProcessId;
        private readonly ThemePalette _theme;
        private bool _loading;

        private ThemePillButton _themePill;
        private LanguagePillButton _langPill;
        private StatusPillButton _statusPill;
        private ToolTip _headerTip;
        private UpdateBannerControl _updateBanner;
        private string _pendingDownloadUrl;
        private bool _autoCheckedUpdates;

        private SegmentedControl _tabBar;
        private Panel _tabGeneral;
        private Panel _tabShelf;
        private Panel _tabGames;
        private string _activeTabKey = "General";

        private ToggleSwitch _tglAutoStart;
        private ToggleSwitch _tglShowTrayIcon;
        private ToggleSwitch _tglQuickHotkeys;
        private HotkeyRecorderButton _hkOpen;
        private HotkeyRecorderButton _hkPause;
        private HotkeyRecorderButton _hkSettings;

        private ShelfPreviewBanner _banner;
        private ToggleSwitch _tglShakeDrag;
        private ToggleSwitch _tglEdgeTrigger;
        private SegmentedControl _segEdgeSide;
        private ModernSlider _sliderSensitivity;
        private ValuePillBadge _badgeSens;
        private ModernSlider _sliderEdgeDelay;
        private ValuePillBadge _badgeEdgeDelay;
        private ToggleSwitch _tglAutoClose;
        private ToggleSwitch _tglAutoHideEmpty;
        private ToggleSwitch _tglTopmost;

        private ToggleSwitch _tglPauseFullscreen;
        private ToggleSwitch _tglAutoDetectGames;
        private ExclusionsListControl _exclusionsList;
        private ModernButton _btnScanGames;
        private ModernButton _btnAddRunning;
        private ModernButton _btnAddManual;

        private Panel _footerDivider;
        private Label _lblAuthor;
        private GhostLinkButton _btnUpdates;
        private GhostLinkButton _btnProfile;
        private ContextMenuStrip _profileMenu;
        private ThemedMenuRenderer _profileMenuRenderer;
        private bool _checkingUpdates;
        private ModernButton _btnOpenShelf;
        private ModernButton _btnClose;

        public string ActiveTabKey { get { return _activeTabKey; } }

        public event Action<AppSettings> SettingsChanged;
        public event Action OpenShelfRequested;
        public event Action TogglePauseRequested;
        public event Action<string> LanguageSwitchRequested;
        public event Action<string> ThemeSwitchRequested;
        public event Action<bool> HotkeyRecordingChanged;
        public event Action ResetRequested;
        public event Action<AppSettings> ImportRequested;
        public event Action ExitRequested;

        public SettingsForm(AppSettings settings, Icon appIcon, uint ownProcessId, ThemePalette theme, string initialTabKey)
        {
            _settings = settings;
            _ownProcessId = ownProcessId;
            _theme = theme ?? ThemePalette.CreateCurrent();
            _activeTabKey = NormalizeTabKey(initialTabKey);
            if (appIcon != null) Icon = appIcon;

            InitializeLayout();
            LoadFromSettings();
            SelectTab(_activeTabKey);
        }

        private static string NormalizeTabKey(string raw)
        {
            if (string.Equals(raw, "Shelf", StringComparison.OrdinalIgnoreCase)) return "Shelf";
            if (string.Equals(raw, "Games", StringComparison.OrdinalIgnoreCase)) return "Games";
            return "General";
        }

        public void SelectTab(string tabKey)
        {
            _activeTabKey = NormalizeTabKey(tabKey);
            if (_tabBar != null) _tabBar.SetSelectedKeySilently(_activeTabKey);
            if (_tabGeneral != null) _tabGeneral.Visible = (_activeTabKey == "General");
            if (_tabShelf != null) _tabShelf.Visible = (_activeTabKey == "Shelf");
            if (_tabGames != null) _tabGames.Visible = (_activeTabKey == "Games");
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ThemePalette.ApplyWindowChrome(Handle, _theme.IsDark);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(44 - 210, 38 - 210, 420, 420);
                using (PathGradientBrush pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterPoint = new PointF(44, 38);
                    pgb.CenterColor = Color.FromArgb(_theme.IsDark ? 28 : 16, _theme.Accent);
                    pgb.SurroundColors = new Color[] { Color.FromArgb(0, _theme.Accent) };
                    g.FillPath(pgb, gp);
                }
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible && !Disposing && !IsDisposed)
            {
                if (!_autoCheckedUpdates)
                {
                    _autoCheckedUpdates = true;
                    StartSilentUpdateCheck();
                }
            }
            else
            {
                if (_hkOpen != null) _hkOpen.CancelRecording();
                if (_hkPause != null) _hkPause.CancelRecording();
                if (_hkSettings != null) _hkSettings.CancelRecording();
            }
        }

        private void StartSilentUpdateCheck()
        {
            UpdateChecker.CheckAsync(AppVersion.Full, AppSettings.IsCurrentProcessPortable(), delegate(UpdateCheckResult res)
            {
                if (IsDisposed || Disposing || !res.Success || !res.UpdateAvailable) return;
                try
                {
                    BeginInvoke(new Action(delegate { ShowUpdateBanner(res.LatestVersion, res.DirectDownloadUrl ?? res.ReleaseUrl); }));
                }
                catch { }
            });
        }

        public void ShowUpdateBanner(string version, string url)
        {
            if (_updateBanner == null) return;
            _pendingDownloadUrl = url;
            _updateBanner.SetContent(Localizer.F("update.banner_text", version), Localizer.T("update.download"));
            if (!_updateBanner.Visible)
            {
                _updateBanner.Visible = true;
                ReflowLayout();
            }
        }

        public void HideUpdateBanner()
        {
            if (_updateBanner != null && _updateBanner.Visible)
            {
                _updateBanner.Visible = false;
                ReflowLayout();
            }
        }

        private void ReflowLayout()
        {
            int pad = 20;
            int y = 16 + 64;
            if (_updateBanner.Visible)
            {
                _updateBanner.Location = new Point(pad, y);
                y += _updateBanner.Height + 12;
            }
            _tabBar.Location = new Point(pad, y);
            y += _tabBar.Height + 14;
            _tabGeneral.Location = new Point(pad, y);
            _tabShelf.Location = new Point(pad, y);
            _tabGames.Location = new Point(pad, y);
            y += _tabGeneral.Height + 14;

            _footerDivider.Location = new Point(pad, y);
            _footerDivider.Size = new Size(ClientSize.Width - pad * 2, 1);
            y += 12;

            _lblAuthor.Location = new Point(pad + 2, y + 1);
            _btnUpdates.Location = new Point(pad - 5, y + 17);
            PositionFooterLinks();
            _btnClose.Location = new Point(ClientSize.Width - pad - 100, y);
            _btnOpenShelf.Location = new Point(_btnClose.Left - 170, y);
            ClientSize = new Size(600, y + 36 + 18);
        }

        public void RefreshFromExternalChange()
        {
            if (InvokeRequired) { BeginInvoke(new Action(RefreshFromExternalChange)); return; }
            LoadFromSettings();
        }

        private void InitializeLayout()
        {
            Text = Localizer.T("window.settings_title");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            DoubleBuffered = true;
            Font = new Font("Segoe UI", 9.0F, FontStyle.Regular);
            BackColor = _theme.WindowBg;
            ForeColor = _theme.TextPrimary;
            ClientSize = new Size(600, 698);

            int pad = 20;
            int cardW = ClientSize.Width - pad * 2;
            int y = 16;
            _headerTip = new ToolTip();

            Panel headerBadge = new Panel();
            headerBadge.Location = new Point(pad, y + 1);
            headerBadge.Size = new Size(44, 44);
            headerBadge.BackColor = Color.Transparent;
            headerBadge.Paint += delegate(object s, PaintEventArgs pe)
            {
                AppIconRenderer.DrawAppBadge(pe.Graphics, new Rectangle(0, 0, headerBadge.Width, headerBadge.Height), _theme);
            };
            Controls.Add(headerBadge);

            Label lblTitle = new Label();
            lblTitle.Text = "DropShelf";
            lblTitle.Font = new Font("Segoe UI", 15.5F, FontStyle.Bold);
            lblTitle.ForeColor = _theme.TextPrimary;
            lblTitle.BackColor = Color.Transparent;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(pad + 56, y - 2);
            Controls.Add(lblTitle);

            Label lblSubtitle = new Label();
            lblSubtitle.Text = Localizer.T("app.subtitle");
            lblSubtitle.Font = new Font("Segoe UI", 8.9F, FontStyle.Regular);
            lblSubtitle.ForeColor = _theme.TextSecondary;
            lblSubtitle.BackColor = Color.Transparent;
            lblSubtitle.AutoSize = true;
            lblSubtitle.Location = new Point(pad + 57, y + 27);
            Controls.Add(lblSubtitle);

            _statusPill = new StatusPillButton(_theme);
            _statusPill.Location = new Point(ClientSize.Width - pad - _statusPill.Width, y + 9);
            _statusPill.Click += delegate { if (TogglePauseRequested != null) TogglePauseRequested(); };
            Controls.Add(_statusPill);

            _langPill = new LanguagePillButton(_theme);
            _langPill.Location = new Point(_statusPill.Left - _langPill.Width - 8, y + 9);
            _langPill.Click += delegate { if (LanguageSwitchRequested != null) LanguageSwitchRequested(_langPill.NextSetting()); };
            Controls.Add(_langPill);

            _themePill = new ThemePillButton(_theme);
            _themePill.Location = new Point(_langPill.Left - _themePill.Width - 8, y + 9);
            _themePill.Click += delegate
            {
                string next = _themePill.NextSetting();
                _themePill.ThemeMode = next;
                UpdateThemeTooltip();
                if (ThemeSwitchRequested != null) ThemeSwitchRequested(next);
            };
            Controls.Add(_themePill);

            y += 64;

            _updateBanner = new UpdateBannerControl(_theme);
            _updateBanner.Location = new Point(pad, y);
            _updateBanner.Size = new Size(cardW, 44);
            _updateBanner.Visible = false;
            _updateBanner.DownloadClicked += delegate
            {
                if (!string.IsNullOrEmpty(_pendingDownloadUrl))
                {
                    try { Process.Start(_pendingDownloadUrl); } catch (Exception ex) { AppLogger.LogError("OpenUpdate", ex); }
                }
            };
            _updateBanner.DismissClicked += HideUpdateBanner;
            Controls.Add(_updateBanner);

            _tabBar = new SegmentedControl(_theme);
            _tabBar.Location = new Point(pad, y);
            _tabBar.Size = new Size(cardW, 36);
            _tabBar.SetOptions(
                new string[] { "General", "Shelf", "Games" },
                new string[] { Localizer.T("tab.general"), Localizer.T("tab.shelf"), Localizer.T("tab.games") },
                new string[] { "general", "shelf", "games" });
            _tabBar.SelectedKeyChanged += delegate { SelectTab(_tabBar.SelectedKey); };
            Controls.Add(_tabBar);
            y += _tabBar.Height + 14;

            const int tabH = 488;
            const int rowH = 46;

            // --- Tab 0: General ---
            _tabGeneral = new Panel();
            _tabGeneral.Location = new Point(pad, y);
            _tabGeneral.Size = new Size(cardW, tabH);
            _tabGeneral.BackColor = _theme.WindowBg;

            _banner = new ShelfPreviewBanner(_theme);
            _banner.Location = new Point(0, 0);
            _banner.Size = new Size(cardW, 68);
            _banner.SetContent(Localizer.T("banner.title"), Localizer.T("banner.sub"), Localizer.T("banner.test_hint"));
            _banner.ActionClicked += delegate { if (OpenShelfRequested != null) OpenShelfRequested(); };
            _tabGeneral.Controls.Add(_banner);

            RoundedCardPanel cardSystem = new RoundedCardPanel(_theme);
            cardSystem.Location = new Point(0, 82);
            cardSystem.Size = new Size(cardW, 132);
            AddCardHeader(cardSystem, Localizer.T("card.system"), 18, 10);
            _tglAutoStart = AddToggleRow(cardSystem, SettingIconKind.Autostart, Localizer.T("general.autostart.title"), Localizer.T("general.autostart.sub"), 28, true);
            _tglShowTrayIcon = AddToggleRow(cardSystem, SettingIconKind.TrayIcon, Localizer.T("general.tray_icon.title"), Localizer.T("general.tray_icon.sub"), 28 + rowH, false);
            _tabGeneral.Controls.Add(cardSystem);

            RoundedCardPanel cardHotkeysToggle = new RoundedCardPanel(_theme);
            cardHotkeysToggle.Location = new Point(0, 228);
            cardHotkeysToggle.Size = new Size(cardW, 86);
            AddCardHeader(cardHotkeysToggle, Localizer.T("card.hotkeys"), 18, 10);
            _tglQuickHotkeys = AddToggleRow(cardHotkeysToggle, SettingIconKind.QuickHotkeys, Localizer.T("general.quick_hotkeys.title"), Localizer.T("general.quick_hotkeys.sub"), 28, false);
            _tabGeneral.Controls.Add(cardHotkeysToggle);

            RoundedCardPanel cardShortcuts = new RoundedCardPanel(_theme);
            cardShortcuts.Location = new Point(0, 328);
            cardShortcuts.Size = new Size(cardW, 126);
            AddCardHeader(cardShortcuts, Localizer.T("card.shortcuts"), 18, 11);
            _hkOpen = AddHotkeyRow(cardShortcuts, "Open", Localizer.T("hotkey.open_desc"), 34, cardW);
            _hkPause = AddHotkeyRow(cardShortcuts, "Pause", Localizer.T("hotkey.pause_desc"), 62, cardW);
            _hkSettings = AddHotkeyRow(cardShortcuts, "Settings", Localizer.T("hotkey.settings_desc"), 90, cardW);
            _tabGeneral.Controls.Add(cardShortcuts);
            Controls.Add(_tabGeneral);

            // --- Tab 1: Shelf ---
            _tabShelf = new Panel();
            _tabShelf.Location = new Point(pad, y);
            _tabShelf.Size = new Size(cardW, tabH);
            _tabShelf.BackColor = _theme.WindowBg;
            _tabShelf.Visible = false;

            RoundedCardPanel cardTriggers = new RoundedCardPanel(_theme);
            cardTriggers.Location = new Point(0, 0);
            cardTriggers.Size = new Size(cardW, 250);
            AddCardHeader(cardTriggers, Localizer.T("card.triggers"), 18, 10);
            _tglShakeDrag = AddToggleRow(cardTriggers, SettingIconKind.Shake, Localizer.T("shelf.shake.title"), Localizer.T("shelf.shake.sub"), 28, true);
            _tglEdgeTrigger = AddToggleRow(cardTriggers, SettingIconKind.Edge, Localizer.T("shelf.edge.title"), Localizer.T("shelf.edge.sub"), 28 + rowH, false);

            int s1Y = 132;
            Label lblEdge = new Label();
            lblEdge.Text = Localizer.T("shelf.edge_side");
            lblEdge.ForeColor = _theme.TextPrimary;
            lblEdge.BackColor = _theme.CardBg;
            lblEdge.AutoSize = true;
            lblEdge.Location = new Point(18, s1Y + 5);
            _segEdgeSide = new SegmentedControl(_theme);
            _segEdgeSide.Location = new Point(174, s1Y);
            _segEdgeSide.Size = new Size(cardW - 192, 28);
            _segEdgeSide.SetOptions(new string[] { "Left", "Right", "Both" }, new string[] { Localizer.T("edge.left"), Localizer.T("edge.right"), Localizer.T("edge.both") }, null);
            _segEdgeSide.SelectedKeyChanged += OnControlChanged;
            cardTriggers.Controls.Add(lblEdge);
            cardTriggers.Controls.Add(_segEdgeSide);

            int s2Y = 172;
            Label lblSens = new Label();
            lblSens.Text = Localizer.T("shelf.sensitivity");
            lblSens.ForeColor = _theme.TextPrimary;
            lblSens.BackColor = _theme.CardBg;
            lblSens.AutoSize = true;
            lblSens.Location = new Point(18, s2Y + 4);
            _sliderSensitivity = new ModernSlider(_theme);
            _sliderSensitivity.Minimum = 1;
            _sliderSensitivity.Maximum = 10;
            _sliderSensitivity.Location = new Point(174, s2Y);
            _sliderSensitivity.Size = new Size(250, 24);
            _sliderSensitivity.ValueChanged += OnControlChanged;
            _badgeSens = new ValuePillBadge(_theme);
            _badgeSens.Location = new Point(428, s2Y + 1);
            _badgeSens.Size = new Size(cardW - 446, 22);
            cardTriggers.Controls.Add(lblSens);
            cardTriggers.Controls.Add(_sliderSensitivity);
            cardTriggers.Controls.Add(_badgeSens);

            int s3Y = 208;
            Label lblDelay = new Label();
            lblDelay.Text = Localizer.T("shelf.edge_delay");
            lblDelay.ForeColor = _theme.TextPrimary;
            lblDelay.BackColor = _theme.CardBg;
            lblDelay.AutoSize = true;
            lblDelay.Location = new Point(18, s3Y + 4);
            _sliderEdgeDelay = new ModernSlider(_theme);
            _sliderEdgeDelay.Minimum = 10;
            _sliderEdgeDelay.Maximum = 60;
            _sliderEdgeDelay.Location = new Point(174, s3Y);
            _sliderEdgeDelay.Size = new Size(250, 24);
            _sliderEdgeDelay.ValueChanged += OnControlChanged;
            _badgeEdgeDelay = new ValuePillBadge(_theme);
            _badgeEdgeDelay.Location = new Point(428, s3Y + 1);
            _badgeEdgeDelay.Size = new Size(cardW - 446, 22);
            cardTriggers.Controls.Add(lblDelay);
            cardTriggers.Controls.Add(_sliderEdgeDelay);
            cardTriggers.Controls.Add(_badgeEdgeDelay);
            _tabShelf.Controls.Add(cardTriggers);

            RoundedCardPanel cardBehavior = new RoundedCardPanel(_theme);
            cardBehavior.Location = new Point(0, 264);
            cardBehavior.Size = new Size(cardW, 178);
            AddCardHeader(cardBehavior, Localizer.T("card.behavior"), 18, 10);
            _tglAutoClose = AddToggleRow(cardBehavior, SettingIconKind.Pin, Localizer.T("shelf.autoclose.title"), Localizer.T("shelf.autoclose.sub"), 28, true);
            _tglAutoHideEmpty = AddToggleRow(cardBehavior, SettingIconKind.AutoHide, Localizer.T("shelf.autohide_empty.title"), Localizer.T("shelf.autohide_empty.sub"), 28 + rowH, true);
            _tglTopmost = AddToggleRow(cardBehavior, SettingIconKind.Topmost, Localizer.T("shelf.topmost.title"), Localizer.T("shelf.topmost.sub"), 28 + rowH * 2, false);
            _tabShelf.Controls.Add(cardBehavior);
            Controls.Add(_tabShelf);

            // --- Tab 2: Games ---
            _tabGames = new Panel();
            _tabGames.Location = new Point(pad, y);
            _tabGames.Size = new Size(cardW, tabH);
            _tabGames.BackColor = _theme.WindowBg;
            _tabGames.Visible = false;

            RoundedCardPanel cardProt = new RoundedCardPanel(_theme);
            cardProt.Location = new Point(0, 0);
            cardProt.Size = new Size(cardW, 132);
            AddCardHeader(cardProt, Localizer.T("card.game_protection"), 18, 10);
            _tglPauseFullscreen = AddToggleRow(cardProt, SettingIconKind.Fullscreen, Localizer.T("general.fullscreen.title"), Localizer.T("general.fullscreen.sub"), 28, true);
            _tglAutoDetectGames = AddToggleRow(cardProt, SettingIconKind.GameShield, Localizer.T("general.autogames.title"), Localizer.T("general.autogames.sub"), 28 + rowH, false);
            _tabGames.Controls.Add(cardProt);

            RoundedCardPanel cardExcl = new RoundedCardPanel(_theme);
            cardExcl.Location = new Point(0, 146);
            cardExcl.Size = new Size(cardW, 342);
            AddCardHeader(cardExcl, Localizer.T("card.exclusions"), 18, 12);

            _exclusionsList = new ExclusionsListControl(_theme);
            _exclusionsList.EmptyText = Localizer.T("excl.empty");
            _exclusionsList.AutoBadgeText = Localizer.T("excl.auto_badge");
            _exclusionsList.Location = new Point(18, 34);
            _exclusionsList.Size = new Size(cardW - 36, 248);
            _exclusionsList.RemoveRequested += delegate(string item)
            {
                if (_settings.RemoveExclusion(item))
                {
                    _exclusionsList.SetItems(_settings.ExcludedProcesses, _settings.IsAutoAdded);
                    NotifySettingsChanged();
                }
            };
            cardExcl.Controls.Add(_exclusionsList);

            int innerW = cardW - 36;
            int gap = 10;
            int btnW = (innerW - gap * 2) / 3;
            int lastW = innerW - btnW * 2 - gap * 2;
            _btnScanGames = new ModernButton(_theme);
            _btnScanGames.Text = Localizer.T("excl.scan");
            _btnScanGames.Location = new Point(18, 294);
            _btnScanGames.Size = new Size(btnW, 32);
            _btnScanGames.Click += OnScanGamesClick;

            _btnAddRunning = new ModernButton(_theme);
            _btnAddRunning.Text = Localizer.T("excl.running");
            _btnAddRunning.Location = new Point(18 + btnW + gap, 294);
            _btnAddRunning.Size = new Size(btnW, 32);
            _btnAddRunning.Click += OnAddRunningClick;

            _btnAddManual = new ModernButton(_theme);
            _btnAddManual.Text = Localizer.T("excl.manual");
            _btnAddManual.Location = new Point(18 + (btnW + gap) * 2, 294);
            _btnAddManual.Size = new Size(lastW, 32);
            _btnAddManual.Click += OnAddManualClick;

            cardExcl.Controls.Add(_btnScanGames);
            cardExcl.Controls.Add(_btnAddRunning);
            cardExcl.Controls.Add(_btnAddManual);
            _tabGames.Controls.Add(cardExcl);
            Controls.Add(_tabGames);

            y += tabH + 14;

            _footerDivider = new Panel();
            _footerDivider.BackColor = _theme.Divider;
            _footerDivider.Location = new Point(pad, y);
            _footerDivider.Size = new Size(cardW, 1);
            Controls.Add(_footerDivider);
            y += 12;

            _lblAuthor = new Label();
            _lblAuthor.Text = "DropShelf " + AppVersion.Badge + " · SystemFix";
            _lblAuthor.Font = new Font("Segoe UI", 8.4F, FontStyle.Regular);
            _lblAuthor.ForeColor = _theme.TextMuted;
            _lblAuthor.BackColor = _theme.WindowBg;
            _lblAuthor.AutoSize = true;
            _lblAuthor.Location = new Point(pad + 2, y + 1);
            Controls.Add(_lblAuthor);

            _btnUpdates = new GhostLinkButton(_theme, GhostLinkIcon.Updates);
            _btnUpdates.Text = Localizer.T("footer.updates");
            _btnUpdates.Location = new Point(pad - 5, y + 17);
            _btnUpdates.Click += OnCheckUpdatesClick;
            Controls.Add(_btnUpdates);

            _btnProfile = new GhostLinkButton(_theme, GhostLinkIcon.Profile);
            _btnProfile.Text = Localizer.T("footer.profile");
            _btnProfile.Location = new Point(_btnUpdates.Right + 6, y + 17);
            _btnProfile.Click += delegate { if (_profileMenu != null) _profileMenu.Show(_btnProfile, new Point(0, -4), ToolStripDropDownDirection.AboveRight); };
            Controls.Add(_btnProfile);
            PositionFooterLinks();
            BuildProfileMenu();

            _btnClose = new ModernButton(_theme);
            _btnClose.Text = Localizer.T("footer.close");
            _btnClose.Location = new Point(ClientSize.Width - pad - 100, y);
            _btnClose.Size = new Size(100, 36);
            _btnClose.Click += delegate { Hide(); };

            _btnOpenShelf = new ModernButton(_theme);
            _btnOpenShelf.Text = Localizer.T("footer.open_shelf");
            _btnOpenShelf.IsPrimary = true;
            _btnOpenShelf.Location = new Point(_btnClose.Left - 170, y);
            _btnOpenShelf.Size = new Size(160, 36);
            _btnOpenShelf.Click += delegate { if (OpenShelfRequested != null) OpenShelfRequested(); };

            Controls.Add(_btnOpenShelf);
            Controls.Add(_btnClose);

            ClientSize = new Size(600, y + 36 + 18);
        }

        private void AddCardHeader(Control card, string text, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = text.ToUpperInvariant();
            lbl.UseMnemonic = false;
            lbl.Font = new Font("Segoe UI", 7.4F, FontStyle.Bold);
            lbl.ForeColor = _theme.TextMuted;
            lbl.BackColor = _theme.CardBg;
            lbl.AutoSize = true;
            lbl.Location = new Point(x, y);
            card.Controls.Add(lbl);
        }

        private ToggleSwitch AddToggleRow(Control card, SettingIconKind icon, string title, string subtitle, int y, bool addDivider)
        {
            SettingRowControl row = new SettingRowControl(_theme, icon, title, subtitle, addDivider, card.Width - 2);
            row.Location = new Point(1, y);
            row.Toggle.CheckedChanged += OnControlChanged;
            card.Controls.Add(row);
            return row.Toggle;
        }

        private HotkeyRecorderButton AddHotkeyRow(Control card, string slot, string descText, int y, int cardW)
        {
            HotkeyRecorderButton rec = new HotkeyRecorderButton(_theme);
            rec.Location = new Point(18, y);
            rec.Size = new Size(146, 20);
            rec.RecordingText = Localizer.T("hotkey.press_keys");
            rec.RecordingStateChanged += delegate(bool isRec) { if (HotkeyRecordingChanged != null) HotkeyRecordingChanged(isRec); };
            rec.KeyComboCaptured += delegate(bool c, bool a, bool s, int vk) { OnHotkeyCaptured(slot, c, a, s, vk); };
            rec.ResetToDefaultRequested += delegate { OnHotkeyReset(slot); };
            _headerTip.SetToolTip(rec, Localizer.T("hotkey.tooltip"));
            card.Controls.Add(rec);

            Label desc = new Label();
            desc.Text = descText;
            desc.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            desc.ForeColor = _theme.TextSecondary;
            desc.BackColor = _theme.CardBg;
            desc.Location = new Point(176, y);
            desc.Size = new Size(cardW - 194, 20);
            desc.TextAlign = ContentAlignment.MiddleLeft;
            card.Controls.Add(desc);
            return rec;
        }

        private void OnHotkeyCaptured(string slot, bool ctrl, bool alt, bool shift, int vk)
        {
            HotkeySpec spec;
            if (!HotkeySpec.TryFromKeyInput(ctrl, alt, shift, vk, out spec)) return;
            string next = spec.FormatCanonical();
            string cur = GetSlot(slot);
            if (string.Equals(next, cur, StringComparison.OrdinalIgnoreCase)) return;

            string[] slots = new string[] { "Open", "Pause", "Settings" };
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != slot && string.Equals(GetSlot(slots[i]), next, StringComparison.OrdinalIgnoreCase))
                {
                    SetSlot(slots[i], cur);
                    break;
                }
            }
            SetSlot(slot, next);
            _settings.Normalize();
            RefreshHotkeyTexts();
            NotifySettingsChanged();
        }

        private void OnHotkeyReset(string slot)
        {
            if (slot == "Open") _settings.HotkeyOpenShelf = "Ctrl+Alt+D";
            else if (slot == "Pause") _settings.HotkeyPause = "Ctrl+Alt+P";
            else _settings.HotkeySettings = "Ctrl+Alt+S";
            _settings.Normalize();
            RefreshHotkeyTexts();
            NotifySettingsChanged();
        }

        private string GetSlot(string slot)
        {
            if (slot == "Open") return _settings.HotkeyOpenShelf;
            if (slot == "Pause") return _settings.HotkeyPause;
            return _settings.HotkeySettings;
        }

        private void SetSlot(string slot, string val)
        {
            if (slot == "Open") _settings.HotkeyOpenShelf = val;
            else if (slot == "Pause") _settings.HotkeyPause = val;
            else _settings.HotkeySettings = val;
        }

        private void RefreshHotkeyTexts()
        {
            if (_hkOpen != null) _hkOpen.DisplayText = HotkeySpec.FormatDisplayOrFallback(_settings.HotkeyOpenShelf, "Ctrl+Alt+D");
            if (_hkPause != null) _hkPause.DisplayText = HotkeySpec.FormatDisplayOrFallback(_settings.HotkeyPause, "Ctrl+Alt+P");
            if (_hkSettings != null) _hkSettings.DisplayText = HotkeySpec.FormatDisplayOrFallback(_settings.HotkeySettings, "Ctrl+Alt+S");
        }

        private void UpdateThemeTooltip()
        {
            string m = ThemePalette.NormalizeThemeMode(_themePill.ThemeMode);
            string lbl = m == "Dark" ? Localizer.T("theme.dark") : (m == "Light" ? Localizer.T("theme.light") : Localizer.T("theme.auto"));
            _headerTip.SetToolTip(_themePill, Localizer.F("theme.tooltip", lbl));
        }

        private void LoadFromSettings()
        {
            _loading = true;
            try
            {
                _settings.Normalize();
                _statusPill.Active = _settings.Enabled;
                _langPill.LanguageSetting = _settings.Language;
                _themePill.ThemeMode = _settings.ThemeMode;
                UpdateThemeTooltip();

                _tglAutoStart.SetCheckedSilently(_settings.AutoStart);
                _tglShowTrayIcon.SetCheckedSilently(_settings.ShowTrayIcon);
                _tglQuickHotkeys.SetCheckedSilently(_settings.QuickHotkeys);
                _tglShakeDrag.SetCheckedSilently(_settings.ShakeWhileDragging);
                _tglEdgeTrigger.SetCheckedSilently(_settings.ScreenEdgeTrigger);
                _segEdgeSide.SetSelectedKeySilently(_settings.ScreenEdgeSide);
                _sliderSensitivity.Value = _settings.ShakeSensitivity;
                _sliderEdgeDelay.Value = _settings.ScreenEdgeDelayMs / 10;
                _tglAutoClose.SetCheckedSilently(_settings.AutoCloseAfterDragOut);
                _tglAutoHideEmpty.SetCheckedSilently(_settings.AutoHideEmptyShelf);
                _tglTopmost.SetCheckedSilently(_settings.AlwaysOnTop);
                _tglPauseFullscreen.SetCheckedSilently(_settings.PauseInFullscreen);
                _tglAutoDetectGames.SetCheckedSilently(_settings.AutoDetectGames);
                RefreshHotkeyTexts();
                UpdateBadges();
                _exclusionsList.SetItems(_settings.ExcludedProcesses, _settings.IsAutoAdded);
            }
            finally
            {
                _loading = false;
            }
        }

        private void UpdateBadges()
        {
            int s = _sliderSensitivity.Value;
            string desc = s <= 3 ? Localizer.T("sens.low") : (s <= 7 ? Localizer.T("sens.mid") : Localizer.T("sens.high"));
            _badgeSens.Text = s.ToString(CultureInfo.InvariantCulture) + " · " + desc;
            _badgeEdgeDelay.Text = (_sliderEdgeDelay.Value * 10).ToString(CultureInfo.InvariantCulture) + " " + Localizer.T("unit.ms");
        }

        private void OnControlChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            UpdateBadges();
            _settings.AutoStart = _tglAutoStart.Checked;
            _settings.ShowTrayIcon = _tglShowTrayIcon.Checked;
            _settings.QuickHotkeys = _tglQuickHotkeys.Checked;
            _settings.ShakeWhileDragging = _tglShakeDrag.Checked;
            _settings.ScreenEdgeTrigger = _tglEdgeTrigger.Checked;
            _settings.ScreenEdgeSide = AppSettings.NormalizeEdgeSide(_segEdgeSide.SelectedKey);
            _settings.ShakeSensitivity = _sliderSensitivity.Value;
            _settings.ScreenEdgeDelayMs = _sliderEdgeDelay.Value * 10;
            _settings.AutoCloseAfterDragOut = _tglAutoClose.Checked;
            _settings.AutoHideEmptyShelf = _tglAutoHideEmpty.Checked;
            _settings.AlwaysOnTop = _tglTopmost.Checked;
            _settings.PauseInFullscreen = _tglPauseFullscreen.Checked;
            _settings.AutoDetectGames = _tglAutoDetectGames.Checked;
            _settings.Normalize();
            NotifySettingsChanged();
        }

        private void NotifySettingsChanged()
        {
            if (SettingsChanged != null) SettingsChanged(_settings);
        }

        private void PositionFooterLinks()
        {
            if (_btnUpdates == null || _btnProfile == null) return;
            _btnUpdates.FitToText();
            _btnProfile.FitToText();
            _btnProfile.Location = new Point(_btnUpdates.Right + 6, _btnUpdates.Top);
        }

        private void BuildProfileMenu()
        {
            _profileMenu = new ContextMenuStrip();
            _profileMenuRenderer = new ThemedMenuRenderer(_theme);
            _profileMenu.Renderer = _profileMenuRenderer;
            _profileMenu.ShowImageMargin = false;
            _profileMenu.ShowCheckMargin = false;
            _profileMenu.Padding = new Padding(0, 5, 0, 5);
            _profileMenu.MinimumSize = new Size(216, 0);
            _profileMenu.Font = new Font("Segoe UI", 9.0F, FontStyle.Regular);
            Padding pad = new Padding(16, 6, 14, 6);

            ToolStripMenuItem miExp = new ToolStripMenuItem(Localizer.T("profile.export"));
            miExp.Tag = TrayMenuIconKind.Export;
            miExp.Padding = pad;
            miExp.Click += OnExportClick;

            ToolStripMenuItem miImp = new ToolStripMenuItem(Localizer.T("profile.import"));
            miImp.Tag = TrayMenuIconKind.Import;
            miImp.Padding = pad;
            miImp.Click += OnImportClick;

            ToolStripMenuItem miReset = new ToolStripMenuItem(Localizer.T("profile.reset"));
            miReset.Tag = TrayMenuIconKind.Reset;
            miReset.Padding = pad;
            miReset.Click += delegate
            {
                if (MessageBox.Show(this, Localizer.T("profile.reset_confirm"), "DropShelf", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes && ResetRequested != null)
                {
                    ResetRequested();
                }
            };

            ToolStripMenuItem miExit = new ToolStripMenuItem(Localizer.T("profile.exit"));
            miExit.Tag = TrayMenuIconKind.Exit;
            miExit.Padding = pad;
            miExit.Click += delegate { if (ExitRequested != null) ExitRequested(); };

            _profileMenu.Items.Add(miExp);
            _profileMenu.Items.Add(miImp);
            _profileMenu.Items.Add(new ToolStripSeparator());
            _profileMenu.Items.Add(miReset);
            _profileMenu.Items.Add(new ToolStripSeparator());
            _profileMenu.Items.Add(miExit);
            _profileMenu.Opening += delegate
            {
                _profileMenuRenderer.NativeRoundedCorners = ThemePalette.ApplyMenuChrome(_profileMenu.Handle, _theme.IsDark, _theme.MenuBorder);
            };
        }

        private void OnExportClick(object sender, EventArgs e)
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = Localizer.T("profile.export_title");
                sfd.Filter = Localizer.T("profile.file_filter");
                sfd.FileName = "DropShelf-settings.json";
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        AppSettings.Export(_settings, sfd.FileName);
                        MessageBox.Show(this, Localizer.T("profile.export_ok"), "DropShelf", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex) { MessageBox.Show(this, ex.Message, "DropShelf", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                }
            }
        }

        private void OnImportClick(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = Localizer.T("profile.import_title");
                ofd.Filter = Localizer.T("profile.file_filter");
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    AppSettings imp;
                    string err;
                    if (!AppSettings.TryImport(ofd.FileName, out imp, out err))
                    {
                        MessageBox.Show(this, Localizer.F("profile.import_err", err), "DropShelf", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (ImportRequested != null) ImportRequested(imp);
                    MessageBox.Show(IsDisposed ? null : (IWin32Window)this, Localizer.T("profile.import_ok"), "DropShelf", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private void OnCheckUpdatesClick(object sender, EventArgs e)
        {
            if (_checkingUpdates) return;
            _checkingUpdates = true;
            _btnUpdates.Text = Localizer.T("update.checking");
            _btnUpdates.IsMuted = true;
            PositionFooterLinks();

            UpdateChecker.CheckAsync(AppVersion.Full, AppSettings.IsCurrentProcessPortable(), delegate(UpdateCheckResult res)
            {
                if (IsDisposed || Disposing) return;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        _checkingUpdates = false;
                        _btnUpdates.Text = Localizer.T("footer.updates");
                        _btnUpdates.IsMuted = false;
                        PositionFooterLinks();
                        if (!res.Success) MessageBox.Show(this, Localizer.T("update.unavailable"), "DropShelf", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        else if (res.UpdateAvailable) ShowUpdateBanner(res.LatestVersion, res.DirectDownloadUrl ?? res.ReleaseUrl);
                        else MessageBox.Show(this, Localizer.F("update.latest", AppVersion.Display), "DropShelf", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }));
                }
                catch { _checkingUpdates = false; }
            });
        }

        private void OnScanGamesClick(object sender, EventArgs e)
        {
            List<DiscoveredGame> found = GameDetector.ScanInstalledGames();
            List<DiscoveredGame> filtered = new List<DiscoveredGame>();
            for (int i = 0; i < found.Count; i++)
            {
                if (!GameGuard.IsProcessExcluded(found[i].ExeName, _settings.ExcludedProcesses)) filtered.Add(found[i]);
            }
            if (filtered.Count == 0)
            {
                MessageBox.Show(this, Localizer.T("dlg.scan.empty"), Localizer.T("dlg.scan.title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (Form dlg = CreateSimpleDialog(Localizer.T("dlg.scan.title"), 440, 360))
            {
                CheckedListBox clb = new CheckedListBox();
                clb.Location = new Point(16, 16);
                clb.Size = new Size(392, 240);
                clb.CheckOnClick = true;
                for (int i = 0; i < filtered.Count; i++) clb.Items.Add(filtered[i], true);
                dlg.Controls.Add(clb);

                ModernButton btnOk = new ModernButton(_theme);
                btnOk.IsPrimary = true;
                btnOk.Text = Localizer.T("dlg.scan.add_selected");
                btnOk.Location = new Point(246, 274);
                btnOk.Size = new Size(162, 32);
                btnOk.Click += delegate { dlg.DialogResult = DialogResult.OK; dlg.Close(); };
                dlg.Controls.Add(btnOk);

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    bool changed = false;
                    for (int i = 0; i < clb.CheckedItems.Count; i++)
                    {
                        DiscoveredGame dg = clb.CheckedItems[i] as DiscoveredGame;
                        if (dg != null) changed = _settings.AddManualExclusion(dg.ExeName) || changed;
                    }
                    if (changed) { _exclusionsList.SetItems(_settings.ExcludedProcesses, _settings.IsAutoAdded); NotifySettingsChanged(); }
                }
            }
        }

        private void OnAddRunningClick(object sender, EventArgs e)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> procs = new List<string>();
            Process[] all = Process.GetProcesses();
            for (int i = 0; i < all.Length; i++)
            {
                try
                {
                    if ((uint)all[i].Id == _ownProcessId) continue;
                    string name = AppSettings.NormalizeProcessName(all[i].ProcessName);
                    if (name.Length > 0 && seen.Add(name) && !GameGuard.IsProcessExcluded(name, _settings.ExcludedProcesses)) procs.Add(name);
                }
                catch { }
                finally { all[i].Dispose(); }
            }
            procs.Sort(StringComparer.OrdinalIgnoreCase);

            using (Form dlg = CreateSimpleDialog(Localizer.T("dlg.running.title"), 380, 340))
            {
                ListBox lb = new ListBox();
                lb.Location = new Point(16, 16);
                lb.Size = new Size(332, 224);
                for (int i = 0; i < procs.Count; i++) lb.Items.Add(procs[i]);
                dlg.Controls.Add(lb);

                ModernButton btnAdd = new ModernButton(_theme);
                btnAdd.IsPrimary = true;
                btnAdd.Text = Localizer.T("dlg.add");
                btnAdd.Location = new Point(236, 256);
                btnAdd.Size = new Size(112, 32);
                btnAdd.Click += delegate { if (lb.SelectedItem != null) { dlg.DialogResult = DialogResult.OK; dlg.Close(); } };
                dlg.Controls.Add(btnAdd);

                if (dlg.ShowDialog(this) == DialogResult.OK && lb.SelectedItem != null)
                {
                    if (_settings.AddManualExclusion(lb.SelectedItem.ToString()))
                    {
                        _exclusionsList.SetItems(_settings.ExcludedProcesses, _settings.IsAutoAdded);
                        NotifySettingsChanged();
                    }
                }
            }
        }

        private void OnAddManualClick(object sender, EventArgs e)
        {
            using (Form dlg = CreateSimpleDialog(Localizer.T("dlg.manual.title"), 380, 170))
            {
                Label lbl = new Label();
                lbl.Text = Localizer.T("dlg.manual.hint");
                lbl.ForeColor = _theme.TextPrimary;
                lbl.AutoSize = true;
                lbl.Location = new Point(16, 16);
                dlg.Controls.Add(lbl);

                TextBox tb = new TextBox();
                tb.Location = new Point(16, 40);
                tb.Size = new Size(242, 24);
                dlg.Controls.Add(tb);

                ModernButton btnBrowse = new ModernButton(_theme);
                btnBrowse.Text = Localizer.T("dlg.manual.browse");
                btnBrowse.Location = new Point(266, 38);
                btnBrowse.Size = new Size(84, 28);
                btnBrowse.Click += delegate
                {
                    using (OpenFileDialog ofd = new OpenFileDialog())
                    {
                        ofd.Title = Localizer.T("dlg.manual.file_title");
                        ofd.Filter = Localizer.T("dlg.manual.file_filter");
                        if (ofd.ShowDialog(dlg) == DialogResult.OK) tb.Text = ofd.FileName;
                    }
                };
                dlg.Controls.Add(btnBrowse);

                ModernButton btnAdd = new ModernButton(_theme);
                btnAdd.IsPrimary = true;
                btnAdd.Text = Localizer.T("dlg.add");
                btnAdd.Location = new Point(238, 86);
                btnAdd.Size = new Size(112, 32);
                btnAdd.Click += delegate { dlg.DialogResult = DialogResult.OK; dlg.Close(); };
                dlg.Controls.Add(btnAdd);

                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(tb.Text))
                {
                    if (_settings.AddManualExclusion(tb.Text))
                    {
                        _exclusionsList.SetItems(_settings.ExcludedProcesses, _settings.IsAutoAdded);
                        NotifySettingsChanged();
                    }
                }
            }
        }

        private Form CreateSimpleDialog(string title, int w, int h)
        {
            Form dlg = new Form();
            dlg.Text = title;
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.ClientSize = new Size(w, h);
            dlg.BackColor = _theme.WindowBg;
            dlg.ForeColor = _theme.TextPrimary;
            dlg.Font = Font;
            ThemePalette.ApplyWindowChrome(dlg.Handle, _theme.IsDark);
            return dlg;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_headerTip != null) { _headerTip.Dispose(); _headerTip = null; }
                if (_profileMenu != null) { _profileMenu.Dispose(); _profileMenu = null; }
            }
            base.Dispose(disposing);
        }
    }
}
