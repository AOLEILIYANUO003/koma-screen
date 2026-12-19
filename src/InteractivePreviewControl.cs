using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Koma
{
    public class InteractivePreviewControl : FrameworkElement
    {
        private enum DragTarget
        {
            None,
            TopDivider,
            SplitDivider,
            TopLR,
            MidLR,
            BotLR
        }

        private bool _enabled = true;
        private LayoutMode _mode = LayoutMode.SplitRows;
        private int _topPct = 25;
        private int _splitPct = 50;
        private int _topLRPct = 50;
        private int _midLRPct = 50;
        private int _botLRPct = 50;
        private int _gapPx = 0;
        private int _monW = 1440;
        private int _monH = 2560;
        private bool _isDark = false;

        private DragTarget _hoverTarget = DragTarget.None;
        private DragTarget _activeDrag = DragTarget.None;

        // Cached layout geometry for hit testing
        private Rect _screenRect;
        private double _topDivY;
        private double _splitDivY;
        private double _topSplitX;
        private double _midSplitX;
        private double _botSplitX;
        private double _availTopY;
        private double _availBotY;

        public event Action<string, int, bool> ValueChanged;

        public InteractivePreviewControl()
        {
            SnapsToDevicePixels = true;
            ClipToBounds = false;
            Focusable = false;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            TextOptions.SetTextHintingMode(this, TextHintingMode.Auto);
        }

        public void UpdateState(ScreenProfile profile, int monW, int monH, bool isDark)
        {
            if (profile != null)
            {
                _enabled = profile.Enabled;
                _mode = profile.Mode;
                _topPct = profile.TopPct;
                _splitPct = profile.SplitPct;
                _topLRPct = profile.TopLRPct;
                _midLRPct = profile.MidLRPct;
                _botLRPct = profile.BotLRPct;
                _gapPx = profile.GapPx;
            }
            if (monW > 100 && monH > 100)
            {
                _monW = monW;
                _monH = monH;
            }
            _isDark = isDark;
            if (!_enabled)
            {
                _hoverTarget = DragTarget.None;
                _activeDrag = DragTarget.None;
                Cursor = Cursors.Arrow;
            }
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);

            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 50 || h < 50) return;

            double ppd = 1.0;
            try
            {
                DpiScale dpi = VisualTreeHelper.GetDpi(this);
                if (dpi.PixelsPerDip > 0.5) ppd = dpi.PixelsPerDip;
            }
            catch
            {
                ppd = 1.0;
            }

            bool isPortrait = (_monH > _monW);
            double rawAspect = (_monH > 0) ? ((double)_monW / (double)_monH) : 0.5625;

            double frameW;
            double frameH;
            double standSpace = isPortrait ? 0.0 : 12.0;

            if (isPortrait)
            {
                double aspect = Math.Max(0.52, Math.Min(0.70, rawAspect));
                double maxH = Math.Max(40, h - 4);
                double maxW = Math.Max(40, w - 10);
                frameH = maxH;
                frameW = Math.Min(maxW, (frameH - 13) * aspect + 9);
                frameH = Math.Min(maxH, (frameW - 9) / aspect + 13);
            }
            else
            {
                double aspect = Math.Max(1.42, Math.Min(1.85, rawAspect));
                double maxW = Math.Max(40, w - 4);
                double maxH = Math.Max(40, h - standSpace - 8);
                frameW = maxW;
                frameH = Math.Min(maxH, (frameW - 9) / aspect + 13);
                frameW = Math.Min(maxW, (frameH - 13) * aspect + 9);
            }

            double frameX = Math.Round((w - frameW) * 0.5);
            double frameY = Math.Round((h - frameH - standSpace) * 0.5);
            Rect bezelRect = new Rect(frameX, frameY, frameW, frameH);

            // Theme colors (Swiss Bento x Koma ink frames)
            Color bezelFill = _isDark ? Color.FromRgb(26, 29, 36) : Color.FromRgb(26, 26, 30);
            Color bezelStroke = _isDark ? Color.FromRgb(58, 63, 76) : Color.FromRgb(52, 50, 46);
            Color screenBg = _isDark ? Color.FromRgb(14, 15, 19) : Color.FromRgb(250, 249, 246);
            Color komaInkFrame = _isDark ? Color.FromRgb(64, 70, 84) : Color.FromRgb(38, 38, 42);
            Color accentTop = _isDark ? Color.FromRgb(240, 106, 67) : Color.FromRgb(217, 93, 57);
            Color accentMid = _isDark ? Color.FromRgb(96, 165, 250) : Color.FromRgb(37, 99, 235);
            Color accentBot = _isDark ? Color.FromRgb(52, 211, 153) : Color.FromRgb(16, 185, 129);
            Color neutralLine = _isDark ? Color.FromRgb(118, 125, 142) : Color.FromRgb(96, 92, 86);
            Color pillBg = _isDark ? Color.FromArgb(238, 22, 24, 30) : Color.FromArgb(245, 255, 255, 255);
            Color pillBorder = _isDark ? Color.FromRgb(54, 58, 70) : Color.FromRgb(224, 220, 212);
            Color mutedFg = _isDark ? Color.FromRgb(164, 170, 182) : Color.FromRgb(96, 93, 88);

            // Subtle monitor stand neck & foot for landscape monitors
            if (!isPortrait)
            {
                Color standCol = _isDark ? Color.FromRgb(44, 48, 58) : Color.FromRgb(204, 199, 190);
                Brush standBrush = new SolidColorBrush(standCol);
                double neckW = 14;
                double neckH = 8;
                dc.DrawRectangle(standBrush, null,
                    new Rect(frameX + (frameW - neckW) * 0.5, bezelRect.Bottom - 1, neckW, neckH));
                double baseW = Math.Max(44, Math.Min(68, frameW * 0.27));
                dc.DrawRoundedRectangle(standBrush, null,
                    new Rect(frameX + (frameW - baseW) * 0.5, bezelRect.Bottom + neckH - 2, baseW, 3.2), 1.6, 1.6);
            }

            // Outer hardware bezel
            dc.DrawRoundedRectangle(new SolidColorBrush(bezelFill),
                new Pen(new SolidColorBrush(bezelStroke), 1.0), bezelRect, 9, 9);

            // Subtle top bezel camera dot
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)), null,
                new Point(bezelRect.Left + bezelRect.Width * 0.5, bezelRect.Top + 2.8), 1.1, 1.1);

            double padSide = 4.5;
            double padTop = 5.5;
            double padChin = 7.5;
            _screenRect = new Rect(
                bezelRect.Left + padSide,
                bezelRect.Top + padTop,
                bezelRect.Width - padSide * 2,
                bezelRect.Height - padTop - padChin);

            // Chin bar indicator
            double chinW = isPortrait ? 20 : 28;
            dc.DrawRoundedRectangle(
                new SolidColorBrush(Color.FromArgb(65, 255, 255, 255)), null,
                new Rect(bezelRect.Left + (bezelRect.Width - chinW) * 0.5, bezelRect.Bottom - 4.3, chinW, 1.8),
                0.9, 0.9);

            // Clip inner screen
            RectangleGeometry screenClip = new RectangleGeometry(_screenRect, 4.5, 4.5);
            dc.PushClip(screenClip);

            dc.DrawRectangle(new SolidColorBrush(screenBg), null, _screenRect);

            double taskbarH = 3.5;
            Rect workRect = new Rect(_screenRect.Left, _screenRect.Top, _screenRect.Width, _screenRect.Height - taskbarH);

            double topH = workRect.Height * (_topPct / 100.0);
            _topDivY = workRect.Top + topH;
            _availTopY = _topDivY;
            _availBotY = workRect.Bottom;
            double availH = Math.Max(12, _availBotY - _availTopY);
            double midH = availH * (_splitPct / 100.0);
            _splitDivY = _availTopY + midH;

            _topSplitX = workRect.Left + workRect.Width * (_topLRPct / 100.0);
            _midSplitX = workRect.Left + workRect.Width * (_midLRPct / 100.0);
            _botSplitX = workRect.Left + workRect.Width * (_botLRPct / 100.0);

            // Crisp manga-panel gutter spacing
            double gapV = (_gapPx <= 0) ? 1.5 : (1.5 + (_gapPx / 24.0) * 3.8);
            double tileRadius = (_gapPx <= 0) ? 1.2 : 2.6;

            // --- TOP SAFE ZONE (when TopPct > 0) ---
            if (topH >= 2.0)
            {
                Rect topZone = new Rect(workRect.Left, workRect.Top, workRect.Width, topH);
                Color topFill = Color.FromArgb((byte)(_isDark ? 42 : 30), accentTop.R, accentTop.G, accentTop.B);
                dc.DrawRectangle(new SolidColorBrush(topFill), null, topZone);

                // Clean architectural diagonal hatch
                dc.PushClip(new RectangleGeometry(topZone));
                Pen hatchPen = new Pen(new SolidColorBrush(Color.FromArgb((byte)(_isDark ? 28 : 22), accentTop.R, accentTop.G, accentTop.B)), 0.85);
                for (double hx = topZone.Left - topZone.Height; hx < topZone.Right + 10; hx += 7.5)
                {
                    dc.DrawLine(hatchPen, new Point(hx, topZone.Bottom), new Point(hx + topZone.Height, topZone.Top));
                }
                dc.Pop();

                if (topH >= 14.0 && _mode == LayoutMode.SplitRows)
                {
                    bool topLRActive = _enabled && (_hoverTarget == DragTarget.TopLR || _activeDrag == DragTarget.TopLR);
                    Pen topLRPen = new Pen(
                        new SolidColorBrush(Color.FromArgb((byte)(topLRActive ? 240 : 120), accentTop.R, accentTop.G, accentTop.B)),
                        topLRActive ? 1.8 : 1.0);
                    if (!topLRActive) topLRPen.DashStyle = new DashStyle(new double[] { 2.5, 2.5 }, 0);
                    dc.DrawLine(topLRPen, new Point(_topSplitX, topZone.Top + 3), new Point(_topSplitX, topZone.Bottom - 3));
                }

                if (topH >= 15.0)
                {
                    string topText = (_activeDrag == DragTarget.TopLR || _hoverTarget == DragTarget.TopLR)
                        ? string.Format("{0}|{1}", _topLRPct, 100 - _topLRPct)
                        : string.Format("TOP {0}%", _topPct);
                    DrawMicroBadge(dc, topText,
                        new Point(topZone.Left + topZone.Width * 0.5, topZone.Top + topZone.Height * 0.5),
                        pillBg, Color.FromArgb(145, accentTop.R, accentTop.G, accentTop.B), accentTop, 8.8, ppd);
                }
            }

            if (_mode == LayoutMode.SplitRows)
            {
                // --- SPLIT ROWS: MID ZONE TILES ---
                double midTop = _availTopY + gapV;
                double midBot = _splitDivY - gapV * 0.6;
                if (midBot - midTop >= 6)
                {
                    DrawKomaSplitBand(dc, workRect, midTop, midBot, _midSplitX, gapV, tileRadius,
                        accentMid, komaInkFrame, DragTarget.MidLR, _midLRPct, pillBg, pillBorder, mutedFg, ppd);
                }

                // --- SPLIT ROWS: BOT ZONE TILES ---
                double botTop = _splitDivY + gapV * 0.6;
                double botBot = _availBotY - gapV;
                if (botBot - botTop >= 6)
                {
                    DrawKomaSplitBand(dc, workRect, botTop, botBot, _botSplitX, gapV, tileRadius,
                        accentBot, komaInkFrame, DragTarget.BotLR, _botLRPct, pillBg, pillBorder, mutedFg, ppd);
                }

                // --- HORIZONTAL MID/BOT SPLIT DIVIDER ---
                bool splitDivActive = _enabled && (_hoverTarget == DragTarget.SplitDivider || _activeDrag == DragTarget.SplitDivider);
                Color splitColor = splitDivActive ? accentMid : neutralLine;
                Pen splitDivPen = new Pen(new SolidColorBrush(splitColor), splitDivActive ? 2.1 : 1.2);
                dc.DrawLine(splitDivPen, new Point(workRect.Left + 2, _splitDivY), new Point(workRect.Right - 2, _splitDivY));
                if (_enabled)
                {
                    DrawGrabPillHorizontal(dc, workRect.Left + workRect.Width * 0.5, _splitDivY, splitColor, splitDivActive);
                }
            }
            else
            {
                // --- SINGLE ROW: FULL-HEIGHT MAIN BAND (LEFT | RIGHT) ---
                double mainTop = _availTopY + gapV;
                double mainBot = _availBotY - gapV;
                if (mainBot - mainTop >= 8)
                {
                    DrawKomaSplitBand(dc, workRect, mainTop, mainBot, _midSplitX, gapV, tileRadius,
                        accentMid, komaInkFrame, DragTarget.MidLR, _midLRPct, pillBg, pillBorder, mutedFg, ppd);
                }
            }

            // --- HORIZONTAL TOP SAFE DIVIDER ---
            if (_topPct > 0 || (_enabled && (_hoverTarget == DragTarget.TopDivider || _activeDrag == DragTarget.TopDivider)))
            {
                bool topDivActive = _enabled && (_hoverTarget == DragTarget.TopDivider || _activeDrag == DragTarget.TopDivider);
                Pen topDivPen = new Pen(new SolidColorBrush(accentTop), topDivActive ? 2.1 : 1.3);
                dc.DrawLine(topDivPen, new Point(workRect.Left, _topDivY), new Point(workRect.Right, _topDivY));
                if (_enabled)
                {
                    DrawGrabPillHorizontal(dc, workRect.Left + workRect.Width * 0.5, _topDivY, accentTop, topDivActive);
                }
            }

            // Subtle architectural manga outer frame hairline inside workRect
            dc.DrawRectangle(null,
                new Pen(new SolidColorBrush(Color.FromArgb((byte)(_isDark ? 70 : 52), komaInkFrame.R, komaInkFrame.G, komaInkFrame.B)), 0.8),
                new Rect(workRect.Left + 0.5, workRect.Top + 0.5, Math.Max(1, workRect.Width - 1), Math.Max(1, workRect.Height - 1)));

            // Simulated Windows taskbar strip at bottom
            Rect tbRect = new Rect(_screenRect.Left, _screenRect.Bottom - taskbarH, _screenRect.Width, taskbarH);
            dc.DrawRectangle(new SolidColorBrush(_isDark ? Color.FromRgb(30, 33, 42) : Color.FromRgb(228, 224, 216)), null, tbRect);

            // Active live drag floating indicator
            if (_enabled && _activeDrag != DragTarget.None)
            {
                string dragText = "";
                Color dragAccent = accentTop;
                if (_activeDrag == DragTarget.TopDivider)
                {
                    dragText = string.Format("顶部 {0}%", _topPct);
                    dragAccent = accentTop;
                }
                else if (_activeDrag == DragTarget.SplitDivider)
                {
                    dragText = string.Format("中/下 {0}/{1}", _splitPct, 100 - _splitPct);
                    dragAccent = accentMid;
                }
                else if (_activeDrag == DragTarget.TopLR)
                {
                    dragText = string.Format("顶部 {0}|{1}", _topLRPct, 100 - _topLRPct);
                    dragAccent = accentTop;
                }
                else if (_activeDrag == DragTarget.MidLR)
                {
                    dragText = (_mode == LayoutMode.SingleRow)
                        ? string.Format("左右 {0}|{1}", _midLRPct, 100 - _midLRPct)
                        : string.Format("中区 {0}|{1}", _midLRPct, 100 - _midLRPct);
                    dragAccent = accentMid;
                }
                else if (_activeDrag == DragTarget.BotLR)
                {
                    dragText = string.Format("下区 {0}|{1}", _botLRPct, 100 - _botLRPct);
                    dragAccent = accentBot;
                }

                DrawMicroBadge(dc, dragText,
                    new Point(_screenRect.Left + _screenRect.Width * 0.5, _screenRect.Bottom - 16),
                    _isDark ? Color.FromArgb(245, 243, 244, 246) : Color.FromArgb(245, 24, 24, 27),
                    dragAccent,
                    _isDark ? Color.FromRgb(14, 15, 18) : Color.FromRgb(250, 249, 246),
                    9.0, ppd);
            }

            // Disabled overlay badge when this screen is OFF
            if (!_enabled)
            {
                Color scrimCol = _isDark ? Color.FromArgb(196, 14, 15, 18) : Color.FromArgb(196, 244, 242, 238);
                dc.DrawRectangle(new SolidColorBrush(scrimCol), null, _screenRect);

                double cx = _screenRect.Left + _screenRect.Width * 0.5;
                double cy = _screenRect.Top + _screenRect.Height * 0.5;
                DrawDisabledBadge(dc, cx, cy, _screenRect.Width - 10, ppd);
            }

            dc.Pop(); // pop screen clip
        }

        private void DrawKomaSplitBand(
            DrawingContext dc, Rect workRect, double bandTop, double bandBot, double splitX,
            double gapV, double tileRadius, Color accent, Color inkFrame, DragTarget target,
            int lrPct, Color pillBg, Color pillBorder, Color mutedFg, double ppd)
        {
            double leftW = Math.Max(4, (splitX - workRect.Left) - gapV * 1.45);
            double rightX = splitX + gapV * 0.55;
            double rightW = Math.Max(4, workRect.Right - gapV - rightX);

            Rect rectL = new Rect(workRect.Left + gapV, bandTop, leftW, bandBot - bandTop);
            Rect rectR = new Rect(rightX, bandTop, rightW, bandBot - bandTop);

            Brush tileBg = new SolidColorBrush(Color.FromArgb((byte)(_isDark ? 34 : 24), accent.R, accent.G, accent.B));
            // Crisp manga-panel ink border tinted subtly by band accent
            Color borderCol = Color.FromArgb((byte)(_isDark ? 128 : 112),
                (byte)((accent.R * 2 + inkFrame.R) / 3),
                (byte)((accent.G * 2 + inkFrame.G) / 3),
                (byte)((accent.B * 2 + inkFrame.B) / 3));
            Pen tileBorder = new Pen(new SolidColorBrush(borderCol), 1.0);

            dc.DrawRoundedRectangle(tileBg, tileBorder, rectL, tileRadius, tileRadius);
            dc.DrawRoundedRectangle(tileBg, tileBorder, rectR, tileRadius, tileRadius);

            bool lrActive = _enabled && (_hoverTarget == target || _activeDrag == target);
            Pen divPen = new Pen(
                new SolidColorBrush(Color.FromArgb((byte)(lrActive ? 255 : 155), accent.R, accent.G, accent.B)),
                lrActive ? 2.0 : 1.1);
            dc.DrawLine(divPen, new Point(splitX, bandTop + 2), new Point(splitX, bandBot - 2));

            if (_enabled)
            {
                DrawGrabPillVertical(dc, splitX, (bandTop + bandBot) * 0.5, accent, lrActive);
            }

            if (bandBot - bandTop >= 20)
            {
                DrawMicroBadge(dc, string.Format("{0}|{1}", lrPct, 100 - lrPct),
                    new Point(workRect.Left + workRect.Width * 0.5, (bandTop + bandBot) * 0.5),
                    pillBg, pillBorder, lrActive ? accent : mutedFg, 8.8, ppd);
            }
        }

        private void DrawDisabledBadge(DrawingContext dc, double cx, double cy, double maxW, double ppd)
        {
            Typeface tfMed = new Typeface(Themes.AppFontFamily, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);
            Typeface tfReg = new Typeface(Themes.AppFontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

            Color fgMain = _isDark ? Color.FromRgb(244, 245, 247) : Color.FromRgb(24, 24, 27);
            Color fgSub = _isDark ? Color.FromRgb(142, 150, 164) : Color.FromRgb(110, 106, 99);
            Color cardBg = _isDark ? Color.FromArgb(242, 24, 27, 34) : Color.FromArgb(245, 255, 255, 255);
            Color cardBorder = _isDark ? Color.FromRgb(54, 59, 72) : Color.FromRgb(218, 213, 204);

            FormattedText ft1 = new FormattedText("此屏暂未启用", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                tfMed, 10.5, new SolidColorBrush(fgMain), null, TextFormattingMode.Ideal, ppd);
            FormattedText ft2 = new FormattedText("打开右上开关生效", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                tfReg, 9.0, new SolidColorBrush(fgSub), null, TextFormattingMode.Ideal, ppd);

            double bw = Math.Min(maxW, Math.Max(ft1.Width, ft2.Width) + 14);
            double bh = ft1.Height + ft2.Height + 11;
            Rect box = new Rect(cx - bw * 0.5, cy - bh * 0.5, bw, bh);

            dc.DrawRoundedRectangle(new SolidColorBrush(cardBg), new Pen(new SolidColorBrush(cardBorder), 1.0), box, 7, 7);
            dc.DrawText(ft1, new Point(cx - ft1.Width * 0.5, box.Top + 4.5));
            dc.DrawText(ft2, new Point(cx - ft2.Width * 0.5, box.Top + 4.5 + ft1.Height + 1.5));
        }

        private void DrawGrabPillHorizontal(DrawingContext dc, double cx, double cy, Color color, bool active)
        {
            double pw = active ? 22 : 16;
            double ph = active ? 4.0 : 3.0;
            dc.DrawRoundedRectangle(new SolidColorBrush(color), null,
                new Rect(cx - pw * 0.5, cy - ph * 0.5, pw, ph), ph * 0.5, ph * 0.5);
        }

        private void DrawGrabPillVertical(DrawingContext dc, double cx, double cy, Color color, bool active)
        {
            double pw = active ? 4.0 : 2.8;
            double ph = active ? 16 : 11;
            dc.DrawRoundedRectangle(new SolidColorBrush(color), null,
                new Rect(cx - pw * 0.5, cy - ph * 0.5, pw, ph), pw * 0.5, pw * 0.5);
        }

        private void DrawMicroBadge(DrawingContext dc, string text, Point center, Color bg, Color border, Color fg, double fontSize, double ppd)
        {
            Typeface tf = new Typeface(Themes.AppFontFamily, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);
            FormattedText ft = new FormattedText(
                text,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                tf,
                fontSize,
                new SolidColorBrush(fg),
                null,
                TextFormattingMode.Ideal,
                ppd);

            double bw = ft.Width + 8;
            double bh = ft.Height + 2.5;
            Rect r = new Rect(center.X - bw * 0.5, center.Y - bh * 0.5, bw, bh);
            dc.DrawRoundedRectangle(new SolidColorBrush(bg), new Pen(new SolidColorBrush(border), 0.75), r, bh * 0.5, bh * 0.5);
            dc.DrawText(ft, new Point(r.Left + 4, r.Top + 1.1));
        }

        private DragTarget HitTestDivider(Point p)
        {
            if (!_enabled || _screenRect.IsEmpty) return DragTarget.None;
            Rect expanded = new Rect(_screenRect.Left - 4, _screenRect.Top - 4, _screenRect.Width + 8, _screenRect.Height + 8);
            if (!expanded.Contains(p)) return DragTarget.None;

            const double tol = 7.5;

            if (Math.Abs(p.Y - _topDivY) <= tol)
                return DragTarget.TopDivider;

            if (_mode == LayoutMode.SplitRows)
            {
                if (Math.Abs(p.Y - _splitDivY) <= tol)
                    return DragTarget.SplitDivider;

                if (p.Y >= _screenRect.Top && p.Y < _topDivY - 3 && (_topDivY - _screenRect.Top) >= 14)
                {
                    if (Math.Abs(p.X - _topSplitX) <= tol + 2)
                        return DragTarget.TopLR;
                }
                else if (p.Y > _topDivY + 3 && p.Y < _splitDivY - 3)
                {
                    if (Math.Abs(p.X - _midSplitX) <= tol + 2)
                        return DragTarget.MidLR;
                }
                else if (p.Y > _splitDivY + 3 && p.Y <= _availBotY)
                {
                    if (Math.Abs(p.X - _botSplitX) <= tol + 2)
                        return DragTarget.BotLR;
                }
            }
            else
            {
                if (p.Y > _topDivY + 3 && p.Y <= _availBotY)
                {
                    if (Math.Abs(p.X - _midSplitX) <= tol + 3)
                        return DragTarget.MidLR;
                }
            }

            return DragTarget.None;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_enabled) return;

            Point p = e.GetPosition(this);
            if (_activeDrag != DragTarget.None)
            {
                ApplyDragPoint(p, false);
                return;
            }

            DragTarget hit = HitTestDivider(p);
            if (hit != _hoverTarget)
            {
                _hoverTarget = hit;
                UpdateCursorForTarget(hit);
                InvalidateVisual();
            }
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            if (!_enabled) return;

            Point p = e.GetPosition(this);
            DragTarget hit = HitTestDivider(p);
            if (hit != DragTarget.None)
            {
                _activeDrag = hit;
                _hoverTarget = hit;
                CaptureMouse();
                UpdateCursorForTarget(hit);
                ApplyDragPoint(p, false);
                e.Handled = true;
            }
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (_activeDrag != DragTarget.None)
            {
                Point p = e.GetPosition(this);
                ApplyDragPoint(p, true);
                _activeDrag = DragTarget.None;
                ReleaseMouseCapture();
                _hoverTarget = HitTestDivider(p);
                UpdateCursorForTarget(_hoverTarget);
                InvalidateVisual();
                e.Handled = true;
            }
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            if (_activeDrag == DragTarget.None && _hoverTarget != DragTarget.None)
            {
                _hoverTarget = DragTarget.None;
                Cursor = Cursors.Arrow;
                InvalidateVisual();
            }
        }

        private void UpdateCursorForTarget(DragTarget t)
        {
            if (t == DragTarget.TopDivider || t == DragTarget.SplitDivider)
            {
                Cursor = Cursors.SizeNS;
            }
            else if (t == DragTarget.TopLR || t == DragTarget.MidLR || t == DragTarget.BotLR)
            {
                Cursor = Cursors.SizeWE;
            }
            else
            {
                Cursor = Cursors.Arrow;
            }
        }

        private void ApplyDragPoint(Point p, bool isCommit)
        {
            double workH = Math.Max(20, _screenRect.Height - 3.5);
            double workW = Math.Max(20, _screenRect.Width);

            string key = null;
            int val = 0;

            if (_activeDrag == DragTarget.TopDivider)
            {
                double pct = ((p.Y - _screenRect.Top) / workH) * 100.0;
                val = Clamp((int)Math.Round(pct), 0, 50);
                _topPct = val;
                key = "top";
            }
            else if (_activeDrag == DragTarget.SplitDivider)
            {
                double availH = Math.Max(12, _availBotY - _availTopY);
                double pct = ((p.Y - _availTopY) / availH) * 100.0;
                val = Clamp((int)Math.Round(pct), 30, 70);
                _splitPct = val;
                key = "split";
            }
            else if (_activeDrag == DragTarget.TopLR)
            {
                double pct = ((p.X - _screenRect.Left) / workW) * 100.0;
                val = Clamp((int)Math.Round(pct), 15, 85);
                _topLRPct = val;
                key = "toplr";
            }
            else if (_activeDrag == DragTarget.MidLR)
            {
                double pct = ((p.X - _screenRect.Left) / workW) * 100.0;
                val = Clamp((int)Math.Round(pct), 15, 85);
                _midLRPct = val;
                key = "midlr";
            }
            else if (_activeDrag == DragTarget.BotLR)
            {
                double pct = ((p.X - _screenRect.Left) / workW) * 100.0;
                val = Clamp((int)Math.Round(pct), 15, 85);
                _botLRPct = val;
                key = "botlr";
            }

            InvalidateVisual();

            if (key != null && ValueChanged != null)
            {
                ValueChanged(key, val, isCommit);
            }
        }

        private static int Clamp(int v, int min, int max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
