using System;
using System.Collections.Generic;

namespace DropShelf
{
    public struct MonitorBounds
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public MonitorBounds(int left, int top, int right, int bottom)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }
    }

    public sealed class DragShakeDetector
    {
        private const long WindowMs = 450;
        private const long IdleResetMs = 260;
        private const long CooldownMs = 750;
        private const int RequiredReversals = 3;

        private struct Sample
        {
            public double Dx;
            public double Dy;
            public double Len;
            public long TimeMs;
        }

        private readonly List<Sample> _samples = new List<Sample>(64);
        private bool _hasAnchor;
        private double _anchorX;
        private double _anchorY;
        private long _lastSampleMs;
        private long _lastTriggerMs = -10000;

        public static double GetMinPathThreshold(int sensitivity)
        {
            int s = Math.Max(1, Math.Min(10, sensitivity));
            return 840.0 - (s - 1) * 68.0; // sens 1 -> 840px, sens 6 -> 500px, sens 10 -> 228px
        }

        public static double GetMinSegmentLength(int sensitivity)
        {
            int s = Math.Max(1, Math.Min(10, sensitivity));
            return 34.0 - (s - 1) * 2.0; // sens 1 -> 34px, sens 10 -> 16px
        }

        public void Reset()
        {
            _hasAnchor = false;
            _samples.Clear();
        }

        public bool Feed(double x, double y, double dpiScale, long nowMs, int sensitivity, bool isLeftButtonDown)
        {
            if (!isLeftButtonDown)
            {
                Reset();
                return false;
            }

            if ((nowMs - _lastTriggerMs) < CooldownMs)
            {
                _hasAnchor = true;
                _anchorX = x;
                _anchorY = y;
                _lastSampleMs = nowMs;
                _samples.Clear();
                return false;
            }

            double safeDpi = dpiScale > 0.0 ? dpiScale : 1.0;

            if (!_hasAnchor || (nowMs - _lastSampleMs) > IdleResetMs)
            {
                _hasAnchor = true;
                _anchorX = x;
                _anchorY = y;
                _lastSampleMs = nowMs;
                _samples.Clear();
                return false;
            }

            double rawDx = (x - _anchorX) / safeDpi;
            double rawDy = (y - _anchorY) / safeDpi;
            double segLen = Math.Sqrt(rawDx * rawDx + rawDy * rawDy);
            double minSeg = GetMinSegmentLength(sensitivity);

            if (segLen < minSeg)
            {
                return false;
            }

            _anchorX = x;
            _anchorY = y;
            _lastSampleMs = nowMs;

            Sample s = new Sample();
            s.Dx = rawDx;
            s.Dy = rawDy;
            s.Len = segLen;
            s.TimeMs = nowMs;
            _samples.Add(s);

            while (_samples.Count > 0 && (nowMs - _samples[0].TimeMs) > WindowMs)
            {
                _samples.RemoveAt(0);
            }

            if (_samples.Count < 4)
            {
                return false;
            }

            double totalPath = 0.0;
            int reversals = 0;

            for (int i = 0; i < _samples.Count; i++)
            {
                totalPath += _samples[i].Len;
                if (i > 0)
                {
                    Sample prev = _samples[i - 1];
                    Sample cur = _samples[i];
                    double dot = (prev.Dx * cur.Dx + prev.Dy * cur.Dy) / Math.Max(0.0001, prev.Len * cur.Len);
                    if (dot < -0.35)
                    {
                        reversals++;
                    }
                }
            }

            if (reversals >= RequiredReversals && totalPath >= GetMinPathThreshold(sensitivity))
            {
                _lastTriggerMs = nowMs;
                Reset();
                return true;
            }

            return false;
        }
    }

    public sealed class ScreenEdgeDwellDetector
    {
        private const int EdgeMarginPx = 6;
        private const long CooldownMs = 1100;

        private bool _dwelling;
        private int _edgeSide; // -1 left, 1 right
        private long _dwellStartMs;
        private long _lastTriggerMs = -10000;

        public void Reset()
        {
            _dwelling = false;
            _edgeSide = 0;
        }

        public bool Feed(
            int cursorX,
            int cursorY,
            IList<MonitorBounds> monitors,
            long nowMs,
            bool isLeftButtonDown,
            string allowedEdgeSetting,
            int dwellDelayMs,
            out int triggeredSide)
        {
            triggeredSide = 0;

            if (!isLeftButtonDown || monitors == null || monitors.Count == 0)
            {
                Reset();
                return false;
            }

            if ((nowMs - _lastTriggerMs) < CooldownMs)
            {
                return false;
            }

            int matchedSide = 0;
            for (int i = 0; i < monitors.Count; i++)
            {
                MonitorBounds m = monitors[i];
                if (cursorY < m.Top || cursorY >= m.Bottom)
                {
                    continue;
                }

                bool checkLeft = string.Equals(allowedEdgeSetting, "Left", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(allowedEdgeSetting, "Both", StringComparison.OrdinalIgnoreCase);
                bool checkRight = string.Equals(allowedEdgeSetting, "Right", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(allowedEdgeSetting, "Both", StringComparison.OrdinalIgnoreCase);

                if (checkLeft && cursorX >= m.Left && cursorX <= m.Left + EdgeMarginPx)
                {
                    matchedSide = -1;
                    break;
                }
                if (checkRight && cursorX <= m.Right && cursorX >= m.Right - EdgeMarginPx)
                {
                    matchedSide = 1;
                    break;
                }
            }

            if (matchedSide == 0)
            {
                Reset();
                return false;
            }

            if (!_dwelling || _edgeSide != matchedSide)
            {
                _dwelling = true;
                _edgeSide = matchedSide;
                _dwellStartMs = nowMs;
                return false;
            }

            int safeDelay = Math.Max(100, Math.Min(600, dwellDelayMs));
            if ((nowMs - _dwellStartMs) >= safeDelay)
            {
                triggeredSide = matchedSide;
                _lastTriggerMs = nowMs;
                Reset();
                return true;
            }

            return false;
        }
    }
}
