using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DropShelf
{
    public sealed class RoundedCardPanel : Panel
    {
        private readonly ThemePalette _theme;
        private int _cornerRadius = 10;

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = value; Invalidate(); }
        }

        public RoundedCardPanel(ThemePalette theme)
        {
            _theme = theme;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = theme.CardBg;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color parentBg = Parent != null ? Parent.BackColor : _theme.WindowBg;
            using (SolidBrush outer = new SolidBrush(parentBg))
            {
                e.Graphics.FillRectangle(outer, ClientRectangle);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = ThemePalette.CreateRoundedRectPath(rect.X, rect.Y, rect.Width, rect.Height, _cornerRadius))
            {
                using (SolidBrush fill = new SolidBrush(_theme.CardBg))
                {
                    g.FillPath(fill, path);
                }

                if (_theme.IsDark)
                {
                    GraphicsState clip = g.Save();
                    g.SetClip(path);
                    using (Pen sheen = new Pen(_theme.CardTopSheen, 1.0f))
                    {
                        g.DrawLine(sheen, _cornerRadius, 1.5f, Width - _cornerRadius, 1.5f);
                    }
                    g.Restore(clip);
                }

                using (Pen border = new Pen(_theme.CardBorder, 1.0f))
                {
                    g.DrawPath(border, path);
                }
            }

            if (!_theme.IsDark && Height > 4)
            {
                using (Pen drop = new Pen(Color.FromArgb(14, 15, 23, 42), 1.0f))
                {
                    g.DrawLine(drop, _cornerRadius, Height - 0.5f, Width - _cornerRadius, Height - 0.5f);
                }
            }

            base.OnPaint(e);
        }
    }

    public sealed class ToggleSwitch : Control
    {
        private const int AnimDurationMs = 115;

        private readonly ThemePalette _theme;
        private readonly Timer _animTimer;
        private bool _checked;
        private bool _hovered;
        private bool _pressed;
        private float _progress;
        private float _animStart;
        private float _animTarget;
        private long _animStartMs;

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    StartAnimation(_checked ? 1.0f : 0.0f);
                    EventHandler handler = CheckedChanged;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }
        }

        public void SetCheckedSilently(bool value)
        {
            _checked = value;
            _progress = value ? 1.0f : 0.0f;
            _animTarget = _progress;
            _animTimer.Stop();
            Invalidate();
            if (Parent != null) Parent.Invalidate();
        }

        public ToggleSwitch(ThemePalette theme)
        {
            _theme = theme;
            _animTimer = new Timer();
            _animTimer.Interval = 15;
            _animTimer.Tick += OnAnimTick;

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor |
                     ControlStyles.Selectable, true);
            Size = new Size(44, 24);
            Cursor = Cursors.Hand;
            BackColor = theme.CardBg;
        }

        private void StartAnimation(float target)
        {
            _animStart = _progress;
            _animTarget = target;
            _animStartMs = Environment.TickCount;
            if (!_animTimer.Enabled) _animTimer.Start();
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            int elapsed = unchecked(Environment.TickCount - (int)_animStartMs);
            if (elapsed < 0) elapsed = 0;

            float t = Math.Min(1.0f, elapsed / (float)AnimDurationMs);
            float eased = 1.0f - (1.0f - t) * (1.0f - t) * (1.0f - t);
            _progress = _animStart + (_animTarget - _animStart) * eased;

            if (t >= 1.0f)
            {
                _progress = _animTarget;
                _animTimer.Stop();
            }
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _animTimer.Stop();
                _animTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Focus(); Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _pressed)
            {
                _pressed = false;
                if (ClientRectangle.Contains(e.Location)) Checked = !Checked;
                else Invalidate();
            }
            base.OnMouseUp(e);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { Checked = !Checked; e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : _theme.CardBg;
            using (SolidBrush bg = new SolidBrush(parentBg)) g.FillRectangle(bg, ClientRectangle);

            float pad = 1.0f;
            float w = Width - pad * 2.0f - 0.5f;
            float h = Height - pad * 2.0f - 0.5f;
            using (GraphicsPath track = ThemePalette.CreateRoundedRectPath(pad, pad, w, h, h / 2.0f))
            {
                Color offColor = _hovered ? _theme.SurfaceHover : _theme.ToggleOffBg;
                Color onColor = _pressed ? _theme.AccentPressed : (_hovered ? _theme.AccentHover : _theme.Accent);
                using (SolidBrush fill = new SolidBrush(LerpColor(offColor, onColor, _progress))) g.FillPath(fill, track);
                if (_progress < 0.99f)
                {
                    int alpha = (int)Math.Round((1.0f - _progress) * 255.0f);
                    using (Pen border = new Pen(Color.FromArgb(alpha, _theme.ToggleOffBorder), 1.2f)) g.DrawPath(border, track);
                }
            }

            float knobSize = _pressed ? h - 6.0f : h - 8.0f;
            float knobY = pad + (h - knobSize) / 2.0f;
            float knobX = (pad + 4.0f) + ((pad + w - knobSize - 4.0f) - (pad + 4.0f)) * _progress;

            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(_theme.IsDark ? 72 : 42, 0, 0, 0)))
            {
                g.FillEllipse(shadow, knobX + 0.5f, knobY + 1.0f, knobSize, knobSize);
            }
            Color offKnob = _theme.IsDark ? _theme.TextSecondary : Color.FromArgb(90, 94, 108);
            using (SolidBrush knob = new SolidBrush(LerpColor(offKnob, Color.White, _progress)))
            {
                g.FillEllipse(knob, knobX, knobY, knobSize, knobSize);
            }
        }

        private static Color LerpColor(Color a, Color b, float t)
        {
            if (t <= 0.0f) return a;
            if (t >= 1.0f) return b;
            return Color.FromArgb(
                255,
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }
    }

    public sealed class ModernSlider : Control
    {
        private readonly ThemePalette _theme;
        private int _minimum = 1;
        private int _maximum = 10;
        private int _value = 5;
        private bool _dragging;
        private bool _hovered;

        public event EventHandler ValueChanged;

        public int Minimum
        {
            get { return _minimum; }
            set { _minimum = value; if (_maximum < _minimum) _maximum = _minimum; if (_value < _minimum) _value = _minimum; Invalidate(); }
        }

        public int Maximum
        {
            get { return _maximum; }
            set { _maximum = value; if (_minimum > _maximum) _minimum = _maximum; if (_value > _maximum) _value = _maximum; Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = Math.Max(_minimum, Math.Min(_maximum, value));
                if (_value != clamped)
                {
                    _value = clamped;
                    Invalidate();
                    EventHandler handler = ValueChanged;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }
        }

        public ModernSlider(ThemePalette theme)
        {
            _theme = theme;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            Size = new Size(200, 24);
            Cursor = Cursors.Hand;
            BackColor = theme.CardBg;
        }

        private void SetValueFromMouse(int x)
        {
            double frac = Math.Max(0.0, Math.Min(1.0, (x - 10.0) / Math.Max(1.0, Width - 20.0)));
            Value = _minimum + (int)Math.Round(frac * (_maximum - _minimum));
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _dragging = true; Focus(); SetValueFromMouse(e.X); } base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (_dragging) SetValueFromMouse(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { if (_dragging) { _dragging = false; Invalidate(); } base.OnMouseUp(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) { Value = _value - 1; e.Handled = true; }
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) { Value = _value + 1; e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : _theme.CardBg;
            using (SolidBrush bg = new SolidBrush(parentBg)) g.FillRectangle(bg, ClientRectangle);

            float thumbPad = 10.0f;
            float trackW = Math.Max(1.0f, Width - thumbPad * 2.0f);
            float trackH = 4.5f;
            float cy = Height / 2.0f;
            float trackY = cy - trackH / 2.0f;
            double frac = (_value - _minimum) / (double)Math.Max(1, _maximum - _minimum);
            float thumbX = thumbPad + (float)(trackW * frac);

            using (GraphicsPath baseTrack = ThemePalette.CreateRoundedRectPath(thumbPad, trackY, trackW, trackH, trackH / 2.0f))
            using (SolidBrush brush = new SolidBrush(_theme.IsDark ? Color.FromArgb(72, 74, 86) : Color.FromArgb(204, 208, 220)))
            {
                g.FillPath(brush, baseTrack);
            }

            float filledW = Math.Max(0.0f, thumbX - thumbPad);
            if (filledW > 1.0f)
            {
                using (GraphicsPath fillTrack = ThemePalette.CreateRoundedRectPath(thumbPad, trackY, filledW, trackH, trackH / 2.0f))
                using (LinearGradientBrush grad = new LinearGradientBrush(new RectangleF(thumbPad, trackY, Math.Max(1.0f, filledW), trackH), _theme.AccentPressed, _theme.AccentHover, LinearGradientMode.Horizontal))
                {
                    g.FillPath(grad, fillTrack);
                }
            }

            if (_hovered || _dragging)
            {
                using (SolidBrush halo = new SolidBrush(Color.FromArgb(_dragging ? 65 : 42, _theme.Accent)))
                {
                    g.FillEllipse(halo, thumbX - 11.5f, cy - 11.5f, 23.0f, 23.0f);
                }
            }

            float outerR = (_hovered || _dragging) ? 8.4f : 7.8f;
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(_theme.IsDark ? 90 : 48, 0, 0, 0)))
            {
                g.FillEllipse(sh, thumbX - outerR + 0.5f, cy - outerR + 1.0f, outerR * 2.0f, outerR * 2.0f);
            }
            using (SolidBrush outer = new SolidBrush(Color.White))
            {
                g.FillEllipse(outer, thumbX - outerR, cy - outerR, outerR * 2.0f, outerR * 2.0f);
            }
            using (Pen rim = new Pen(Color.FromArgb(_theme.IsDark ? 55 : 185, 160, 168, 188), 1.0f))
            {
                g.DrawEllipse(rim, thumbX - outerR, cy - outerR, outerR * 2.0f, outerR * 2.0f);
            }
            float innerR = _dragging ? 3.5f : (_hovered ? 4.6f : 4.2f);
            using (SolidBrush inner = new SolidBrush(_theme.Accent))
            {
                g.FillEllipse(inner, thumbX - innerR, cy - innerR, innerR * 2.0f, innerR * 2.0f);
            }
        }
    }

    public sealed class ModernButton : Control
    {
        private readonly ThemePalette _theme;
        private bool _isPrimary;
        private bool _isDanger;
        private bool _hovered;
        private bool _pressed;

        public bool IsPrimary { get { return _isPrimary; } set { _isPrimary = value; Invalidate(); } }
        public bool IsDanger { get { return _isDanger; } set { _isDanger = value; Invalidate(); } }

        public ModernButton(ThemePalette theme)
        {
            _theme = theme;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            Size = new Size(110, 32);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 9.0F, FontStyle.Regular);
        }

        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left && Enabled) { _pressed = true; Focus(); Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _pressed)
            {
                _pressed = false;
                Invalidate();
                if (Enabled && ClientRectangle.Contains(e.Location)) OnClick(EventArgs.Empty);
            }
            base.OnMouseUp(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if ((e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) && Enabled) { OnClick(EventArgs.Empty); e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : _theme.WindowBg;
            using (SolidBrush outer = new SolidBrush(parentBg)) g.FillRectangle(outer, ClientRectangle);

            Color fg;
            using (GraphicsPath path = ThemePalette.CreateRoundedRectPath(0.5f, 0.5f, Width - 1.5f, Height - 1.5f, 7.0f))
            {
                if (!Enabled)
                {
                    using (SolidBrush f = new SolidBrush(_theme.SurfaceSubtle)) g.FillPath(f, path);
                    using (Pen p = new Pen(_theme.CardBorder, 1.0f)) g.DrawPath(p, path);
                    fg = _theme.TextMuted;
                }
                else if (_isPrimary)
                {
                    Color top = _pressed ? _theme.AccentPressed : _theme.AccentHover;
                    Color bot = _pressed ? _theme.AccentPressed : (_hovered ? _theme.Accent : _theme.AccentPressed);
                    using (LinearGradientBrush grad = new LinearGradientBrush(new RectangleF(0, 0, Width, Math.Max(1, Height)), top, bot, LinearGradientMode.Vertical))
                    {
                        g.FillPath(grad, path);
                    }
                    GraphicsState clip = g.Save();
                    g.SetClip(path);
                    using (Pen sheen = new Pen(Color.FromArgb(_pressed ? 18 : 60, 255, 255, 255), 1.0f))
                    {
                        g.DrawLine(sheen, 6.0f, 1.5f, Width - 6.0f, 1.5f);
                    }
                    g.Restore(clip);
                    using (Pen border = new Pen(Color.FromArgb(95, _theme.AccentPressed), 1.0f)) g.DrawPath(border, path);
                    fg = _theme.AccentText;
                }
                else
                {
                    Color bg = _isDanger
                        ? (_hovered || _pressed ? _theme.DangerSoft : _theme.SurfaceSubtle)
                        : (_pressed ? _theme.SurfacePressed : (_hovered ? _theme.SurfaceHover : _theme.SurfaceSubtle));
                    Color border = _isDanger && (_hovered || _pressed) ? Color.FromArgb(120, _theme.DangerText) : _theme.CardBorder;
                    fg = _isDanger ? (_hovered || _pressed ? _theme.DangerText : _theme.TextSecondary) : _theme.TextPrimary;
                    using (SolidBrush f = new SolidBrush(bg)) g.FillPath(f, path);
                    using (Pen p = new Pen(border, 1.0f)) g.DrawPath(p, path);
                }
            }

            TextRenderer.DrawText(g, Text, Font, ClientRectangle, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    public sealed class ShelfPreviewBanner : Control
    {
        private readonly ThemePalette _theme;
        private readonly Timer _animTimer;
        private readonly Stopwatch _clock;
        private string _title = string.Empty;
        private string _subtitle = string.Empty;
        private string _actionHint = "Open";
        private bool _hovered;
        private double _pulseT = 1.0;

        public event Action ActionClicked;

        public string ActionHintText { get { return _actionHint; } set { _actionHint = value ?? "Open"; Invalidate(); } }

        public ShelfPreviewBanner(ThemePalette theme)
        {
            _theme = theme;
            _clock = Stopwatch.StartNew();
            _animTimer = new Timer();
            _animTimer.Interval = 16;
            _animTimer.Tick += delegate
            {
                _pulseT += 0.04;
                if (_pulseT >= 1.0)
                {
                    _pulseT = 1.0;
                    _animTimer.Stop();
                }
                Invalidate();
            };

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(524, 68);
            BackColor = theme.CardBg;
            Cursor = Cursors.Hand;
        }

        public void SetContent(string title, string subtitle, string actionHint)
        {
            _title = title ?? string.Empty;
            _subtitle = subtitle ?? string.Empty;
            _actionHint = actionHint ?? "Open";
            Invalidate();
        }

        public void TriggerPulse()
        {
            _pulseT = 0.0;
            if (Visible && !_animTimer.Enabled) _animTimer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _animTimer.Stop();
                _animTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                TriggerPulse();
                Action handler = ActionClicked;
                if (handler != null) handler();
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : _theme.CardBg;
            using (SolidBrush outer = new SolidBrush(parentBg)) g.FillRectangle(outer, ClientRectangle);

            using (GraphicsPath bp = ThemePalette.CreateRoundedRectPath(0.5f, 0.5f, Width - 1.5f, Height - 1.5f, 9.0f))
            {
                using (SolidBrush bf = new SolidBrush(_theme.SurfaceSubtle)) g.FillPath(bf, bp);
                using (Pen bpen = new Pen(_theme.CardBorder, 1.0f)) g.DrawPath(bpen, bp);
            }

            float stageSize = Height - 14.0f;
            RectangleF stage = new RectangleF(8.0f, 7.0f, stageSize, stageSize);
            using (GraphicsPath sp = ThemePalette.CreateRoundedRectPath(stage.X, stage.Y, stage.Width, stage.Height, 7.0f))
            {
                using (SolidBrush sf = new SolidBrush(_theme.PreviewBg)) g.FillPath(sf, sp);
                float cx = stage.Left + stage.Width / 2.0f;
                float cy = stage.Top + stage.Height / 2.0f;
                float glowR = stage.Width * 0.58f;
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddEllipse(cx - glowR, cy - glowR, glowR * 2.0f, glowR * 2.0f);
                    using (PathGradientBrush pgb = new PathGradientBrush(gp))
                    {
                        pgb.CenterPoint = new PointF(cx, cy);
                        pgb.CenterColor = Color.FromArgb(_theme.IsDark ? 42 : 28, _theme.Accent);
                        pgb.SurroundColors = new Color[] { Color.FromArgb(0, _theme.Accent) };
                        g.FillPath(pgb, gp);
                    }
                }

                // Miniature floating shelf card icon inside preview stage
                float pulseOffset = _pulseT < 1.0 ? (float)(Math.Sin(_pulseT * Math.PI) * -3.0) : 0.0f;
                AppIconRenderer.DrawShelfGlyph(g, cx, cy + pulseOffset, 24.0f, _theme.TextPrimary, _theme.Accent);

                using (Pen spen = new Pen(_hovered ? Color.FromArgb(120, _theme.Accent) : _theme.CardBorder, 1.0f))
                {
                    g.DrawPath(spen, sp);
                }
            }

            float pillW = 74.0f;
            float pillH = 24.0f;
            float pillX = Width - pillW - 12.0f;
            float pillY = (Height - pillH) / 2.0f;
            RectangleF pillRect = new RectangleF(pillX, pillY, pillW, pillH);

            int textX = (int)stage.Right + 13;
            int textW = Math.Max(10, (int)pillX - textX - 10);
            int midY = Height / 2;

            using (Font tf = new Font("Segoe UI", 9.2F, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, _title, tf, new Rectangle(textX, midY - 19, textW, 20), _theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            using (Font sf = new Font("Segoe UI", 8.1F, FontStyle.Regular))
            {
                TextRenderer.DrawText(g, _subtitle, sf, new Rectangle(textX, midY + 1, textW, 18), _theme.TextSecondary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

            using (GraphicsPath pp = ThemePalette.CreateRoundedRectPath(pillRect.X, pillRect.Y, pillRect.Width, pillRect.Height, 12.0f))
            {
                Color pBg = _hovered ? Color.FromArgb(_theme.IsDark ? 50 : 32, _theme.Accent) : (_theme.IsDark ? Color.FromArgb(40, 40, 50) : Color.White);
                Color pBorder = _hovered ? Color.FromArgb(_theme.IsDark ? 120 : 95, _theme.Accent) : _theme.CardBorder;
                using (SolidBrush pf = new SolidBrush(pBg)) g.FillPath(pf, pp);
                using (Pen ppen = new Pen(pBorder, 1.0f)) g.DrawPath(ppen, pp);
            }
            Color pFg = _hovered ? (_theme.IsDark ? Color.FromArgb(147, 197, 253) : _theme.Accent) : _theme.TextSecondary;
            using (Font hf = new Font("Segoe UI", 7.8F, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, _actionHint, hf, Rectangle.Round(pillRect), pFg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }
    }

    public sealed class ValuePillBadge : Control
    {
        private readonly ThemePalette _theme;

        public ValuePillBadge(ThemePalette theme)
        {
            _theme = theme;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(100, 22);
            BackColor = theme.CardBg;
            Font = new Font("Segoe UI", 8.1F, FontStyle.Regular);
        }

        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : _theme.CardBg;
            using (SolidBrush bg = new SolidBrush(parentBg)) g.FillRectangle(bg, ClientRectangle);

            string text = Text ?? string.Empty;
            Size ts = TextRenderer.MeasureText(g, text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            float pillW = Math.Min(Width - 1.0f, Math.Max(42.0f, ts.Width + 16.0f));
            float pillH = Math.Max(18.0f, Height - 1.5f);
            float pillX = Width - pillW - 0.5f;
            float pillY = (Height - pillH) / 2.0f;

            using (GraphicsPath path = ThemePalette.CreateRoundedRectPath(pillX, pillY, pillW, pillH, 6.0f))
            {
                using (SolidBrush fill = new SolidBrush(_theme.SurfaceSubtle)) g.FillPath(fill, path);
                using (Pen pen = new Pen(_theme.CardBorder, 1.0f)) g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, text, Font, new Rectangle((int)Math.Round(pillX), 0, (int)Math.Round(pillW), Height), _theme.TextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }

    public enum GhostLinkIcon { None, Updates, Profile }

    public sealed class GhostLinkButton : Control
    {
        private readonly ThemePalette _theme;
        private readonly GhostLinkIcon _icon;
        private bool _hovered;
        private bool _isMuted;

        public bool IsMuted { get { return _isMuted; } set { _isMuted = value; Cursor = value ? Cursors.Default : Cursors.Hand; Invalidate(); } }

        public GhostLinkButton(ThemePalette theme, GhostLinkIcon icon)
        {
            _theme = theme;
            _icon = icon;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(92, 24);
            BackColor = theme.WindowBg;
            Font = new Font("Segoe UI", 8.1F, FontStyle.Regular);
            Cursor = Cursors.Hand;
        }

        public void FitToText()
        {
            Size ts = TextRenderer.MeasureText(Text ?? string.Empty, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            Width = Math.Max(48, ts.Width + (_icon != GhostLinkIcon.None ? 16 : 0) + 16);
            Invalidate();
        }

        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : _theme.WindowBg;
            using (SolidBrush bg = new SolidBrush(parentBg)) g.FillRectangle(bg, ClientRectangle);

            if (_hovered && !_isMuted)
            {
                using (GraphicsPath path = ThemePalette.CreateRoundedRectPath(0.5f, 0.5f, Width - 1.5f, Height - 1.5f, 6.0f))
                {
                    using (SolidBrush fill = new SolidBrush(_theme.SurfaceSubtle)) g.FillPath(fill, path);
                    using (Pen pen = new Pen(_theme.CardBorder, 1.0f)) g.DrawPath(pen, path);
                }
            }

            Color fg = _isMuted ? _theme.TextMuted : (_hovered ? _theme.TextPrimary : _theme.TextSecondary);
            int textX = 7;
            if (_icon != GhostLinkIcon.None)
            {
                float cx = 12.5f;
                float cy = Height / 2.0f;
                using (Pen p = new Pen(fg, 1.25f))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    if (_icon == GhostLinkIcon.Updates)
                    {
                        g.DrawArc(p, cx - 4.0f, cy - 4.0f, 8.0f, 8.0f, 35, 285);
                        g.DrawLines(p, new PointF[] { new PointF(cx + 1.5f, cy - 4.2f), new PointF(cx + 3.8f, cy - 2.2f), new PointF(cx + 1.2f, cy - 1.8f) });
                    }
                    else
                    {
                        g.DrawLine(p, cx - 4.0f, cy - 2.2f, cx + 4.0f, cy - 2.2f);
                        g.DrawLine(p, cx - 4.0f, cy + 2.2f, cx + 4.0f, cy + 2.2f);
                        using (SolidBrush b = new SolidBrush(fg))
                        {
                            g.FillEllipse(b, cx - 2.2f, cy - 3.8f, 3.2f, 3.2f);
                            g.FillEllipse(b, cx + 0.2f, cy + 0.6f, 3.2f, 3.2f);
                        }
                    }
                }
                textX = 22;
            }
            TextRenderer.DrawText(g, Text ?? string.Empty, Font, new Rectangle(textX, 0, Math.Max(10, Width - textX - 4), Height), fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }

    public sealed class StatusPillButton : Control
    {
        private readonly ThemePalette _theme;
        private bool _active = true;
        private bool _hovered;

        public bool Active { get { return _active; } set { if (_active != value) { _active = value; Invalidate(); } } }

        public StatusPillButton(ThemePalette theme)
        {
            _theme = theme;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Size = new Size(104, 30);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 8.6F, FontStyle.Bold);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : _theme.WindowBg;
            using (SolidBrush outer = new SolidBrush(parentBg)) g.FillRectangle(outer, ClientRectangle);

            Color bg = _active
                ? (_theme.IsDark ? (_hovered ? Color.FromArgb(28, 54, 40) : Color.FromArgb(20, 40, 30)) : (_hovered ? Color.FromArgb(220, 250, 232) : _theme.SuccessSoft))
                : (_theme.IsDark && _hovered ? Color.FromArgb(60, 46, 24) : _theme.WarningSoft);
            Color dotColor = _active ? _theme.Success : _theme.Warning;
            Color border = Color.FromArgb(_theme.IsDark ? 80 : 95, dotColor);
            Color textColor = _active
                ? (_theme.IsDark ? Color.FromArgb(187, 247, 208) : Color.FromArgb(21, 128, 61))
                : (_theme.IsDark ? Color.FromArgb(253, 230, 138) : Color.FromArgb(180, 83, 9));

            using (GraphicsPath path = ThemePalette.CreateRoundedRectPath(0.5f, 0.5f, Width - 1.5f, Height - 1.5f, 7.0f))
            {
                using (SolidBrush fill = new SolidBrush(bg)) g.FillPath(fill, path);
                using (Pen pen = new Pen(border, 1.0f)) g.DrawPath(pen, path);
            }

            float dx = 12.0f;
            float dy = (Height - 7.0f) / 2.0f;
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(72, dotColor))) g.FillEllipse(halo, dx - 3.0f, dy - 3.0f, 13.0f, 13.0f);
            using (SolidBrush dot = new SolidBrush(dotColor)) g.FillEllipse(dot, dx, dy, 7.0f, 7.0f);

            string text = _active ? Localizer.T("status.active") : Localizer.T("status.paused");
            TextRenderer.DrawText(g, text, Font, new Rectangle(24, 0, Width - 28, Height), textColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    public sealed class LanguagePillButton : Control
    {
        private readonly ThemePalette _theme;
        private string _languageSetting = "Auto";
        private bool _hovered;

        public string LanguageSetting { get { return _languageSetting; } set { _languageSetting = Localizer.NormalizeLanguageSetting(value); Invalidate(); } }

        public LanguagePillButton(ThemePalette theme)
        {
            _theme = theme;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Size = new Size(74, 30);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
        }

        public string NextSetting()
        {
            if (_languageSetting == "Auto") return "ru";
            if (_languageSetting == "ru") return "en";
            return "Auto";
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : _theme.WindowBg;
            using (SolidBrush outer = new SolidBrush(parentBg)) g.FillRectangle(outer, ClientRectangle);

            using (GraphicsPath path = ThemePalette.CreateRoundedRectPath(0.5f, 0.5f, Width - 1.5f, Height - 1.5f, 7.0f))
            {
                using (SolidBrush fill = new SolidBrush(_hovered ? _theme.SurfaceHover : _theme.SurfaceSubtle)) g.FillPath(fill, path);
                using (Pen pen = new Pen(_hovered ? _theme.ToggleOffBorder : _theme.CardBorder, 1.0f)) g.DrawPath(pen, path);
            }

            Color ic = _hovered ? _theme.TextPrimary : _theme.TextSecondary;
            float gx = 10.0f;
            float gy = (Height - 12.0f) / 2.0f;
            using (Pen gp = new Pen(ic, 1.1f))
            {
                g.DrawEllipse(gp, gx, gy, 12.0f, 12.0f);
                g.DrawEllipse(gp, gx + 3.2f, gy, 5.6f, 12.0f);
                g.DrawLine(gp, gx + 0.6f, gy + 6.0f, gx + 11.4f, gy + 6.0f);
            }

            string label = _languageSetting == "Auto" ? Localizer.T("lang.auto") : (_languageSetting == "ru" ? Localizer.T("lang.ru") : Localizer.T("lang.en"));
            TextRenderer.DrawText(g, label, Font, new Rectangle(24, 0, Width - 28, Height), ic, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    public sealed class ThemePillButton : Control
    {
        private readonly ThemePalette _theme;
        private string _themeMode = "Auto";
        private bool _hovered;

        public string ThemeMode { get { return _themeMode; } set { _themeMode = ThemePalette.NormalizeThemeMode(value); Invalidate(); } }

        public ThemePillButton(ThemePalette theme)
        {
            _theme = theme;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Size = new Size(34, 30);
            Cursor = Cursors.Hand;
        }

        public string NextSetting()
        {
            if (_themeMode == "Auto") return "Dark";
            if (_themeMode == "Dark") return "Light";
            return "Auto";
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : _theme.WindowBg;
            using (SolidBrush outer = new SolidBrush(parentBg)) g.FillRectangle(outer, ClientRectangle);

            using (GraphicsPath path = ThemePalette.CreateRoundedRectPath(0.5f, 0.5f, Width - 1.5f, Height - 1.5f, 7.0f))
            {
                using (SolidBrush fill = new SolidBrush(_hovered ? _theme.SurfaceHover : _theme.SurfaceSubtle)) g.FillPath(fill, path);
                using (Pen pen = new Pen(_hovered ? _theme.ToggleOffBorder : _theme.CardBorder, 1.0f)) g.DrawPath(pen, path);
            }

            Color ic = _hovered ? _theme.TextPrimary : _theme.TextSecondary;
            float cx = Width / 2.0f;
            float cy = Height / 2.0f;
            using (Pen p = new Pen(ic, 1.25f))
            using (SolidBrush b = new SolidBrush(ic))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                if (_themeMode == "Dark")
                {
                    using (GraphicsPath moon = new GraphicsPath())
                    {
                        moon.AddArc(cx - 5.5f, cy - 5.5f, 11.0f, 11.0f, 55, 250);
                        moon.AddArc(cx - 2.0f, cy - 6.0f, 9.0f, 9.5f, 250, -185);
                        moon.CloseFigure();
                        g.FillPath(b, moon);
                    }
                }
                else if (_themeMode == "Light")
                {
                    g.DrawEllipse(p, cx - 3.2f, cy - 3.2f, 6.4f, 6.4f);
                    for (int i = 0; i < 8; i++)
                    {
                        double angle = i * (Math.PI / 4.0);
                        g.DrawLine(p, cx + (float)(Math.Cos(angle) * 5.0), cy + (float)(Math.Sin(angle) * 5.0), cx + (float)(Math.Cos(angle) * 6.8), cy + (float)(Math.Sin(angle) * 6.8));
                    }
                }
                else
                {
                    g.DrawEllipse(p, cx - 5.5f, cy - 5.5f, 11.0f, 11.0f);
                    g.FillPie(b, cx - 5.5f, cy - 5.5f, 11.0f, 11.0f, 90, 180);
                }
            }
        }
    }

    public sealed class SegmentedControl : Control
    {
        private const int AnimDurationMs = 115;

        private readonly ThemePalette _theme;
        private readonly Timer _animTimer;
        private string[] _keys = new string[0];
        private string[] _labels = new string[0];
        private string[] _iconKeys = new string[0];
        private int _selectedIndex;
        private int _hoverIndex = -1;
        private float _slideProgress;
        private float _animStart;
        private float _animTarget;
        private int _animStartTick;

        public event EventHandler SelectedKeyChanged;

        public string SelectedKey { get { return (_selectedIndex >= 0 && _selectedIndex < _keys.Length) ? _keys[_selectedIndex] : string.Empty; } }

        public SegmentedControl(ThemePalette theme)
        {
            _theme = theme;
            _animTimer = new Timer();
            _animTimer.Interval = 15;
            _animTimer.Tick += delegate
            {
                int elapsed = Math.Max(0, unchecked(Environment.TickCount - _animStartTick));
                float t = Math.Min(1.0f, elapsed / (float)AnimDurationMs);
                float eased = 1.0f - (1.0f - t) * (1.0f - t) * (1.0f - t);
                _slideProgress = _animStart + (_animTarget - _animStart) * eased;
                if (t >= 1.0f) { _slideProgress = _animTarget; _animTimer.Stop(); }
                Invalidate();
            };

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(310, 30);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 8.2F, FontStyle.Regular);
            BackColor = theme.CardBg;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _animTimer.Stop(); _animTimer.Dispose(); }
            base.Dispose(disposing);
        }

        public void SetOptions(string[] keys, string[] labels, string[] iconKeys)
        {
            _keys = keys ?? new string[0];
            _labels = labels ?? new string[0];
            _iconKeys = iconKeys ?? new string[0];
            if (_selectedIndex >= _keys.Length) { _selectedIndex = 0; _slideProgress = 0.0f; }
            Invalidate();
        }

        public void SetSelectedKeySilently(string key)
        {
            for (int i = 0; i < _keys.Length; i++)
            {
                if (string.Equals(_keys[i], key, StringComparison.OrdinalIgnoreCase))
                {
                    _selectedIndex = i;
                    _slideProgress = i;
                    _animTarget = i;
                    _animTimer.Stop();
                    Invalidate();
                    return;
                }
            }
        }

        private int HitTestIndex(int x)
        {
            if (_keys.Length == 0 || Width <= 0) return -1;
            int idx = (int)((x / (double)Width) * _keys.Length);
            return Math.Max(0, Math.Min(_keys.Length - 1, idx));
        }

        protected override void OnMouseMove(MouseEventArgs e) { int idx = HitTestIndex(e.X); if (idx != _hoverIndex) { _hoverIndex = idx; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { if (_hoverIndex != -1) { _hoverIndex = -1; Invalidate(); } base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                int idx = HitTestIndex(e.X);
                if (idx >= 0 && idx != _selectedIndex)
                {
                    _selectedIndex = idx;
                    _animStart = _slideProgress;
                    _animTarget = idx;
                    _animStartTick = Environment.TickCount;
                    if (!_animTimer.Enabled) _animTimer.Start();
                    EventHandler handler = SelectedKeyChanged;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : _theme.CardBg;
            using (SolidBrush outer = new SolidBrush(parentBg)) g.FillRectangle(outer, ClientRectangle);

            using (GraphicsPath track = ThemePalette.CreateRoundedRectPath(0.5f, 0.5f, Width - 1.5f, Height - 1.5f, 7.0f))
            {
                using (SolidBrush tf = new SolidBrush(_theme.PreviewBg)) g.FillPath(tf, track);
                if (_keys.Length > 0)
                {
                    float segW = (Width - 6.0f) / _keys.Length;
                    if (_hoverIndex >= 0 && _hoverIndex != _selectedIndex)
                    {
                        RectangleF hr = new RectangleF(3.0f + _hoverIndex * segW, 3.0f, segW, Height - 6.0f);
                        using (GraphicsPath hp = ThemePalette.CreateRoundedRectPath(hr.X, hr.Y, hr.Width, hr.Height, 5.0f))
                        using (SolidBrush hb = new SolidBrush(_theme.SurfaceHover)) g.FillPath(hb, hp);
                    }

                    RectangleF ar = new RectangleF(3.0f + _slideProgress * segW, 3.0f, segW, Height - 6.0f);
                    using (GraphicsPath ap = ThemePalette.CreateRoundedRectPath(ar.X, ar.Y, ar.Width, ar.Height, 5.5f))
                    {
                        if (_theme.IsDark)
                        {
                            using (LinearGradientBrush grad = new LinearGradientBrush(ar, Color.FromArgb(52, 52, 64), Color.FromArgb(40, 40, 50), LinearGradientMode.Vertical)) g.FillPath(grad, ap);
                            using (Pen apPen = new Pen(Color.FromArgb(72, 72, 88), 1.0f)) g.DrawPath(apPen, ap);
                        }
                        else
                        {
                            using (SolidBrush ab = new SolidBrush(Color.White)) g.FillPath(ab, ap);
                            using (Pen apPen = new Pen(Color.FromArgb(214, 216, 226), 1.0f)) g.DrawPath(apPen, ap);
                        }
                    }

                    float indW = Math.Min(28.0f, Math.Max(14.0f, ar.Width * 0.22f));
                    using (GraphicsPath ip = ThemePalette.CreateRoundedRectPath(ar.X + (ar.Width - indW) / 2.0f, ar.Bottom - 3.2f, indW, 2.5f, 1.25f))
                    using (SolidBrush ib = new SolidBrush(_theme.Accent)) g.FillPath(ib, ip);

                    for (int i = 0; i < _keys.Length; i++)
                    {
                        RectangleF sr = new RectangleF(3.0f + i * segW, 3.0f, segW, Height - 6.0f);
                        bool isSel = (i == _selectedIndex);
                        string text = i < _labels.Length ? _labels[i] : _keys[i];
                        string iconKey = i < _iconKeys.Length ? _iconKeys[i] : null;
                        Color fg = isSel ? _theme.TextPrimary : _theme.TextSecondary;
                        Color ic = isSel ? (_theme.IsDark ? Color.FromArgb(147, 197, 253) : _theme.Accent) : _theme.TextSecondary;

                        using (Font f = new Font(Font.FontFamily, Font.Size, isSel ? FontStyle.Bold : FontStyle.Regular))
                        {
                            if (!string.IsNullOrEmpty(iconKey))
                            {
                                Size ts = TextRenderer.MeasureText(g, text, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                                float sx = sr.X + (sr.Width - (13 + 6 + ts.Width)) / 2.0f;
                                DrawTabIcon(g, sx + 6.5f, sr.Y + sr.Height / 2.0f - 0.5f, iconKey, ic);
                                TextRenderer.DrawText(g, text, f, new Rectangle((int)Math.Round(sx + 19), (int)Math.Round(sr.Y - 0.5f), ts.Width + 4, (int)Math.Round(sr.Height)), fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                            }
                            else
                            {
                                TextRenderer.DrawText(g, text, f, Rectangle.Round(sr), fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                            }
                        }
                    }
                }
                using (Pen bp = new Pen(_theme.CardBorder, 1.0f)) g.DrawPath(bp, track);
            }
        }

        private static void DrawTabIcon(Graphics g, float cx, float cy, string key, Color color)
        {
            using (Pen p = new Pen(color, 1.25f))
            using (SolidBrush b = new SolidBrush(color))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                if (key == "general")
                {
                    g.DrawLine(p, cx - 5.2f, cy - 2.6f, cx + 5.2f, cy - 2.6f);
                    g.DrawLine(p, cx - 5.2f, cy + 2.6f, cx + 5.2f, cy + 2.6f);
                    g.FillEllipse(b, cx - 2.8f, cy - 4.4f, 3.6f, 3.6f);
                    g.FillEllipse(b, cx + 0.4f, cy + 0.8f, 3.6f, 3.6f);
                }
                else if (key == "shelf")
                {
                    AppIconRenderer.DrawShelfGlyph(g, cx, cy, 11.5f, color, color);
                }
                else if (key == "games")
                {
                    g.DrawPolygon(p, new PointF[] {
                        new PointF(cx, cy - 5.2f), new PointF(cx + 4.4f, cy - 3.4f), new PointF(cx + 3.8f, cy + 1.0f),
                        new PointF(cx, cy + 5.2f), new PointF(cx - 3.8f, cy + 1.0f), new PointF(cx - 4.4f, cy - 3.4f)
                    });
                }
            }
        }
    }

    public sealed class UpdateBannerControl : Control
    {
        private readonly ThemePalette _theme;
        private string _message = string.Empty;
        private string _buttonText = "Download";
        private bool _hoverDownload;
        private bool _hoverClose;

        public event Action DownloadClicked;
        public event Action DismissClicked;

        public UpdateBannerControl(ThemePalette theme)
        {
            _theme = theme;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(560, 44);
            BackColor = theme.WindowBg;
            Font = new Font("Segoe UI", 8.9F, FontStyle.Bold);
        }

        public void SetContent(string message, string buttonText) { _message = message ?? string.Empty; _buttonText = buttonText ?? string.Empty; Invalidate(); }
        private RectangleF GetCloseRect() { return new RectangleF(Width - 30.0f, (Height - 24.0f) / 2.0f, 24.0f, 24.0f); }
        private RectangleF GetDownloadRect() { return new RectangleF(Width - 128.0f, (Height - 26.0f) / 2.0f, 92.0f, 26.0f); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool hDl = GetDownloadRect().Contains(e.Location);
            bool hCl = GetCloseRect().Contains(e.Location);
            if (hDl != _hoverDownload || hCl != _hoverClose) { _hoverDownload = hDl; _hoverClose = hCl; Cursor = (hDl || hCl) ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { _hoverDownload = false; _hoverClose = false; Cursor = Cursors.Default; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (GetDownloadRect().Contains(e.Location) && DownloadClicked != null) DownloadClicked();
                else if (GetCloseRect().Contains(e.Location) && DismissClicked != null) DismissClicked();
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath bp = ThemePalette.CreateRoundedRectPath(0.5f, 0.5f, Width - 1.5f, Height - 1.5f, 9.0f))
            {
                using (SolidBrush f = new SolidBrush(_theme.AccentSoft)) g.FillPath(f, bp);
                using (Pen p = new Pen(Color.FromArgb(95, _theme.Accent), 1.0f)) g.DrawPath(p, bp);
            }
            using (SolidBrush dot = new SolidBrush(_theme.Accent)) g.FillEllipse(dot, 13.0f, (Height - 7.0f) / 2.0f, 7.0f, 7.0f);

            RectangleF dlRect = GetDownloadRect();
            TextRenderer.DrawText(g, _message, Font, new Rectangle(28, 0, Math.Max(10, (int)dlRect.Left - 36), Height), _theme.IsDark ? Color.White : _theme.AccentPressed, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            using (GraphicsPath btn = ThemePalette.CreateRoundedRectPath(dlRect.X, dlRect.Y, dlRect.Width, dlRect.Height, 6.0f))
            using (SolidBrush fill = new SolidBrush(_hoverDownload ? _theme.AccentHover : _theme.Accent)) g.FillPath(fill, btn);
            using (Font bf = new Font("Segoe UI", 8.4F, FontStyle.Bold)) TextRenderer.DrawText(g, _buttonText, bf, Rectangle.Round(dlRect), _theme.AccentText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            RectangleF clRect = GetCloseRect();
            if (_hoverClose)
            {
                using (GraphicsPath cp = ThemePalette.CreateRoundedRectPath(clRect.X, clRect.Y, clRect.Width, clRect.Height, 5.0f))
                using (SolidBrush cf = new SolidBrush(Color.FromArgb(55, _theme.TextPrimary))) g.FillPath(cf, cp);
            }
            using (Pen xp = new Pen(_hoverClose ? _theme.TextPrimary : _theme.TextSecondary, 1.5f))
            {
                float cx = clRect.Left + clRect.Width / 2.0f;
                float cy = clRect.Top + clRect.Height / 2.0f;
                g.DrawLine(xp, cx - 3.5f, cy - 3.5f, cx + 3.5f, cy + 3.5f);
                g.DrawLine(xp, cx + 3.5f, cy - 3.5f, cx - 3.5f, cy + 3.5f);
            }
        }
    }

    public sealed class ExclusionsListControl : Control
    {
        private const int RowHeight = 30;
        private const int PadX = 6;
        private const int PadY = 4;

        private sealed class RowEntry { public string Name; public bool IsAuto; }

        private readonly ThemePalette _theme;
        private readonly List<RowEntry> _items = new List<RowEntry>();
        private int _scrollOffset;
        private int _hoverIndex = -1;
        private bool _hoverRemove;

        public event Action<string> RemoveRequested;
        public string EmptyText { get; set; }
        public string AutoBadgeText { get; set; }

        public ExclusionsListControl(ThemePalette theme)
        {
            _theme = theme;
            EmptyText = string.Empty;
            AutoBadgeText = "auto";
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = theme.CardBg;
            Font = new Font("Segoe UI", 8.8F, FontStyle.Regular);
        }

        public void SetItems(IList<string> items, Func<string, bool> isAutoPredicate)
        {
            _items.Clear();
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    RowEntry e = new RowEntry();
                    e.Name = items[i];
                    e.IsAuto = isAutoPredicate != null && isAutoPredicate(items[i]);
                    _items.Add(e);
                }
            }
            _scrollOffset = Math.Max(0, Math.Min(_scrollOffset, MaxScroll));
            _hoverIndex = -1;
            _hoverRemove = false;
            Invalidate();
        }

        private int ViewportHeight { get { return Math.Max(1, Height - PadY * 2); } }
        private int MaxScroll { get { return Math.Max(0, _items.Count * RowHeight - ViewportHeight); } }
        private int GetRowRight() { return Width - PadX - (MaxScroll > 0 ? 9 : 0); }
        private RectangleF GetRemoveRect(int rowY, int rowRight) { return new RectangleF(rowRight - 24.0f, rowY + (RowHeight - 20.0f) / 2.0f, 20.0f, 20.0f); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int newH = -1;
            bool newR = false;
            if (e.X >= PadX && e.X <= GetRowRight() && e.Y >= PadY && e.Y <= Height - PadY)
            {
                int idx = (e.Y - PadY + _scrollOffset) / RowHeight;
                if (idx >= 0 && idx < _items.Count)
                {
                    newH = idx;
                    newR = GetRemoveRect(PadY + idx * RowHeight - _scrollOffset, GetRowRight()).Contains(e.Location);
                }
            }
            if (newH != _hoverIndex || newR != _hoverRemove) { _hoverIndex = newH; _hoverRemove = newR; Cursor = newR ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { _hoverIndex = -1; _hoverRemove = false; Cursor = Cursors.Default; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _hoverIndex >= 0 && _hoverIndex < _items.Count && _hoverRemove && RemoveRequested != null)
            {
                RemoveRequested(_items[_hoverIndex].Name);
            }
            base.OnMouseClick(e);
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (MaxScroll > 0)
            {
                _scrollOffset = Math.Max(0, Math.Min(MaxScroll, _scrollOffset + (e.Delta > 0 ? -RowHeight : RowHeight)));
                Invalidate();
            }
            base.OnMouseWheel(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : _theme.CardBg;
            using (SolidBrush outer = new SolidBrush(parentBg)) g.FillRectangle(outer, ClientRectangle);

            using (GraphicsPath bp = ThemePalette.CreateRoundedRectPath(0.5f, 0.5f, Width - 1.5f, Height - 1.5f, 7.0f))
            {
                using (SolidBrush bg = new SolidBrush(_theme.PreviewBg)) g.FillPath(bg, bp);
                if (_items.Count == 0)
                {
                    using (Font hf = new Font("Segoe UI", 8.2F, FontStyle.Regular))
                    {
                        TextRenderer.DrawText(g, EmptyText, hf, ClientRectangle, _theme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                    }
                }
                else
                {
                    GraphicsState clip = g.Save();
                    g.SetClip(new Rectangle(PadX, PadY, Width - PadX * 2, Height - PadY * 2));
                    int rowRight = GetRowRight();
                    using (Font badgeFont = new Font("Segoe UI", 7.2F, FontStyle.Regular))
                    {
                        for (int i = 0; i < _items.Count; i++)
                        {
                            int rowY = PadY + i * RowHeight - _scrollOffset;
                            if (rowY + RowHeight < PadY || rowY > Height - PadY) continue;
                            RowEntry entry = _items[i];
                            bool hov = (i == _hoverIndex);
                            if (hov)
                            {
                                using (GraphicsPath rp = ThemePalette.CreateRoundedRectPath(PadX, rowY + 1, rowRight - PadX, RowHeight - 2, 5.0f))
                                using (SolidBrush hb = new SolidBrush(_theme.SurfaceHover)) g.FillPath(hb, rp);
                            }

                            float ix = PadX + 6.0f;
                            float iy = rowY + (RowHeight - 18.0f) / 2.0f;
                            using (GraphicsPath ip = ThemePalette.CreateRoundedRectPath(ix, iy, 18.0f, 18.0f, 5.0f))
                            {
                                using (SolidBrush ib = new SolidBrush(entry.IsAuto ? _theme.AccentSoft : _theme.SurfaceSubtle)) g.FillPath(ib, ip);
                                using (Pen ipen = new Pen(entry.IsAuto ? Color.FromArgb(65, _theme.Accent) : _theme.CardBorder, 1.0f)) g.DrawPath(ipen, ip);
                            }

                            int textRight = rowRight - 28;
                            if (entry.IsAuto)
                            {
                                int bx = (hov ? rowRight - 28 : rowRight - 6) - 38;
                                int by = rowY + (RowHeight - 16) / 2;
                                textRight = bx - 6;
                                using (GraphicsPath ap = ThemePalette.CreateRoundedRectPath(bx, by, 38, 16, 8.0f))
                                {
                                    using (SolidBrush ab = new SolidBrush(_theme.AccentSoft)) g.FillPath(ab, ap);
                                    using (Pen apen = new Pen(Color.FromArgb(65, _theme.Accent), 1.0f)) g.DrawPath(apen, ap);
                                }
                                TextRenderer.DrawText(g, AutoBadgeText, badgeFont, new Rectangle(bx, by, 38, 16), _theme.IsDark ? Color.FromArgb(147, 197, 253) : _theme.AccentPressed, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                            }

                            TextRenderer.DrawText(g, entry.Name, Font, new Rectangle(PadX + 30, rowY, Math.Max(20, textRight - (PadX + 30)), RowHeight), _theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                            if (hov)
                            {
                                RectangleF xr = GetRemoveRect(rowY, rowRight);
                                if (_hoverRemove)
                                {
                                    using (GraphicsPath xp = ThemePalette.CreateRoundedRectPath(xr.X, xr.Y, xr.Width, xr.Height, 5.0f))
                                    using (SolidBrush xb = new SolidBrush(_theme.DangerSoft)) g.FillPath(xb, xp);
                                }
                                using (Pen xpen = new Pen(_hoverRemove ? _theme.DangerText : _theme.TextSecondary, 1.5f))
                                {
                                    float cx = xr.Left + xr.Width / 2.0f;
                                    float cy = xr.Top + xr.Height / 2.0f;
                                    g.DrawLine(xpen, cx - 3.5f, cy - 3.5f, cx + 3.5f, cy + 3.5f);
                                    g.DrawLine(xpen, cx + 3.5f, cy - 3.5f, cx - 3.5f, cy + 3.5f);
                                }
                            }
                        }
                    }
                    g.Restore(clip);
                }
                using (Pen border = new Pen(_theme.CardBorder, 1.0f)) g.DrawPath(border, bp);
            }
        }
    }

    public sealed class HotkeyRecorderButton : Control
    {
        private readonly ThemePalette _theme;
        private string _displayText = string.Empty;
        private string _recordingText = "Press keys…";
        private bool _isRecording;
        private bool _hovered;

        public event Action<bool> RecordingStateChanged;
        public event Action<bool, bool, bool, int> KeyComboCaptured;
        public event Action ResetToDefaultRequested;

        public string DisplayText { get { return _displayText; } set { _displayText = value ?? string.Empty; Invalidate(); } }
        public string RecordingText { get { return _recordingText; } set { _recordingText = string.IsNullOrEmpty(value) ? "Press keys…" : value; Invalidate(); } }

        public HotkeyRecorderButton(ThemePalette theme)
        {
            _theme = theme;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            Size = new Size(146, 20);
            BackColor = theme.CardBg;
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 7.8F, FontStyle.Bold);
        }

        public void CancelRecording() { SetRecording(false); }

        private void SetRecording(bool recording)
        {
            if (_isRecording == recording) return;
            _isRecording = recording;
            Invalidate();
            if (RecordingStateChanged != null) RecordingStateChanged(recording);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { Focus(); SetRecording(!_isRecording); }
            else if (e.Button == MouseButtons.Right) { SetRecording(false); if (ResetToDefaultRequested != null) ResetToDefaultRequested(); }
            base.OnMouseDown(e);
        }
        protected override void OnPreviewKeyDown(PreviewKeyDownEventArgs e) { if (_isRecording) e.IsInputKey = true; base.OnPreviewKeyDown(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!_isRecording) { base.OnKeyDown(e); return; }
            e.Handled = true;
            e.SuppressKeyPress = true;
            int vk = (int)e.KeyCode;
            if (vk == 0x1B) { SetRecording(false); return; }
            if (vk == 0x10 || vk == 0x11 || vk == 0x12 || vk == 0x5B || vk == 0x5C || (vk >= 0xA0 && vk <= 0xA5)) return;
            if (KeyComboCaptured != null) KeyComboCaptured(e.Control, e.Alt, e.Shift, vk);
            SetRecording(false);
        }
        protected override void OnLostFocus(EventArgs e) { SetRecording(false); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : _theme.CardBg;
            using (SolidBrush outer = new SolidBrush(parentBg)) g.FillRectangle(outer, ClientRectangle);

            Color fill = _isRecording ? _theme.AccentSoft : (_hovered ? _theme.SurfaceHover : _theme.SurfaceSubtle);
            Color border = _isRecording ? _theme.Accent : (_hovered ? Color.FromArgb(110, _theme.Accent) : _theme.CardBorder);
            Color text = _isRecording ? (_theme.IsDark ? Color.FromArgb(147, 197, 253) : _theme.Accent) : _theme.TextPrimary;

            using (GraphicsPath kp = ThemePalette.CreateRoundedRectPath(0.5f, 0.5f, Width - 1.5f, Height - 1.5f, 5.0f))
            {
                using (SolidBrush kf = new SolidBrush(fill)) g.FillPath(kf, kp);
                using (Pen bp = new Pen(border, _isRecording ? 1.3f : 1.0f)) g.DrawPath(bp, kp);
            }
            TextRenderer.DrawText(g, _isRecording ? _recordingText : _displayText, Font, ClientRectangle, text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    public enum TrayMenuIconKind
    {
        None, Shelf, Settings, Pause, Play, Clock, Autostart, Update, Refresh, Export, Import, Reset, Exit
    }

    public sealed class TrayMenuHeaderControl : Control
    {
        private ThemePalette _theme;
        private string _statusText = string.Empty;
        private bool _isActive = true;

        public TrayMenuHeaderControl(ThemePalette theme)
        {
            _theme = theme;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = theme.MenuBg;
            Size = new Size(232, 46);
        }

        public void UpdateTheme(ThemePalette theme) { _theme = theme; BackColor = theme.MenuBg; Invalidate(); }
        public void SetStatus(bool isActive, string statusText) { _isActive = isActive; _statusText = statusText ?? string.Empty; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush bg = new SolidBrush(_theme.MenuBg)) g.FillRectangle(bg, ClientRectangle);
            AppIconRenderer.DrawAppBadge(g, new Rectangle(9, 11, 24, 24), _theme);

            using (Font tf = new Font("Segoe UI", 9.0F, FontStyle.Bold))
            using (Font vf = new Font("Segoe UI", 8.0F, FontStyle.Regular))
            {
                Size ts = TextRenderer.MeasureText(g, "DropShelf", tf, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, "DropShelf", tf, new Rectangle(40, 7, ts.Width + 2, 18), _theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                int vx = 40 + ts.Width + 5;
                TextRenderer.DrawText(g, AppVersion.Badge, vf, new Rectangle(vx, 8, Math.Max(10, Width - vx - 8), 17), _theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            }

            using (SolidBrush dot = new SolidBrush(_isActive ? _theme.Success : _theme.Warning)) g.FillEllipse(dot, 40.5f, 30.0f, 6.5f, 6.5f);
            using (Font sf = new Font("Segoe UI", 8.0F, FontStyle.Regular))
            {
                TextRenderer.DrawText(g, _statusText, sf, new Rectangle(51, 25, Math.Max(10, Width - 59), 17), _theme.TextSecondary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            }
        }
    }

    public sealed class ThemedMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly ThemePalette _theme;
        public bool NativeRoundedCorners { get; set; }

        public ThemedMenuRenderer(ThemePalette theme) : base(new ThemedColorTable(theme)) { _theme = theme; RoundedEdges = false; }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (SolidBrush bg = new SolidBrush(_theme.MenuBg)) e.Graphics.FillRectangle(bg, e.AffectedBounds);
        }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (NativeRoundedCorners) return;
            using (Pen p = new Pen(_theme.MenuBorder, 1.0f)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        private static int VisibleWidth(ToolStripItem item, ToolStrip strip)
        {
            if (strip != null && strip.ClientSize.Width > 0) return Math.Min(item.Width, Math.Max(10, strip.ClientSize.Width - item.Bounds.Left));
            return item.Width;
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            TrayMenuIconKind icon = (e.Item.Tag is TrayMenuIconKind) ? (TrayMenuIconKind)e.Item.Tag : TrayMenuIconKind.None;
            ToolStripMenuItem mi = e.Item as ToolStripMenuItem;
            bool isChecked = (mi != null && mi.Checked);
            int vw = VisibleWidth(e.Item, e.ToolStrip);

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (e.Item.Selected && e.Item.Enabled)
            {
                Color hc = (icon == TrayMenuIconKind.Exit || icon == TrayMenuIconKind.Reset) ? _theme.DangerSoft : (icon == TrayMenuIconKind.Update ? _theme.AccentSoft : _theme.MenuHover);
                using (GraphicsPath hp = ThemePalette.CreateRoundedRectPath(6.0f, 1.0f, Math.Max(10, vw - 12.0f), e.Item.Height - 2.0f, 6.0f))
                using (SolidBrush hb = new SolidBrush(hc)) g.FillPath(hb, hp);
            }

            if (icon != TrayMenuIconKind.None || isChecked)
            {
                Color fg = isChecked || icon == TrayMenuIconKind.Update
                    ? _theme.Accent
                    : ((icon == TrayMenuIconKind.Exit || icon == TrayMenuIconKind.Reset) && e.Item.Selected ? _theme.DangerText : (e.Item.Selected ? _theme.TextPrimary : _theme.TextSecondary));
                DrawGlyph(g, 21.0f, e.Item.Height / 2.0f, icon, isChecked, fg);
            }

            if (mi != null && mi.HasDropDownItems)
            {
                float cx = vw - 18.0f;
                float cy = e.Item.Height / 2.0f;
                using (Pen ap = new Pen(e.Item.Selected ? _theme.TextPrimary : _theme.TextSecondary, 1.4f))
                {
                    ap.StartCap = LineCap.Round;
                    ap.EndCap = LineCap.Round;
                    g.DrawLines(ap, new PointF[] { new PointF(cx - 2.0f, cy - 3.6f), new PointF(cx + 1.8f, cy), new PointF(cx - 2.0f, cy + 3.6f) });
                }
            }
        }

        private static void DrawGlyph(Graphics g, float cx, float cy, TrayMenuIconKind icon, bool isChecked, Color color)
        {
            using (Pen p = new Pen(color, 1.35f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                if (isChecked) { g.DrawLines(p, new PointF[] { new PointF(cx - 4.2f, cy + 0.2f), new PointF(cx - 1.2f, cy + 3.4f), new PointF(cx + 4.4f, cy - 3.2f) }); return; }
                switch (icon)
                {
                    case TrayMenuIconKind.Shelf: AppIconRenderer.DrawShelfGlyph(g, cx, cy, 10.5f, color, color); break;
                    case TrayMenuIconKind.Settings: g.DrawEllipse(p, cx - 4.0f, cy - 4.0f, 8.0f, 8.0f); g.DrawEllipse(p, cx - 1.6f, cy - 1.6f, 3.2f, 3.2f); break;
                    case TrayMenuIconKind.Pause: using (SolidBrush b = new SolidBrush(color)) { g.FillRectangle(b, cx - 3.0f, cy - 4.0f, 2.0f, 8.0f); g.FillRectangle(b, cx + 1.0f, cy - 4.0f, 2.0f, 8.0f); } break;
                    case TrayMenuIconKind.Play: g.DrawPolygon(p, new PointF[] { new PointF(cx - 2.8f, cy - 4.2f), new PointF(cx + 4.0f, cy), new PointF(cx - 2.8f, cy + 4.2f) }); break;
                    case TrayMenuIconKind.Clock: g.DrawEllipse(p, cx - 4.8f, cy - 4.8f, 9.6f, 9.6f); g.DrawLines(p, new PointF[] { new PointF(cx, cy - 2.8f), new PointF(cx, cy), new PointF(cx + 2.4f, cy + 1.2f) }); break;
                    case TrayMenuIconKind.Autostart: g.DrawArc(p, cx - 4.4f, cy - 3.8f, 8.8f, 8.8f, 305, 290); g.DrawLine(p, cx, cy - 5.2f, cx, cy - 1.0f); break;
                    case TrayMenuIconKind.Update:
                    case TrayMenuIconKind.Import: g.DrawLine(p, cx, cy - 4.4f, cx, cy + 2.0f); g.DrawLines(p, new PointF[] { new PointF(cx - 2.6f, cy - 0.6f), new PointF(cx, cy + 2.0f), new PointF(cx + 2.6f, cy - 0.6f) }); g.DrawLine(p, cx - 4.0f, cy + 4.4f, cx + 4.0f, cy + 4.4f); break;
                    case TrayMenuIconKind.Export: g.DrawLine(p, cx, cy + 2.0f, cx, cy - 4.4f); g.DrawLines(p, new PointF[] { new PointF(cx - 2.6f, cy - 1.8f), new PointF(cx, cy - 4.4f), new PointF(cx + 2.6f, cy - 1.8f) }); g.DrawLine(p, cx - 4.0f, cy + 4.4f, cx + 4.0f, cy + 4.4f); break;
                    case TrayMenuIconKind.Reset:
                    case TrayMenuIconKind.Refresh: g.DrawArc(p, cx - 4.4f, cy - 4.4f, 8.8f, 8.8f, 35, 285); g.DrawLines(p, new PointF[] { new PointF(cx + 1.8f, cy - 4.6f), new PointF(cx + 4.0f, cy - 2.4f), new PointF(cx + 1.4f, cy - 2.0f) }); break;
                    case TrayMenuIconKind.Exit: g.DrawLines(p, new PointF[] { new PointF(cx - 1.0f, cy - 4.4f), new PointF(cx - 4.4f, cy - 4.4f), new PointF(cx - 4.4f, cy + 4.4f), new PointF(cx - 1.0f, cy + 4.4f) }); g.DrawLine(p, cx - 1.6f, cy, cx + 4.4f, cy); g.DrawLines(p, new PointF[] { new PointF(cx + 2.2f, cy - 2.2f), new PointF(cx + 4.4f, cy), new PointF(cx + 2.2f, cy + 2.2f) }); break;
                }
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            TrayMenuIconKind icon = (e.Item.Tag is TrayMenuIconKind) ? (TrayMenuIconKind)e.Item.Tag : TrayMenuIconKind.None;
            e.TextColor = icon == TrayMenuIconKind.Update ? _theme.Accent : ((icon == TrayMenuIconKind.Exit || icon == TrayMenuIconKind.Reset) && e.Item.Selected ? _theme.DangerText : _theme.TextPrimary);
            e.TextRectangle = new Rectangle(40, 0, Math.Max(10, VisibleWidth(e.Item, e.ToolStrip) - 60), e.Item.Height);
            e.TextFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen pen = new Pen(_theme.IsDark ? Color.FromArgb(60, 60, 74) : Color.FromArgb(208, 211, 222), 1.0f)) e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
        }

        private sealed class ThemedColorTable : ProfessionalColorTable
        {
            private readonly ThemePalette _theme;
            public ThemedColorTable(ThemePalette theme) { _theme = theme; }
            public override Color ImageMarginGradientBegin { get { return _theme.MenuBg; } }
            public override Color ImageMarginGradientMiddle { get { return _theme.MenuBg; } }
            public override Color ImageMarginGradientEnd { get { return _theme.MenuBg; } }
            public override Color ToolStripDropDownBackground { get { return _theme.MenuBg; } }
            public override Color MenuBorder { get { return _theme.MenuBorder; } }
        }
    }

    public enum SettingIconKind
    {
        Autostart, TrayIcon, QuickHotkeys, Shake, Edge, Pin, AutoHide, Topmost, Fullscreen, GameShield, Shortcut, Launch
    }

    public sealed class SettingRowControl : Control
    {
        private readonly ThemePalette _theme;
        private readonly SettingIconKind _icon;
        private readonly string _title;
        private readonly string _subtitle;
        private readonly bool _showDivider;
        private readonly ToggleSwitch _toggle;
        private bool _hovered;

        public ToggleSwitch Toggle { get { return _toggle; } }

        public SettingRowControl(ThemePalette theme, SettingIconKind icon, string title, string subtitle, bool showDivider, int width)
        {
            _theme = theme;
            _icon = icon;
            _title = title ?? string.Empty;
            _subtitle = subtitle ?? string.Empty;
            _showDivider = showDivider;

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = theme.CardBg;
            Size = new Size(width, string.IsNullOrEmpty(_subtitle) ? 38 : 46);
            Cursor = Cursors.Hand;

            _toggle = new ToggleSwitch(theme);
            _toggle.Location = new Point(Width - _toggle.Width - 16, (Height - _toggle.Height) / 2);
            _toggle.Anchor = AnchorStyles.Right;
            _toggle.CheckedChanged += delegate { Invalidate(); };
            Controls.Add(_toggle);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); if (_toggle != null) _toggle.Location = new Point(Width - _toggle.Width - 16, (Height - _toggle.Height) / 2); }
        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { if (e.Button == MouseButtons.Left) _toggle.Checked = !_toggle.Checked; base.OnMouseClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush bg = new SolidBrush(_theme.CardBg)) g.FillRectangle(bg, ClientRectangle);

            if (_hovered)
            {
                using (GraphicsPath hp = ThemePalette.CreateRoundedRectPath(6.0f, 2.0f, Width - 12.0f, Height - 4.0f, 7.0f))
                using (SolidBrush hb = new SolidBrush(Color.FromArgb(_theme.IsDark ? 16 : 10, _theme.TextPrimary))) g.FillPath(hb, hp);
            }

            bool hasSub = !string.IsNullOrEmpty(_subtitle);
            bool isOn = (_toggle != null && _toggle.Checked);
            float tileSize = hasSub ? 28.0f : 24.0f;
            float tx = hasSub ? 16.0f : 14.0f;
            float ty = (Height - tileSize) / 2.0f;

            using (GraphicsPath tp = ThemePalette.CreateRoundedRectPath(tx, ty, tileSize, tileSize, 7.0f))
            {
                Color tf = isOn
                    ? (_theme.IsDark ? Color.FromArgb(_hovered ? 52 : 36, _theme.Accent) : Color.FromArgb(_hovered ? 36 : 24, _theme.Accent))
                    : (_hovered ? _theme.SurfaceHover : _theme.IconTileBg);
                Color tb = isOn
                    ? (_theme.IsDark ? Color.FromArgb(_hovered ? 115 : 82, _theme.Accent) : Color.FromArgb(_hovered ? 95 : 68, _theme.Accent))
                    : _theme.CardBorder;
                using (SolidBrush tbrush = new SolidBrush(tf)) g.FillPath(tbrush, tp);
                using (Pen tpen = new Pen(tb, 1.0f)) g.DrawPath(tpen, tp);
            }

            Color glyphColor = isOn ? (_theme.IsDark ? Color.FromArgb(147, 197, 253) : _theme.Accent) : (_hovered ? _theme.TextPrimary : _theme.TextSecondary);
            DrawGlyph(g, tx + tileSize / 2.0f, ty + tileSize / 2.0f, glyphColor);

            int textX = hasSub ? 56 : 52;
            int textW = Math.Max(40, _toggle.Left - textX - 12);
            if (!hasSub)
            {
                using (Font f = new Font("Segoe UI", 9.1F, FontStyle.Regular)) TextRenderer.DrawText(g, _title, f, new Rectangle(textX, 0, textW, Height), _theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            else
            {
                using (Font tf = new Font("Segoe UI", 9.1F, FontStyle.Regular)) TextRenderer.DrawText(g, _title, tf, new Rectangle(textX, 5, textW, 19), _theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                using (Font sf = new Font("Segoe UI", 8.0F, FontStyle.Regular)) TextRenderer.DrawText(g, _subtitle, sf, new Rectangle(textX, 24, textW, 16), _theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

            if (_showDivider)
            {
                using (Pen div = new Pen(_theme.Divider, 1.0f)) g.DrawLine(div, textX, Height - 1, Width - 18, Height - 1);
            }
        }

        private void DrawGlyph(Graphics g, float cx, float cy, Color color)
        {
            using (Pen p = new Pen(color, 1.35f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                switch (_icon)
                {
                    case SettingIconKind.Autostart: g.DrawArc(p, cx - 5.2f, cy - 4.4f, 10.4f, 10.4f, 305, 290); g.DrawLine(p, cx, cy - 6.0f, cx, cy - 1.0f); break;
                    case SettingIconKind.TrayIcon: g.DrawArc(p, cx - 5.8f, cy - 3.6f, 11.6f, 11.0f, 200, 140); g.DrawArc(p, cx - 5.8f, cy - 7.4f, 11.6f, 11.0f, 20, 140); using (SolidBrush b = new SolidBrush(color)) g.FillEllipse(b, cx - 1.7f, cy - 1.7f, 3.4f, 3.4f); break;
                    case SettingIconKind.QuickHotkeys: g.DrawPolygon(p, new PointF[] { new PointF(cx + 1.0f, cy - 5.8f), new PointF(cx - 4.0f, cy + 0.6f), new PointF(cx - 0.3f, cy + 0.6f), new PointF(cx - 1.4f, cy + 5.8f), new PointF(cx + 4.0f, cy - 0.8f), new PointF(cx + 0.3f, cy - 0.8f) }); break;
                    case SettingIconKind.Shake: AppIconRenderer.DrawShelfGlyph(g, cx, cy, 11.5f, color, color); break;
                    case SettingIconKind.Edge: g.DrawRectangle(p, cx - 5.5f, cy - 4.5f, 11.0f, 9.0f); using (SolidBrush b = new SolidBrush(color)) g.FillRectangle(b, cx + 2.5f, cy - 4.0f, 2.8f, 8.0f); break;
                    case SettingIconKind.Pin: g.DrawLine(p, cx - 3.2f, cy - 4.2f, cx + 3.2f, cy - 4.2f); g.DrawLine(p, cx - 2.2f, cy - 4.2f, cx - 2.6f, cy + 0.6f); g.DrawLine(p, cx + 2.2f, cy - 4.2f, cx + 2.6f, cy + 0.6f); g.DrawLine(p, cx - 4.6f, cy + 0.6f, cx + 4.6f, cy + 0.6f); g.DrawLine(p, cx, cy + 0.6f, cx, cy + 5.6f); break;
                    case SettingIconKind.AutoHide: g.DrawArc(p, cx - 5.0f, cy - 5.0f, 10.0f, 10.0f, 30, 300); g.DrawLines(p, new PointF[] { new PointF(cx, cy - 2.5f), new PointF(cx, cy), new PointF(cx + 2.4f, cy + 1.5f) }); break;
                    case SettingIconKind.Topmost: g.DrawRectangle(p, cx - 5.2f, cy - 1.5f, 7.2f, 6.2f); g.DrawRectangle(p, cx - 2.0f, cy - 4.8f, 7.2f, 6.2f); break;
                    case SettingIconKind.Fullscreen: g.DrawLines(p, new PointF[] { new PointF(cx - 5.5f, cy - 2.0f), new PointF(cx - 5.5f, cy - 5.5f), new PointF(cx - 2.0f, cy - 5.5f) }); g.DrawLines(p, new PointF[] { new PointF(cx + 2.0f, cy - 5.5f), new PointF(cx + 5.5f, cy - 5.5f), new PointF(cx + 5.5f, cy - 2.0f) }); g.DrawLines(p, new PointF[] { new PointF(cx - 5.5f, cy + 2.0f), new PointF(cx - 5.5f, cy + 5.5f), new PointF(cx - 2.0f, cy + 5.5f) }); g.DrawLines(p, new PointF[] { new PointF(cx + 2.0f, cy + 5.5f), new PointF(cx + 5.5f, cy + 5.5f), new PointF(cx + 5.5f, cy + 2.0f) }); break;
                    case SettingIconKind.GameShield: g.DrawPolygon(p, new PointF[] { new PointF(cx, cy - 5.8f), new PointF(cx + 4.8f, cy - 3.8f), new PointF(cx + 4.2f, cy + 1.2f), new PointF(cx, cy + 5.8f), new PointF(cx - 4.2f, cy + 1.2f), new PointF(cx - 4.8f, cy - 3.8f) }); break;
                    case SettingIconKind.Shortcut: using (GraphicsPath sp = ThemePalette.CreateRoundedRectPath(cx - 5.0f, cy - 5.0f, 10.0f, 10.0f, 2.5f)) g.DrawPath(p, sp); g.DrawLines(p, new PointF[] { new PointF(cx - 2.2f, cy + 2.2f), new PointF(cx + 2.2f, cy - 2.2f) }); break;
                    case SettingIconKind.Launch: g.DrawPolygon(p, new PointF[] { new PointF(cx - 3.2f, cy - 4.4f), new PointF(cx + 4.4f, cy), new PointF(cx - 3.2f, cy + 4.4f) }); break;
                }
            }
        }
    }
}
