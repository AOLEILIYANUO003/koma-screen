using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Koma
{
    internal static class OverlayWin32
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;
        public const uint SWP_NOOWNERZORDER = 0x0200;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(
            IntPtr hWnd, IntPtr hWndInsertAfter,
            int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromRect(ref RECT lprc, uint dwFlags);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        public static void MakeClickThrough(Window window)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            exStyle |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);
        }

        public static double GetScaleForPhysicalRect(int x, int y, int w, int h)
        {
            try
            {
                RECT rc = new RECT();
                rc.Left = x;
                rc.Top = y;
                rc.Right = x + Math.Max(1, w);
                rc.Bottom = y + Math.Max(1, h);
                IntPtr hMon = MonitorFromRect(ref rc, 2); // MONITOR_DEFAULTTONEAREST
                if (hMon != IntPtr.Zero)
                {
                    uint dx;
                    uint dy;
                    if (GetDpiForMonitor(hMon, 0, out dx, out dy) == 0 && dx >= 72)
                    {
                        return dx / 96.0;
                    }
                }
            }
            catch
            {
                // Fallback for older Windows
            }
            return 1.0;
        }

        public static void PositionWindowPhysical(Window win, int x, int y, int w, int h)
        {
            if (w < 4) w = 4;
            if (h < 4) h = 4;

            double scale = GetScaleForPhysicalRect(x, y, w, h);
            win.Width = w / scale;
            win.Height = h / scale;

            if (!win.IsVisible)
            {
                win.Left = x / scale;
                win.Top = y / scale;
                win.Show();
            }

            IntPtr hwnd = new WindowInteropHelper(win).Handle;
            if (hwnd != IntPtr.Zero)
            {
                SetWindowPos(hwnd, HWND_TOPMOST, x, y, w, h, SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_NOOWNERZORDER);
                SetWindowPos(hwnd, HWND_TOPMOST, x, y, w, h, SWP_NOACTIVATE | SWP_NOOWNERZORDER);
            }
        }
    }

    public class SnapOverlayWindow : Window
    {
        private Border _glassCard;
        private Border _pillBadge;
        private TextBlock _badgeIconText;
        private TextBlock _badgeTitleText;
        private IntPtr _hwnd = IntPtr.Zero;

        public event Action<IntPtr> HandleReady;

        public IntPtr Handle
        {
            get { return _hwnd; }
        }

        public SnapOverlayWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowActivated = false;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            IsHitTestVisible = false;
            Width = 200;
            Height = 200;
            FontFamily = Themes.AppFontFamily;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            TextOptions.SetTextHintingMode(this, TextHintingMode.Auto);

            Grid root = new Grid();
            root.Margin = new Thickness(3);

            _glassCard = new Border();
            _glassCard.CornerRadius = new CornerRadius(14);
            _glassCard.BorderThickness = new Thickness(2);
            _glassCard.SnapsToDevicePixels = true;

            _pillBadge = new Border();
            _pillBadge.CornerRadius = new CornerRadius(18);
            _pillBadge.Padding = new Thickness(16, 8, 16, 8);
            _pillBadge.HorizontalAlignment = HorizontalAlignment.Center;
            _pillBadge.VerticalAlignment = VerticalAlignment.Center;
            _pillBadge.BorderThickness = new Thickness(1);

            DropShadowEffect shadow = new DropShadowEffect();
            shadow.BlurRadius = 18;
            shadow.ShadowDepth = 3;
            shadow.Opacity = 0.18;
            shadow.Color = Colors.Black;
            _pillBadge.Effect = shadow;

            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            sp.VerticalAlignment = VerticalAlignment.Center;

            _badgeIconText = new TextBlock();
            _badgeIconText.FontSize = 14;
            _badgeIconText.FontWeight = FontWeights.Medium;
            _badgeIconText.Margin = new Thickness(0, 0, 7, 0);
            _badgeIconText.VerticalAlignment = VerticalAlignment.Center;

            _badgeTitleText = new TextBlock();
            _badgeTitleText.FontFamily = Themes.AppFontFamily;
            _badgeTitleText.FontSize = 14;
            _badgeTitleText.FontWeight = FontWeights.Medium;
            _badgeTitleText.VerticalAlignment = VerticalAlignment.Center;

            sp.Children.Add(_badgeIconText);
            sp.Children.Add(_badgeTitleText);
            _pillBadge.Child = sp;

            _glassCard.Child = _pillBadge;
            root.Children.Add(_glassCard);
            Content = root;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hwnd = new WindowInteropHelper(this).Handle;
            OverlayWin32.MakeClickThrough(this);
            if (HandleReady != null)
            {
                HandleReady(_hwnd);
            }
        }

        public void UpdatePreview(SnapPreviewEventArgs args, bool isDark)
        {
            if (args == null || !args.Visible || args.Box == null || args.Box.W < 20 || args.Box.H < 20)
            {
                if (IsVisible) Hide();
                return;
            }

            Color accent = ResolveZoneAccent(args.ZoneName, isDark);

            _glassCard.Background = new SolidColorBrush(Color.FromArgb((byte)(isDark ? 46 : 36), accent.R, accent.G, accent.B));
            _glassCard.BorderBrush = new SolidColorBrush(Color.FromArgb(228, accent.R, accent.G, accent.B));

            if (isDark)
            {
                _pillBadge.Background = new SolidColorBrush(Color.FromArgb(240, 22, 24, 29));
                _pillBadge.BorderBrush = new SolidColorBrush(Color.FromArgb(185, accent.R, accent.G, accent.B));
                _badgeTitleText.Foreground = new SolidColorBrush(Color.FromRgb(243, 244, 246));
            }
            else
            {
                _pillBadge.Background = new SolidColorBrush(Color.FromArgb(245, 255, 255, 255));
                _pillBadge.BorderBrush = new SolidColorBrush(Color.FromArgb(170, accent.R, accent.G, accent.B));
                _badgeTitleText.Foreground = new SolidColorBrush(Color.FromRgb(22, 22, 24));
            }

            _badgeIconText.Foreground = new SolidColorBrush(accent);
            _badgeIconText.Text = string.IsNullOrEmpty(args.BadgeIcon) ? "◧" : args.BadgeIcon;
            _badgeTitleText.Text = string.IsNullOrEmpty(args.Title) ? "Koma 分镜吸附" : args.Title;

            OverlayWin32.PositionWindowPhysical(this, args.Box.X, args.Box.Y, args.Box.W, args.Box.H);
        }

        private static Color ResolveZoneAccent(string zoneName, bool isDark)
        {
            string z = (zoneName ?? "").ToLowerInvariant();
            if (z.StartsWith("top"))
                return isDark ? Color.FromRgb(240, 106, 67) : Color.FromRgb(217, 93, 57);
            if (z.StartsWith("bot"))
                return isDark ? Color.FromRgb(52, 211, 153) : Color.FromRgb(16, 185, 129);
            return isDark ? Color.FromRgb(96, 165, 250) : Color.FromRgb(37, 99, 235);
        }
    }

    public class LayoutOverlayWindow : Window
    {
        private Canvas _canvas;
        private IntPtr _hwnd = IntPtr.Zero;
        private ZoneRects _lastZones;
        private ScreenProfile _lastProfile;
        private MonitorDescriptor _lastMonitor;
        private bool _lastDark;

        public event Action<IntPtr> HandleReady;

        public IntPtr Handle
        {
            get { return _hwnd; }
        }

        public LayoutOverlayWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowActivated = false;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            IsHitTestVisible = false;
            Width = 300;
            Height = 400;
            FontFamily = Themes.AppFontFamily;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            TextOptions.SetTextHintingMode(this, TextHintingMode.Auto);

            _canvas = new Canvas();
            _canvas.IsHitTestVisible = false;
            _canvas.Background = Brushes.Transparent;
            Content = _canvas;

            SizeChanged += delegate
            {
                if (IsVisible && _lastZones != null && _lastProfile != null)
                {
                    RenderGuideLines();
                }
            };
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hwnd = new WindowInteropHelper(this).Handle;
            OverlayWin32.MakeClickThrough(this);
            if (HandleReady != null)
            {
                HandleReady(_hwnd);
            }
        }

        public void ShowLayout(ZoneRects zones, ScreenProfile profile, MonitorDescriptor monitor, bool isDark)
        {
            if (zones == null || profile == null || !profile.Enabled || zones.MonW < 100 || zones.MonH < 100)
            {
                HideLayout();
                return;
            }

            _lastZones = zones;
            _lastProfile = profile;
            _lastMonitor = monitor;
            _lastDark = isDark;

            OverlayWin32.PositionWindowPhysical(this, zones.MonL, zones.MonT, zones.MonW, zones.MonH);
            RenderGuideLines();
        }

        public void HideLayout()
        {
            if (IsVisible) Hide();
        }

        private void RenderGuideLines()
        {
            _canvas.Children.Clear();
            if (_lastZones == null || _lastProfile == null) return;

            double cw = ActualWidth;
            double ch = ActualHeight;
            if (cw < 40 || ch < 40)
            {
                cw = Width;
                ch = Height;
            }
            if (cw < 40 || ch < 40) return;

            ZoneRects z = _lastZones;
            ScreenProfile p = _lastProfile;

            double scaleY = ch / Math.Max(1.0, (double)z.MonH);

            Color accentTop = _lastDark ? Color.FromRgb(240, 106, 67) : Color.FromRgb(217, 93, 57);
            Color accentMid = _lastDark ? Color.FromRgb(96, 165, 250) : Color.FromRgb(37, 99, 235);
            Color accentBot = _lastDark ? Color.FromRgb(52, 211, 153) : Color.FromRgb(16, 185, 129);
            Color pillBg = _lastDark ? Color.FromArgb(234, 22, 24, 29) : Color.FromArgb(242, 255, 255, 255);
            Color pillFg = _lastDark ? Color.FromRgb(243, 244, 246) : Color.FromRgb(22, 22, 24);
            Color splitLineColor = _lastDark ? Color.FromArgb(205, 156, 163, 175) : Color.FromArgb(205, 90, 86, 80);

            double topH = z.TopPx * scaleY;
            double availTopY = (z.Main.Y - z.MonT) * scaleY;
            double splitY = (z.SplitY - z.MonT) * scaleY;
            double botLimitY = (z.BottomLimit - z.MonT) * scaleY;

            // Subtle Koma outer screen frame border
            Border frameOutline = new Border();
            frameOutline.Width = cw;
            frameOutline.Height = Math.Max(20, botLimitY);
            frameOutline.BorderThickness = new Thickness(2);
            frameOutline.BorderBrush = new SolidColorBrush(Color.FromArgb((byte)(_lastDark ? 72 : 55), accentMid.R, accentMid.G, accentMid.B));
            Canvas.SetLeft(frameOutline, 0);
            Canvas.SetTop(frameOutline, 0);
            _canvas.Children.Add(frameOutline);

            // 1. Top Safe Zone Frosted Sheet (if TopPct > 0)
            if (topH >= 2)
            {
                Border topSheet = new Border();
                topSheet.Width = cw;
                topSheet.Height = topH;
                topSheet.Background = new SolidColorBrush(Color.FromArgb((byte)(_lastDark ? 42 : 34), accentTop.R, accentTop.G, accentTop.B));
                topSheet.BorderBrush = new SolidColorBrush(Color.FromArgb(225, accentTop.R, accentTop.G, accentTop.B));
                topSheet.BorderThickness = new Thickness(0, 0, 0, 2);
                Canvas.SetLeft(topSheet, 0);
                Canvas.SetTop(topSheet, 0);
                _canvas.Children.Add(topSheet);

                if (p.Mode == LayoutMode.SplitRows && p.TopPct >= 8)
                {
                    double topSplitX = cw * (p.TopLRPct / 100.0);
                    AddDashedVLine(topSplitX, 8, Math.Max(12, topH - 8), accentTop);
                    if (topH >= 70)
                    {
                        AddFloatingPill(
                            string.Format("{0} | {1}", p.TopLRPct, 100 - p.TopLRPct),
                            topSplitX, topH * 0.72, cw, pillBg, accentTop, pillFg, 11);
                    }
                }

                string monTag = (_lastMonitor != null) ? string.Format("显示器 {0} · ", _lastMonitor.DisplayNumber) : "";
                string topBadge = string.Format("{0}TOP SAFE · {1}% · {2}px", monTag, p.TopPct, z.TopPx);
                AddFloatingPill(topBadge, cw * 0.5, Math.Max(22, topH * 0.38), cw, pillBg, accentTop, pillFg, 12);
            }

            if (p.Mode == LayoutMode.SplitRows)
            {
                // 2. Mid / Bot Horizontal Hairline Divider
                Line hLine = new Line();
                hLine.X1 = 12;
                hLine.X2 = Math.Max(16, cw - 12);
                hLine.Y1 = splitY;
                hLine.Y2 = splitY;
                hLine.Stroke = new SolidColorBrush(splitLineColor);
                hLine.StrokeThickness = 1.6;
                hLine.StrokeDashArray = new DoubleCollection(new double[] { 6, 4 });
                _canvas.Children.Add(hLine);

                AddFloatingPill(
                    string.Format("中 / 下  {0} : {1}", p.SplitPct, 100 - p.SplitPct),
                    cw * 0.5, splitY, cw, pillBg, splitLineColor, pillFg, 11.5);

                // 3. Mid Zone LR Vertical Divider
                double midSplitX = cw * (p.MidLRPct / 100.0);
                if (splitY - availTopY > 24)
                {
                    AddDashedVLine(midSplitX, availTopY + 10, splitY - 10, accentMid);
                    AddFloatingPill(
                        string.Format("中区  {0} | {1}", p.MidLRPct, 100 - p.MidLRPct),
                        midSplitX, (availTopY + splitY) * 0.5, cw, pillBg, accentMid, pillFg, 11.5);
                }

                // 4. Bot Zone LR Vertical Divider
                double botSplitX = cw * (p.BotLRPct / 100.0);
                if (botLimitY - splitY > 24)
                {
                    AddDashedVLine(botSplitX, splitY + 10, botLimitY - 10, accentBot);
                    AddFloatingPill(
                        string.Format("下区  {0} | {1}", p.BotLRPct, 100 - p.BotLRPct),
                        botSplitX, (splitY + botLimitY) * 0.5, cw, pillBg, accentBot, pillFg, 11.5);
                }
            }
            else
            {
                // SingleRow: full-height vertical LR divider using MidLRPct
                double mainSplitX = cw * (p.MidLRPct / 100.0);
                if (botLimitY - availTopY > 30)
                {
                    AddDashedVLine(mainSplitX, availTopY + 12, botLimitY - 12, accentMid);
                    string monPrefix = (_lastMonitor != null && topH < 2)
                        ? string.Format("显示器 {0} · 单层分栏  ", _lastMonitor.DisplayNumber)
                        : "单层分栏  ";
                    AddFloatingPill(
                        string.Format("{0}{1} | {2}", monPrefix, p.MidLRPct, 100 - p.MidLRPct),
                        mainSplitX, (availTopY + botLimitY) * 0.5, cw, pillBg, accentMid, pillFg, 12);
                }
            }
        }

        private void AddDashedVLine(double x, double y1, double y2, Color color)
        {
            Line vLine = new Line();
            vLine.X1 = x;
            vLine.X2 = x;
            vLine.Y1 = y1;
            vLine.Y2 = y2;
            vLine.Stroke = new SolidColorBrush(Color.FromArgb(205, color.R, color.G, color.B));
            vLine.StrokeThickness = 1.6;
            vLine.StrokeDashArray = new DoubleCollection(new double[] { 5, 4 });
            _canvas.Children.Add(vLine);
        }

        private void AddFloatingPill(string text, double cx, double cy, double canvasWidth, Color bg, Color border, Color fg, double fontSize)
        {
            Border pill = new Border();
            pill.CornerRadius = new CornerRadius(13);
            pill.Padding = new Thickness(12, 4, 12, 4);
            pill.Background = new SolidColorBrush(bg);
            pill.BorderBrush = new SolidColorBrush(Color.FromArgb(190, border.R, border.G, border.B));
            pill.BorderThickness = new Thickness(1.1);

            DropShadowEffect sh = new DropShadowEffect();
            sh.BlurRadius = 10;
            sh.ShadowDepth = 2;
            sh.Opacity = 0.14;
            sh.Color = Colors.Black;
            pill.Effect = sh;

            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontFamily = Themes.AppFontFamily;
            Themes.ApplyTabularFigures(tb);
            tb.FontSize = fontSize + 0.5;
            tb.FontWeight = FontWeights.Medium;
            tb.Foreground = new SolidColorBrush(fg);
            pill.Child = tb;

            pill.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Size sz = pill.DesiredSize;
            double maxLeft = Math.Max(8, canvasWidth - sz.Width - 8);
            double left = Math.Max(8, Math.Min(maxLeft, cx - sz.Width * 0.5));
            double top = Math.Max(6, cy - sz.Height * 0.5);
            Canvas.SetLeft(pill, left);
            Canvas.SetTop(pill, top);
            _canvas.Children.Add(pill);
        }
    }
}
