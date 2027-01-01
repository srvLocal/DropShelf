using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace DropShelf
{
    public static class AppIconRenderer
    {
        public static void DrawAppBadge(Graphics g, Rectangle rect, ThemePalette theme)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, rect.Width - 1.5f, rect.Height - 1.5f);
            float cornerRadius = Math.Max(4.5f, Math.Min(11.0f, rect.Height * 0.26f));

            using (GraphicsPath path = ThemePalette.CreateRoundedRectPath(r.X, r.Y, r.Width, r.Height, cornerRadius))
            {
                Color top = theme.IsDark ? Color.FromArgb(42, 46, 62) : Color.White;
                Color bot = theme.IsDark ? Color.FromArgb(24, 26, 35) : Color.FromArgb(242, 244, 250);
                Color rim = theme.IsDark ? Color.FromArgb(68, 74, 96) : Color.FromArgb(216, 220, 232);

                using (LinearGradientBrush grad = new LinearGradientBrush(r, top, bot, LinearGradientMode.Vertical))
                {
                    g.FillPath(grad, path);
                }

                if (theme.IsDark)
                {
                    GraphicsState clip = g.Save();
                    g.SetClip(path);
                    using (Pen sheen = new Pen(Color.FromArgb(32, 255, 255, 255), 1.0f))
                    {
                        g.DrawLine(sheen, r.X + cornerRadius * 0.7f, r.Y + 1.0f, r.Right - cornerRadius * 0.7f, r.Y + 1.0f);
                    }
                    g.Restore(clip);
                }

                using (Pen innerRim = new Pen(rim, 1.0f))
                {
                    g.DrawPath(innerRim, path);
                }
            }

            Color trayColor = theme.IsDark ? Color.FromArgb(244, 244, 246) : Color.FromArgb(30, 41, 59);
            Color arrowColor = theme.Accent;
            DrawShelfGlyph(g, rect.X + rect.Width / 2.0f, rect.Y + rect.Height / 2.0f, rect.Height * 0.56f, trayColor, arrowColor);
        }

        public static void DrawShelfGlyph(Graphics g, float cx, float cy, float size, Color trayColor, Color arrowColor)
        {
            float half = size * 0.5f;
            float stroke = Math.Max(1.4f, size * 0.105f);

            using (Pen trayPen = new Pen(trayColor, stroke))
            using (Pen arrowPen = new Pen(arrowColor, stroke))
            {
                trayPen.StartCap = LineCap.Round;
                trayPen.EndCap = LineCap.Round;
                trayPen.LineJoin = LineJoin.Round;
                arrowPen.StartCap = LineCap.Round;
                arrowPen.EndCap = LineCap.Round;
                arrowPen.LineJoin = LineJoin.Round;

                // Open shelf tray U-shape
                float left = cx - half * 0.88f;
                float right = cx + half * 0.88f;
                float midY = cy + half * 0.12f;
                float botY = cy + half * 0.76f;
                g.DrawLines(trayPen, new PointF[]
                {
                    new PointF(left, midY),
                    new PointF(left, botY),
                    new PointF(right, botY),
                    new PointF(right, midY)
                });

                // Crisp downward drop arrow
                float arrowTop = cy - half * 0.82f;
                float arrowTip = cy + half * 0.30f;
                float headW = half * 0.42f;
                g.DrawLine(arrowPen, cx, arrowTop, cx, arrowTip);
                g.DrawLines(arrowPen, new PointF[]
                {
                    new PointF(cx - headW, arrowTip - headW * 0.85f),
                    new PointF(cx, arrowTip),
                    new PointF(cx + headW, arrowTip - headW * 0.85f)
                });
            }
        }

        public static Icon CreateTrayIcon(bool paused)
        {
            int size = 32;
            using (Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Color bg = paused ? Color.FromArgb(240, 82, 82, 96) : Color.FromArgb(248, 37, 99, 235);
                using (GraphicsPath path = ThemePalette.CreateRoundedRectPath(1.0f, 1.0f, 30.0f, 30.0f, 7.0f))
                using (SolidBrush brush = new SolidBrush(bg))
                {
                    g.FillPath(brush, path);
                }

                DrawShelfGlyph(g, 16.0f, 16.0f, 18.0f, Color.White, paused ? Color.FromArgb(225, 225, 232) : Color.FromArgb(191, 219, 254));

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }
    }
}
