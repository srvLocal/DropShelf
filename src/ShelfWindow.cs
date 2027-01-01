using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace DropShelf
{
    public sealed class ShelfWindow : Form
    {
        private const int ShelfWidth = 278;
        private const int HeaderHeight = 36;
        private const int StackBarHeight = 30;
        private const int ActionBarHeight = 40;
        private const int RowHeight = 44;
        private const int EmptyBodyHeight = 132;

        private ThemePalette _theme;
        private readonly AppSettings _settings;
        private readonly ShelfCollection _items = new ShelfCollection();
        private readonly Timer _emptyHideTimer;
        private readonly Timer _feedbackTimer;
        private readonly ToolTip _toolTip;
        private readonly Font _baseFont;

        private bool _isPinned;
        private bool _isDragOver;
        private bool _autoHideArmed;
        private bool _hoverPin;
        private bool _hoverClose;
        private bool _hoverStackBar;
        private int _hoverRowIndex = -1;
        private bool _hoverRowRemove;
        private int _scrollOffset;
        private Point _dragStartPoint;
        private bool _dragCandidate;
        private int _dragRowIndex = -1;
        private bool _dragAllCandidate;
        private string _feedbackMode; // "copied" or "zipped"

        private int _hoverActionIndex = -1; // 0 Copy, 1 ZIP, 2 Clear

        public event Action<ShelfWindow> ShelfClosed;

        public bool IsPinned { get { return _isPinned; } }
        public int ItemCount { get { return _items.Count; } }
        public ShelfCollection Collection { get { return _items; } }

        public ShelfWindow(ThemePalette theme, AppSettings settings, bool armAutoHide)
        {
            _theme = theme ?? ThemePalette.CreateCurrent();
            _settings = settings ?? new AppSettings();
            _autoHideArmed = armAutoHide;

            Text = "DropShelf";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = _settings.AlwaysOnTop;
            AllowDrop = true;
            DoubleBuffered = true;
            KeyPreview = true;
            BackColor = _theme.CardBg;
            ForeColor = _theme.TextPrimary;
            _baseFont = new Font("Segoe UI", 9.0F, FontStyle.Regular);
            Font = _baseFont;
            Size = new Size(ShelfWidth, HeaderHeight + EmptyBodyHeight);

            _toolTip = new ToolTip();

            _emptyHideTimer = new Timer();
            _emptyHideTimer.Interval = 2400;
            _emptyHideTimer.Tick += OnEmptyHideTick;

            _feedbackTimer = new Timer();
            _feedbackTimer.Interval = 1400;
            _feedbackTimer.Tick += delegate
            {
                _feedbackMode = null;
                _feedbackTimer.Stop();
                Invalidate();
            };

            DragEnter += OnShelfDragEnter;
            DragOver += OnShelfDragOver;
            DragLeave += OnShelfDragLeave;
            DragDrop += OnShelfDragDrop;

            if (_autoHideArmed && _settings.AutoHideEmptyShelf)
            {
                _emptyHideTimer.Start();
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ThemePalette.ApplyWindowChrome(Handle, _theme.IsDark, _theme.CardBorder);
        }

        public void ApplyTheme(ThemePalette next)
        {
            _theme = next;
            BackColor = _theme.CardBg;
            ForeColor = _theme.TextPrimary;
            if (IsHandleCreated)
            {
                ThemePalette.ApplyWindowChrome(Handle, _theme.IsDark, _theme.CardBorder);
            }
            Invalidate();
        }

        public void ApplySettings(AppSettings settings)
        {
            TopMost = settings.AlwaysOnTop;
            if (_items.Count == 0 && _autoHideArmed && settings.AutoHideEmptyShelf && !_isPinned && !_isDragOver)
            {
                if (!_emptyHideTimer.Enabled) _emptyHideTimer.Start();
            }
            else if (!settings.AutoHideEmptyShelf)
            {
                _emptyHideTimer.Stop();
            }
        }

        public void PositionNearPoint(int cursorX, int cursorY)
        {
            Screen scr = Screen.FromPoint(new Point(cursorX, cursorY));
            Rectangle wa = scr.WorkingArea;
            int x = cursorX - Width / 2;
            int y = cursorY - 24;
            if (x < wa.Left + 10) x = wa.Left + 10;
            if (x + Width > wa.Right - 10) x = wa.Right - Width - 10;
            if (y < wa.Top + 10) y = wa.Top + 10;
            if (y + Height > wa.Bottom - 10) y = wa.Bottom - Height - 10;
            Location = new Point(x, y);
        }

        public void PositionAtEdge(int cursorY, int edgeSide)
        {
            Screen scr = Screen.FromPoint(new Point(edgeSide < 0 ? 0 : Screen.PrimaryScreen.Bounds.Right - 1, cursorY));
            Rectangle wa = scr.WorkingArea;
            int x = edgeSide < 0 ? (wa.Left + 12) : (wa.Right - Width - 12);
            int y = cursorY - Height / 2;
            if (y < wa.Top + 12) y = wa.Top + 12;
            if (y + Height > wa.Bottom - 12) y = wa.Bottom - Height - 12;
            Location = new Point(x, y);
        }

        private void OnEmptyHideTick(object sender, EventArgs e)
        {
            _emptyHideTimer.Stop();
            if (_items.Count == 0 && !_isPinned && !_isDragOver && !ClientRectangle.Contains(PointToClient(Cursor.Position)))
            {
                Close();
            }
        }

        private void UpdateWindowHeight()
        {
            int targetH;
            if (_items.Count == 0)
            {
                targetH = HeaderHeight + EmptyBodyHeight;
                _scrollOffset = 0;
            }
            else
            {
                int visibleRows = Math.Min(5, _items.Count);
                int listH = visibleRows * RowHeight + 8;
                targetH = HeaderHeight + (_items.Count > 1 ? StackBarHeight : 0) + listH + ActionBarHeight;
            }

            if (Height != targetH)
            {
                Height = targetH;
                ClampScroll();
            }
            Invalidate();
        }

        private int ListTop
        {
            get { return HeaderHeight + (_items.Count > 1 ? StackBarHeight : 0); }
        }

        private int ListHeight
        {
            get { return Math.Max(0, Height - ListTop - (_items.Count > 0 ? ActionBarHeight : 0)); }
        }

        private int MaxScroll
        {
            get { return Math.Max(0, _items.Count * RowHeight + 8 - ListHeight); }
        }

        private void ClampScroll()
        {
            if (_scrollOffset < 0) _scrollOffset = 0;
            if (_scrollOffset > MaxScroll) _scrollOffset = MaxScroll;
        }

        private Rectangle GetPinRect() { return new Rectangle(Width - 56, 6, 24, 24); }
        private Rectangle GetCloseRect() { return new Rectangle(Width - 30, 6, 24, 24); }
        private Rectangle GetStackBarRect() { return new Rectangle(10, HeaderHeight, Width - 20, StackBarHeight - 4); }
        private Rectangle GetActionRect(int index)
        {
            int pad = 10;
            int gap = 6;
            int totalW = Width - pad * 2;
            int w = (totalW - gap * 2) / 3;
            int x = pad + index * (w + gap);
            if (index == 2) w = totalW - (w + gap) * 2;
            return new Rectangle(x, Height - ActionBarHeight + 7, w, 26);
        }

        private Rectangle GetRowRemoveRect(int rowY)
        {
            return new Rectangle(Width - 32, rowY + (RowHeight - 20) / 2, 20, 20);
        }

        private void OnShelfDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data != null && (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.UnicodeText) || e.Data.GetDataPresent(DataFormats.Bitmap)))
            {
                e.Effect = DragDropEffects.Copy;
                _isDragOver = true;
                _emptyHideTimer.Stop();
                Invalidate();
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void OnShelfDragOver(object sender, DragEventArgs e)
        {
            if (e.Data != null && (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.UnicodeText) || e.Data.GetDataPresent(DataFormats.Bitmap)))
            {
                e.Effect = DragDropEffects.Copy;
            }
        }

        private void OnShelfDragLeave(object sender, EventArgs e)
        {
            _isDragOver = false;
            Invalidate();
        }

        private void OnShelfDragDrop(object sender, DragEventArgs e)
        {
            _isDragOver = false;
            _autoHideArmed = false;
            _emptyHideTimer.Stop();

            if (e.Data == null)
            {
                Invalidate();
                return;
            }

            try
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (files != null && files.Length > 0)
                    {
                        _items.AddFilePaths(files, true);
                    }
                }
                else if (e.Data.GetDataPresent(DataFormats.Bitmap))
                {
                    Image img = e.Data.GetData(DataFormats.Bitmap) as Image;
                    if (img != null)
                    {
                        _items.AddImageClip(img, ShelfStorage.GetTempDirectory(), true);
                    }
                }
                else if (e.Data.GetDataPresent(DataFormats.UnicodeText))
                {
                    string text = e.Data.GetData(DataFormats.UnicodeText) as string;
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        _items.AddTextSnippet(text, ShelfStorage.GetTempDirectory(), true);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError("OnShelfDragDrop", ex);
            }

            UpdateWindowHeight();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.V)
            {
                PasteFromClipboard();
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.C && _items.Count > 0)
            {
                CopyAllItemsToClipboard();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape && !_isPinned)
            {
                Close();
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        private void PasteFromClipboard()
        {
            try
            {
                _autoHideArmed = false;
                _emptyHideTimer.Stop();
                if (Clipboard.ContainsFileDropList())
                {
                    StringCollection sc = Clipboard.GetFileDropList();
                    List<string> list = new List<string>();
                    foreach (string s in sc) list.Add(s);
                    _items.AddFilePaths(list, true);
                }
                else if (Clipboard.ContainsImage())
                {
                    using (Image img = Clipboard.GetImage())
                    {
                        if (img != null) _items.AddImageClip(img, ShelfStorage.GetTempDirectory(), true);
                    }
                }
                else if (Clipboard.ContainsText())
                {
                    string txt = Clipboard.GetText();
                    if (!string.IsNullOrWhiteSpace(txt)) _items.AddTextSnippet(txt, ShelfStorage.GetTempDirectory(), true);
                }
                UpdateWindowHeight();
            }
            catch (Exception ex)
            {
                AppLogger.LogError("PasteFromClipboard", ex);
            }
        }

        private void CopyAllItemsToClipboard()
        {
            List<string> paths = _items.GetExistingFilePaths();
            if (paths.Count == 0) return;
            try
            {
                if (_items.Count == 1 && _items.Items[0].Kind == ShelfItemKind.TextSnippet && !string.IsNullOrEmpty(_items.Items[0].TextContent))
                {
                    Clipboard.SetText(_items.Items[0].TextContent);
                }
                else
                {
                    StringCollection sc = new StringCollection();
                    for (int i = 0; i < paths.Count; i++) sc.Add(paths[i]);
                    Clipboard.SetFileDropList(sc);
                }
                _feedbackMode = "copied";
                _feedbackTimer.Stop();
                _feedbackTimer.Start();
                Invalidate();
            }
            catch (Exception ex)
            {
                AppLogger.LogError("CopyAllItemsToClipboard", ex);
            }
        }

        private void CreateZipFromItems()
        {
            try
            {
                string zipPath = ShelfStorage.CreateZipArchive(_items.Items, ShelfStorage.GetTempDirectory());
                if (string.IsNullOrEmpty(zipPath))
                {
                    MessageBox.Show(this, Localizer.T("shelf.zip_empty"), "DropShelf", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                _items.Clear();
                _items.AddFilePaths(new string[] { zipPath }, true);
                _feedbackMode = "zipped";
                _feedbackTimer.Stop();
                _feedbackTimer.Start();
                UpdateWindowHeight();
            }
            catch (Exception ex)
            {
                AppLogger.LogError("CreateZipFromItems", ex);
                MessageBox.Show(this, Localizer.F("shelf.zip_error", ex.Message), "DropShelf", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (_items.Count > 0 && MaxScroll > 0)
            {
                _scrollOffset = Math.Max(0, Math.Min(MaxScroll, _scrollOffset + (e.Delta > 0 ? -RowHeight : RowHeight)));
                Invalidate();
            }
            base.OnMouseWheel(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            _emptyHideTimer.Stop();
            bool hPin = GetPinRect().Contains(e.Location);
            bool hClose = GetCloseRect().Contains(e.Location);
            bool hStack = (_items.Count > 1) && GetStackBarRect().Contains(e.Location);
            int hAct = -1;
            int hRow = -1;
            bool hRem = false;

            if (_items.Count > 0)
            {
                for (int i = 0; i < 3; i++)
                {
                    if (GetActionRect(i).Contains(e.Location)) { hAct = i; break; }
                }

                if (e.Y >= ListTop && e.Y < ListTop + ListHeight)
                {
                    int idx = (e.Y - ListTop - 4 + _scrollOffset) / RowHeight;
                    if (idx >= 0 && idx < _items.Count)
                    {
                        hRow = idx;
                        int rowY = ListTop + 4 + idx * RowHeight - _scrollOffset;
                        hRem = GetRowRemoveRect(rowY).Contains(e.Location);
                    }
                }
            }

            if (_dragCandidate && e.Button == MouseButtons.Left)
            {
                int dx = Math.Abs(e.X - _dragStartPoint.X);
                int dy = Math.Abs(e.Y - _dragStartPoint.Y);
                if (dx > 5 || dy > 5)
                {
                    _dragCandidate = false;
                    StartDragOut(_dragAllCandidate, _dragRowIndex);
                    return;
                }
            }

            if (hPin != _hoverPin || hClose != _hoverClose || hStack != _hoverStackBar || hAct != _hoverActionIndex || hRow != _hoverRowIndex || hRem != _hoverRowRemove)
            {
                _hoverPin = hPin;
                _hoverClose = hClose;
                _hoverStackBar = hStack;
                _hoverActionIndex = hAct;
                _hoverRowIndex = hRow;
                _hoverRowRemove = hRem;

                if (hPin) _toolTip.SetToolTip(this, Localizer.T("shelf.pin_tooltip"));
                else if (hClose) _toolTip.SetToolTip(this, Localizer.T("shelf.close_tooltip"));
                else _toolTip.SetToolTip(this, string.Empty);

                Cursor = (hPin || hClose || hStack || hAct >= 0 || hRem) ? Cursors.Hand : ((hRow >= 0) ? Cursors.SizeAll : Cursors.Default);
                Invalidate();
            }

            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverPin = false;
            _hoverClose = false;
            _hoverStackBar = false;
            _hoverActionIndex = -1;
            _hoverRowIndex = -1;
            _hoverRowRemove = false;
            Cursor = Cursors.Default;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                base.OnMouseDown(e);
                return;
            }

            _dragCandidate = false;
            _dragAllCandidate = false;
            _dragRowIndex = -1;

            if (GetPinRect().Contains(e.Location))
            {
                _isPinned = !_isPinned;
                if (_isPinned) _emptyHideTimer.Stop();
                Invalidate();
                return;
            }

            if (GetCloseRect().Contains(e.Location))
            {
                Close();
                return;
            }

            if (_items.Count > 1 && GetStackBarRect().Contains(e.Location))
            {
                _dragStartPoint = e.Location;
                _dragCandidate = true;
                _dragAllCandidate = true;
                return;
            }

            if (_items.Count > 0)
            {
                for (int i = 0; i < 3; i++)
                {
                    if (GetActionRect(i).Contains(e.Location))
                    {
                        if (i == 0) CopyAllItemsToClipboard();
                        else if (i == 1) CreateZipFromItems();
                        else if (i == 2)
                        {
                            _items.Clear();
                            UpdateWindowHeight();
                        }
                        return;
                    }
                }

                if (e.Y >= ListTop && e.Y < ListTop + ListHeight)
                {
                    int idx = (e.Y - ListTop - 4 + _scrollOffset) / RowHeight;
                    if (idx >= 0 && idx < _items.Count)
                    {
                        int rowY = ListTop + 4 + idx * RowHeight - _scrollOffset;
                        if (GetRowRemoveRect(rowY).Contains(e.Location))
                        {
                            _items.RemoveById(_items.Items[idx].Id);
                            UpdateWindowHeight();
                            return;
                        }
                        _dragStartPoint = e.Location;
                        _dragCandidate = true;
                        _dragRowIndex = idx;
                        return;
                    }
                }
            }

            if (e.Y < HeaderHeight)
            {
                NativeMethods.ReleaseCapture();
                NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, new IntPtr(NativeMethods.HTCAPTION), IntPtr.Zero);
            }

            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _dragCandidate = false;
            base.OnMouseUp(e);
        }

        private void StartDragOut(bool allItems, int singleIndex)
        {
            List<string> paths = new List<string>();
            string textFallback = null;

            if (allItems)
            {
                paths = _items.GetExistingFilePaths();
                if (_items.Count == 1 && _items.Items[0].Kind == ShelfItemKind.TextSnippet)
                {
                    textFallback = _items.Items[0].TextContent;
                }
            }
            else if (singleIndex >= 0 && singleIndex < _items.Count)
            {
                ShelfItem item = _items.Items[singleIndex];
                if (!string.IsNullOrEmpty(item.FilePath) && (File.Exists(item.FilePath) || Directory.Exists(item.FilePath)))
                {
                    paths.Add(item.FilePath);
                }
                if (item.Kind == ShelfItemKind.TextSnippet) textFallback = item.TextContent;
            }

            if (paths.Count == 0 && string.IsNullOrEmpty(textFallback)) return;

            DataObject data = new DataObject();
            if (paths.Count > 0)
            {
                StringCollection sc = new StringCollection();
                for (int i = 0; i < paths.Count; i++) sc.Add(paths[i]);
                data.SetFileDropList(sc);
            }
            if (!string.IsNullOrEmpty(textFallback))
            {
                data.SetText(textFallback, TextDataFormat.UnicodeText);
            }

            try
            {
                DragDropEffects result = DoDragDrop(data, DragDropEffects.Copy | DragDropEffects.Move);
                if (result != DragDropEffects.None && _settings.AutoCloseAfterDragOut && !_isPinned)
                {
                    if (allItems || _items.Count <= 1)
                    {
                        Close();
                    }
                    else if (singleIndex >= 0 && singleIndex < _items.Count)
                    {
                        _items.RemoveById(_items.Items[singleIndex].Id);
                        UpdateWindowHeight();
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogError("StartDragOut", ex);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Main background + subtle top specular edge
            using (SolidBrush bg = new SolidBrush(_theme.CardBg)) g.FillRectangle(bg, ClientRectangle);
            if (_theme.IsDark)
            {
                using (Pen sheen = new Pen(_theme.CardTopSheen, 1.0f)) g.DrawLine(sheen, 8, 1, Width - 8, 1);
            }

            // Header bar
            AppIconRenderer.DrawAppBadge(g, new Rectangle(10, 7, 22, 22), _theme);
            string headerTitle = _items.Count == 0
                ? "DropShelf"
                : Localizer.FormatItemCount(_items.Count) + (_items.TotalSizeBytes > 0 ? " · " + ShelfCollection.FormatByteSize(_items.TotalSizeBytes, Localizer.ActiveLanguage == "ru") : string.Empty);

            using (Font hf = new Font("Segoe UI", 8.8F, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, headerTitle, hf, new Rectangle(38, 0, Width - 98, HeaderHeight), _theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

            // Pin button
            Rectangle pinR = GetPinRect();
            if (_isPinned || _hoverPin)
            {
                using (GraphicsPath pp = ThemePalette.CreateRoundedRectPath(pinR.X, pinR.Y, pinR.Width, pinR.Height, 6.0f))
                using (SolidBrush pb = new SolidBrush(_isPinned ? _theme.AccentSoft : _theme.SurfaceHover)) g.FillPath(pb, pp);
            }
            Color pinColor = _isPinned ? (_theme.IsDark ? Color.FromArgb(147, 197, 253) : _theme.Accent) : (_hoverPin ? _theme.TextPrimary : _theme.TextMuted);
            using (Pen pp = new Pen(pinColor, 1.25f))
            {
                float pcx = pinR.X + pinR.Width / 2.0f;
                float pcy = pinR.Y + pinR.Height / 2.0f;
                g.DrawLine(pp, pcx - 3.0f, pcy - 4.0f, pcx + 3.0f, pcy - 4.0f);
                g.DrawLine(pp, pcx - 2.0f, pcy - 4.0f, pcx - 2.5f, pcy + 0.5f);
                g.DrawLine(pp, pcx + 2.0f, pcy - 4.0f, pcx + 2.5f, pcy + 0.5f);
                g.DrawLine(pp, pcx - 4.4f, pcy + 0.5f, pcx + 4.4f, pcy + 0.5f);
                g.DrawLine(pp, pcx, pcy + 0.5f, pcx, pcy + 5.0f);
            }

            // Close button
            Rectangle clR = GetCloseRect();
            if (_hoverClose)
            {
                using (GraphicsPath cp = ThemePalette.CreateRoundedRectPath(clR.X, clR.Y, clR.Width, clR.Height, 6.0f))
                using (SolidBrush cb = new SolidBrush(_theme.DangerSoft)) g.FillPath(cb, cp);
            }
            using (Pen xp = new Pen(_hoverClose ? _theme.DangerText : _theme.TextMuted, 1.4f))
            {
                xp.StartCap = LineCap.Round;
                xp.EndCap = LineCap.Round;
                float xcx = clR.X + clR.Width / 2.0f;
                float xcy = clR.Y + clR.Height / 2.0f;
                g.DrawLine(xp, xcx - 3.6f, xcy - 3.6f, xcx + 3.6f, xcy + 3.6f);
                g.DrawLine(xp, xcx + 3.6f, xcy - 3.6f, xcx - 3.6f, xcy + 3.6f);
            }

            if (_items.Count == 0)
            {
                // Empty dashed drop zone
                RectangleF dz = new RectangleF(12.0f, HeaderHeight + 4.0f, Width - 24.0f, EmptyBodyHeight - 16.0f);
                using (GraphicsPath dp = ThemePalette.CreateRoundedRectPath(dz.X, dz.Y, dz.Width, dz.Height, 10.0f))
                {
                    Color fill = _isDragOver ? _theme.AccentSoft : _theme.PreviewBg;
                    using (SolidBrush df = new SolidBrush(fill)) g.FillPath(df, dp);
                    using (Pen dpen = new Pen(_isDragOver ? _theme.Accent : _theme.ToggleOffBorder, _isDragOver ? 1.8f : 1.2f))
                    {
                        dpen.DashStyle = DashStyle.Dash;
                        dpen.DashPattern = new float[] { 4.0f, 3.0f };
                        g.DrawPath(dpen, dp);
                    }
                }

                float dcx = dz.X + dz.Width / 2.0f;
                float dcy = dz.Y + dz.Height / 2.0f - 16.0f;
                AppIconRenderer.DrawShelfGlyph(g, dcx, dcy, 30.0f, _isDragOver ? _theme.Accent : _theme.TextSecondary, _theme.Accent);

                using (Font tf = new Font("Segoe UI", 9.0F, FontStyle.Bold))
                {
                    TextRenderer.DrawText(g, Localizer.T(_isDragOver ? "shelf.drop_release" : "shelf.drop_here"), tf, new Rectangle((int)dz.X + 8, (int)dcy + 20, (int)dz.Width - 16, 20), _isDragOver ? (_theme.IsDark ? Color.FromArgb(147, 197, 253) : _theme.Accent) : _theme.TextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                if (!_isDragOver)
                {
                    using (Font sf = new Font("Segoe UI", 7.8F, FontStyle.Regular))
                    {
                        TextRenderer.DrawText(g, Localizer.T("shelf.drop_hint"), sf, new Rectangle((int)dz.X + 8, (int)dcy + 39, (int)dz.Width - 16, 18), _theme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    }
                }
            }
            else
            {
                using (Pen div = new Pen(_theme.Divider, 1.0f)) g.DrawLine(div, 10, HeaderHeight - 1, Width - 10, HeaderHeight - 1);

                // Drag-all stack strip when 2+ items
                if (_items.Count > 1)
                {
                    Rectangle sr = GetStackBarRect();
                    using (GraphicsPath sp = ThemePalette.CreateRoundedRectPath(sr.X, sr.Y + 3, sr.Width, sr.Height - 3, 6.0f))
                    {
                        using (SolidBrush sb = new SolidBrush(_hoverStackBar ? Color.FromArgb(_theme.IsDark ? 50 : 32, _theme.Accent) : _theme.AccentSoft)) g.FillPath(sb, sp);
                        using (Pen spen = new Pen(Color.FromArgb(_hoverStackBar ? 120 : 72, _theme.Accent), 1.0f)) g.DrawPath(spen, sp);
                    }
                    using (Font sf = new Font("Segoe UI", 8.0F, FontStyle.Bold))
                    {
                        TextRenderer.DrawText(g, Localizer.F("shelf.drag_all", _items.Count), sf, new Rectangle(sr.X, sr.Y + 3, sr.Width, sr.Height - 3), _theme.IsDark ? Color.FromArgb(147, 197, 253) : _theme.AccentPressed, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    }
                }

                // Item list
                GraphicsState clip = g.Save();
                g.SetClip(new Rectangle(0, ListTop, Width, ListHeight));
                for (int i = 0; i < _items.Count; i++)
                {
                    int rowY = ListTop + 4 + i * RowHeight - _scrollOffset;
                    if (rowY + RowHeight < ListTop || rowY > ListTop + ListHeight) continue;

                    ShelfItem item = _items.Items[i];
                    bool hov = (i == _hoverRowIndex);
                    if (hov)
                    {
                        using (GraphicsPath rp = ThemePalette.CreateRoundedRectPath(8, rowY + 2, Width - 16, RowHeight - 4, 7.0f))
                        using (SolidBrush hb = new SolidBrush(_theme.SurfaceHover)) g.FillPath(hb, rp);
                    }

                    Rectangle thumbRect = new Rectangle(14, rowY + 6, 32, 32);
                    if (item.Thumbnail != null)
                    {
                        g.DrawImage(item.Thumbnail, thumbRect);
                    }
                    else
                    {
                        using (GraphicsPath tp = ThemePalette.CreateRoundedRectPath(thumbRect.X, thumbRect.Y, 32, 32, 6.0f))
                        using (SolidBrush tb = new SolidBrush(_theme.SurfaceSubtle)) g.FillPath(tb, tp);
                        AppIconRenderer.DrawShelfGlyph(g, thumbRect.X + 16, thumbRect.Y + 16, 16, _theme.TextSecondary, _theme.Accent);
                    }

                    int textRight = hov ? (Width - 36) : (Width - 14);
                    int textW = Math.Max(20, textRight - 54);
                    using (Font nf = new Font("Segoe UI", 8.6F, FontStyle.Regular))
                    {
                        TextRenderer.DrawText(g, item.DisplayName, nf, new Rectangle(54, rowY + 5, textW, 18), _theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    }

                    string meta;
                    if (item.Kind == ShelfItemKind.Folder) meta = Localizer.T("shelf.folder");
                    else if (item.Kind == ShelfItemKind.TextSnippet) meta = Localizer.T("shelf.text_note") + " · " + ShelfCollection.FormatByteSize(item.SizeBytes, Localizer.ActiveLanguage == "ru");
                    else if (item.Kind == ShelfItemKind.ImageClip) meta = Localizer.T("shelf.image_clip") + " · " + ShelfCollection.FormatByteSize(item.SizeBytes, Localizer.ActiveLanguage == "ru");
                    else meta = item.ExtensionLabel + " · " + ShelfCollection.FormatByteSize(item.SizeBytes, Localizer.ActiveLanguage == "ru");

                    using (Font mf = new Font("Segoe UI", 7.6F, FontStyle.Regular))
                    {
                        TextRenderer.DrawText(g, meta, mf, new Rectangle(54, rowY + 23, textW, 15), _theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    }

                    if (hov)
                    {
                        Rectangle rr = GetRowRemoveRect(rowY);
                        if (_hoverRowRemove)
                        {
                            using (GraphicsPath xp = ThemePalette.CreateRoundedRectPath(rr.X, rr.Y, rr.Width, rr.Height, 5.0f))
                            using (SolidBrush xb = new SolidBrush(_theme.DangerSoft)) g.FillPath(xb, xp);
                        }
                        using (Pen xpen = new Pen(_hoverRowRemove ? _theme.DangerText : _theme.TextSecondary, 1.4f))
                        {
                            float rcx = rr.X + rr.Width / 2.0f;
                            float rcy = rr.Y + rr.Height / 2.0f;
                            g.DrawLine(xpen, rcx - 3.2f, rcy - 3.2f, rcx + 3.2f, rcy + 3.2f);
                            g.DrawLine(xpen, rcx + 3.2f, rcy - 3.2f, rcx - 3.2f, rcy + 3.2f);
                        }
                    }
                }
                g.Restore(clip);

                // Drag-over overlay tint when adding more files to a populated shelf
                if (_isDragOver)
                {
                    using (GraphicsPath ov = ThemePalette.CreateRoundedRectPath(4, HeaderHeight, Width - 8, Height - HeaderHeight - 4, 8.0f))
                    using (Pen op = new Pen(_theme.Accent, 2.0f)) g.DrawPath(op, ov);
                }

                // Bottom action bar
                using (Pen div2 = new Pen(_theme.Divider, 1.0f)) g.DrawLine(div2, 10, Height - ActionBarHeight, Width - 10, Height - ActionBarHeight);

                string[] labels = new string[]
                {
                    _feedbackMode == "copied" ? Localizer.T("shelf.copied") : Localizer.T("shelf.copy"),
                    _feedbackMode == "zipped" ? Localizer.T("shelf.zipped") : Localizer.T("shelf.zip"),
                    Localizer.T("shelf.clear")
                };

                using (Font af = new Font("Segoe UI", 8.0F, FontStyle.Bold))
                {
                    for (int i = 0; i < 3; i++)
                    {
                        Rectangle ar = GetActionRect(i);
                        bool hov = (i == _hoverActionIndex);
                        bool isClear = (i == 2);
                        Color abg = isClear && hov ? _theme.DangerSoft : (hov ? _theme.SurfaceHover : _theme.SurfaceSubtle);
                        Color aborder = isClear && hov ? Color.FromArgb(120, _theme.DangerText) : _theme.CardBorder;
                        Color afg = isClear && hov ? _theme.DangerText : ((i == 0 && _feedbackMode == "copied") || (i == 1 && _feedbackMode == "zipped") ? _theme.Success : _theme.TextPrimary);

                        using (GraphicsPath ap = ThemePalette.CreateRoundedRectPath(ar.X, ar.Y, ar.Width, ar.Height, 6.0f))
                        {
                            using (SolidBrush afill = new SolidBrush(abg)) g.FillPath(afill, ap);
                            using (Pen apen = new Pen(aborder, 1.0f)) g.DrawPath(apen, ap);
                        }
                        TextRenderer.DrawText(g, labels[i], af, ar, afg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                    }
                }
            }

            // Outer frame stroke for crisp separation over any wallpaper
            using (Pen border = new Pen(_theme.CardBorder, 1.0f)) g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _emptyHideTimer.Stop();
            _emptyHideTimer.Dispose();
            _feedbackTimer.Stop();
            _feedbackTimer.Dispose();
            _toolTip.Dispose();
            _items.Dispose();
            if (ShelfClosed != null) ShelfClosed(this);
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && _baseFont != null)
            {
                _baseFont.Dispose();
            }
        }
    }
}
