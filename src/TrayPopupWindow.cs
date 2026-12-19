using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Koma
{
    public class TrayPopupWindow : Window
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private readonly KomaController _controller;
        private IList<MonitorDescriptor> _demoMonitorsOverride;
        private bool _isDark;
        private bool _demoKeepOpen;
        private bool _allowRealClose;
        private bool _isRebuilding;
        private DateTime _lastDismissUtc = DateTime.MinValue;
        private IntPtr _hwnd = IntPtr.Zero;

        private Border _cardBorder;
        private DropShadowEffect _cardShadow;
        private Ellipse _hdrBadgeDot;
        private TextBlock _hdrBadgeText;
        private StackPanel _screensPanel;
        private Path _themeIconPath;
        private TextBlock _themeMenuText;

        public event Action<IntPtr> HandleReady;
        public event Action OpenPanelRequested;
        public event Action OpenGuideRequested;
        public event Action ToggleThemeRequested;
        public event Action RefreshMonitorsRequested;
        public event Action<string, bool> ScreenToggled;
        public event Action ExitRequested;
        public event Action PopupHidden;

        public IntPtr Handle
        {
            get { return _hwnd; }
        }

        public TrayPopupWindow(KomaController controller, bool initialDark)
        {
            _controller = controller;
            _isDark = initialDark;

            Title = "Koma 托盘菜单";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Width = 316; // 288 card + 14*2 shadow margin
            SizeToContent = SizeToContent.Height;
            FontFamily = Themes.AppFontFamily;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            TextOptions.SetTextHintingMode(this, TextHintingMode.Auto);

            Content = BuildVisualTree();

            Deactivated += OnPopupDeactivated;
            PreviewKeyDown += OnPopupPreviewKeyDown;
            Closing += OnPopupClosing;
        }

        public void SetDemoMonitorsOverride(IList<MonitorDescriptor> demoMonitors)
        {
            _demoMonitorsOverride = demoMonitors;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hwnd = new WindowInteropHelper(this).Handle;
            if (HandleReady != null)
            {
                HandleReady(_hwnd);
            }
        }

        public void SetThemeState(bool isDark)
        {
            _isDark = isDark;
            if (_cardShadow != null)
            {
                _cardShadow.Opacity = isDark ? 0.44 : 0.16;
            }
            UpdateThemeRowVisual();
            RefreshContent();
        }

        public void ShowAtCursor()
        {
            if (IsVisible)
            {
                Dismiss();
                return;
            }
            if ((DateTime.UtcNow - _lastDismissUtc).TotalMilliseconds < 180)
            {
                return;
            }

            _demoKeepOpen = false;
            RefreshContent();

            POINT pt;
            if (!GetCursorPos(out pt))
            {
                pt.X = 1000;
                pt.Y = 900;
            }

            double scale = 1.0;
            RECT workRc = new RECT();
            workRc.Left = 0;
            workRc.Top = 0;
            workRc.Right = (int)SystemParameters.PrimaryScreenWidth;
            workRc.Bottom = (int)SystemParameters.PrimaryScreenHeight;

            try
            {
                IntPtr hMon = MonitorFromPoint(pt, 2); // MONITOR_DEFAULTTONEAREST
                if (hMon != IntPtr.Zero)
                {
                    uint dx;
                    uint dy;
                    if (GetDpiForMonitor(hMon, 0, out dx, out dy) == 0 && dx >= 72)
                    {
                        scale = dx / 96.0;
                    }
                    MONITORINFO mi = new MONITORINFO();
                    mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                    if (GetMonitorInfo(hMon, ref mi))
                    {
                        workRc = mi.rcWork;
                    }
                }
            }
            catch { }

            // Measure height accurately before positioning
            Show();
            UpdateLayout();

            double wDip = ActualWidth > 0 ? ActualWidth : Width;
            double hDip = ActualHeight > 0 ? ActualHeight : 340;
            double shadowPad = 14.0;

            double cursorXDip = pt.X / scale;
            double cursorYDip = pt.Y / scale;
            double workLeft = workRc.Left / scale;
            double workTop = workRc.Top / scale;
            double workRight = workRc.Right / scale;
            double workBottom = workRc.Bottom / scale;

            // Place cleanly above cursor (standard tray popover feel), shifted left if near right edge
            double desiredLeft = cursorXDip - (wDip * 0.5);
            double desiredTop = cursorYDip - hDip + shadowPad - 6;

            if (desiredTop + shadowPad < workTop + 6)
            {
                desiredTop = cursorYDip - shadowPad + 8;
            }

            double minLeft = workLeft - shadowPad + 8;
            double maxLeft = workRight - wDip + shadowPad - 8;
            double minTop = workTop - shadowPad + 8;
            double maxTop = workBottom - hDip + shadowPad - 8;

            if (desiredLeft < minLeft) desiredLeft = minLeft;
            if (desiredLeft > maxLeft) desiredLeft = maxLeft;
            if (desiredTop < minTop) desiredTop = minTop;
            if (desiredTop > maxTop) desiredTop = maxTop;

            Left = Math.Round(desiredLeft);
            Top = Math.Round(desiredTop);

            if (_hwnd != IntPtr.Zero)
            {
                SetForegroundWindow(_hwnd);
            }
            Activate();
            Focus();
        }

        public void ShowCenteredDemo()
        {
            _demoKeepOpen = true;
            RefreshContent();
            Show();
            UpdateLayout();

            Rect wa = SystemParameters.WorkArea;
            double w = ActualWidth > 0 ? ActualWidth : Width;
            double h = ActualHeight > 0 ? ActualHeight : 360;
            Left = Math.Round(wa.Left + (wa.Width - w) * 0.5);
            Top = Math.Round(wa.Top + (wa.Height - h) * 0.5);

            Activate();
            Focus();
        }

        public void Dismiss()
        {
            if (_demoKeepOpen) return;
            if (IsVisible)
            {
                _lastDismissUtc = DateTime.UtcNow;
                Hide();
                if (PopupHidden != null)
                {
                    PopupHidden();
                }
            }
        }

        private void OnPopupDeactivated(object sender, EventArgs e)
        {
            if (!_demoKeepOpen)
            {
                Dismiss();
            }
        }

        private void OnPopupPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (_demoKeepOpen)
                {
                    Application.Current.Shutdown(0);
                }
                else
                {
                    Dismiss();
                }
                e.Handled = true;
            }
        }

        private void OnPopupClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_allowRealClose && Application.Current != null && Application.Current.ShutdownMode == ShutdownMode.OnExplicitShutdown && !_demoKeepOpen)
            {
                e.Cancel = true;
                Hide();
            }
        }

        public void ForceCloseForIdle()
        {
            _allowRealClose = true;
            Close();
        }

        private UIElement BuildVisualTree()
        {
            Grid outer = new Grid();
            outer.Margin = new Thickness(14);

            _cardBorder = new Border();
            _cardBorder.CornerRadius = new CornerRadius(12);
            _cardBorder.BorderThickness = new Thickness(1);
            _cardBorder.Padding = new Thickness(7, 8, 7, 7);
            _cardBorder.SetResourceReference(Border.BackgroundProperty, "TrayPopupBg");
            _cardBorder.SetResourceReference(Border.BorderBrushProperty, "TrayPopupBorder");
            _cardBorder.SnapsToDevicePixels = true;

            _cardShadow = new DropShadowEffect();
            _cardShadow.BlurRadius = 22;
            _cardShadow.ShadowDepth = 6;
            _cardShadow.Opacity = _isDark ? 0.44 : 0.16;
            _cardShadow.Color = Colors.Black;
            _cardBorder.Effect = _cardShadow;

            StackPanel rootStack = new StackPanel();

            // 1. Compact Brand Header
            Grid hdr = new Grid();
            hdr.Margin = new Thickness(6, 2, 6, 8);
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel brandLeft = new StackPanel();
            brandLeft.Orientation = Orientation.Horizontal;
            brandLeft.VerticalAlignment = VerticalAlignment.Center;
            brandLeft.Children.Add(IconFactory.CreateBrandMark(20));

            TextBlock brandName = new TextBlock();
            brandName.Text = "Koma";
            brandName.FontSize = 14.5;
            brandName.FontWeight = FontWeights.SemiBold;
            brandName.Margin = new Thickness(8, 0, 0, 0);
            brandName.VerticalAlignment = VerticalAlignment.Center;
            brandName.SetResourceReference(TextBlock.ForegroundProperty, "InkPrimary");
            brandLeft.Children.Add(brandName);

            hdr.Children.Add(brandLeft);

            // Live enabled count pill
            Border badge = new Border();
            badge.CornerRadius = new CornerRadius(10);
            badge.Padding = new Thickness(7, 2.5, 8, 2.5);
            badge.VerticalAlignment = VerticalAlignment.Center;
            badge.SetResourceReference(Border.BackgroundProperty, "RecessedBg");

            StackPanel badgeSp = new StackPanel();
            badgeSp.Orientation = Orientation.Horizontal;
            badgeSp.VerticalAlignment = VerticalAlignment.Center;

            _hdrBadgeDot = new Ellipse();
            _hdrBadgeDot.Width = 6;
            _hdrBadgeDot.Height = 6;
            _hdrBadgeDot.Margin = new Thickness(0, 0, 5, 0);
            _hdrBadgeDot.VerticalAlignment = VerticalAlignment.Center;
            badgeSp.Children.Add(_hdrBadgeDot);

            _hdrBadgeText = new TextBlock();
            _hdrBadgeText.Text = "1/2 屏已启用";
            _hdrBadgeText.FontSize = 11;
            _hdrBadgeText.FontWeight = FontWeights.Medium;
            Themes.ApplyTabularFigures(_hdrBadgeText);
            _hdrBadgeText.VerticalAlignment = VerticalAlignment.Center;
            _hdrBadgeText.SetResourceReference(TextBlock.ForegroundProperty, "InkSecondary");
            badgeSp.Children.Add(_hdrBadgeText);

            badge.Child = badgeSp;
            Grid.SetColumn(badge, 1);
            hdr.Children.Add(badge);
            rootStack.Children.Add(hdr);

            // 2. Per-Screen Quick Toggle Rows
            _screensPanel = new StackPanel();
            _screensPanel.Margin = new Thickness(0, 0, 0, 2);
            rootStack.Children.Add(_screensPanel);

            rootStack.Children.Add(CreateHairlineSeparator());

            // 3. Action Menu Rows
            // Open Koma Panel
            rootStack.Children.Add(CreateMenuActionRow(
                "M 2,2 L 12,2 L 12,5.5 L 2,5.5 Z M 2,7.5 L 6.5,7.5 L 6.5,12 L 2,12 Z M 8,7.5 L 12,7.5 L 12,12 L 8,12 Z",
                "打开 Koma 分镜面板",
                "Win+Alt+S",
                false,
                delegate
                {
                    Dismiss();
                    if (OpenPanelRequested != null) OpenPanelRequested();
                }));

            // Guide & Shortcuts (Tab 2)
            rootStack.Children.Add(CreateMenuActionRow(
                "M 2,4 L 12,4 M 2,7.5 L 9.5,7.5 M 2,11 L 7.5,11",
                "快捷键与玩法指南",
                null,
                false,
                delegate
                {
                    Dismiss();
                    if (OpenGuideRequested != null) OpenGuideRequested();
                }));

            // Theme Toggle Row
            rootStack.Children.Add(CreateThemeToggleRow());

            // Refresh Monitor Topology
            rootStack.Children.Add(CreateMenuActionRow(
                "M 11.5,7 A 4.5,4.5 0 1 1 9.8,3.4 M 11.5,2.2 L 11.5,5 L 8.7,5",
                "刷新显示器拓扑",
                null,
                false,
                delegate
                {
                    if (RefreshMonitorsRequested != null) RefreshMonitorsRequested();
                    RefreshContent();
                }));

            rootStack.Children.Add(CreateHairlineSeparator());

            // 4. Exit Koma (warm vermilion hover highlight)
            rootStack.Children.Add(CreateMenuActionRow(
                "M 7,1.8 L 7,6.6 M 4.2,3.4 A 4.6,4.6 0 1 0 9.8,3.4",
                "退出 Koma（恢复屏幕工作区）",
                null,
                true,
                delegate
                {
                    Dismiss();
                    if (ExitRequested != null) ExitRequested();
                }));

            _cardBorder.Child = rootStack;
            outer.Children.Add(_cardBorder);
            return outer;
        }

        private UIElement CreateHairlineSeparator()
        {
            Border sep = new Border();
            sep.Height = 1;
            sep.Margin = new Thickness(7, 5, 7, 5);
            sep.SetResourceReference(Border.BackgroundProperty, "DividerLine");
            return sep;
        }

        private UIElement CreateMenuActionRow(string iconGeom, string title, string shortcutHint, bool isDanger, Action onClick)
        {
            Button btn = new Button();
            btn.SetResourceReference(StyleProperty, isDanger ? "TrayDangerItemButtonStyle" : "TrayMenuItemButtonStyle");

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Path icon = new Path();
            icon.Data = Geometry.Parse(iconGeom);
            icon.Width = 13;
            icon.Height = 13;
            icon.Stretch = Stretch.Uniform;
            icon.StrokeThickness = 1.45;
            icon.StrokeStartLineCap = PenLineCap.Round;
            icon.StrokeEndLineCap = PenLineCap.Round;
            icon.StrokeLineJoin = PenLineJoin.Round;
            icon.HorizontalAlignment = HorizontalAlignment.Left;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Button), 1)
            });
            Grid.SetColumn(icon, 0);
            g.Children.Add(icon);

            TextBlock txt = new TextBlock();
            txt.Text = title;
            txt.FontSize = 13;
            txt.FontWeight = FontWeights.Medium;
            txt.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(txt, 1);
            g.Children.Add(txt);

            if (!string.IsNullOrEmpty(shortcutHint))
            {
                TextBlock sc = new TextBlock();
                sc.Text = shortcutHint;
                sc.FontSize = 11;
                sc.FontWeight = FontWeights.SemiBold;
                sc.FontFamily = Themes.MonoFontFamily;
                Themes.ApplyTabularFigures(sc);
                sc.VerticalAlignment = VerticalAlignment.Center;
                sc.Margin = new Thickness(8, 0, 0, 0);
                sc.SetResourceReference(TextBlock.ForegroundProperty, "InkMuted");
                Grid.SetColumn(sc, 2);
                g.Children.Add(sc);
            }

            btn.Content = g;
            btn.Click += delegate { if (onClick != null) onClick(); };
            return btn;
        }

        private UIElement CreateThemeToggleRow()
        {
            Button btn = new Button();
            btn.SetResourceReference(StyleProperty, "TrayMenuItemButtonStyle");

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _themeIconPath = new Path();
            _themeIconPath.Width = 13.5;
            _themeIconPath.Height = 13.5;
            _themeIconPath.Stretch = Stretch.Uniform;
            _themeIconPath.StrokeThickness = 1.5;
            _themeIconPath.StrokeStartLineCap = PenLineCap.Round;
            _themeIconPath.StrokeEndLineCap = PenLineCap.Round;
            _themeIconPath.StrokeLineJoin = PenLineJoin.Round;
            _themeIconPath.HorizontalAlignment = HorizontalAlignment.Left;
            _themeIconPath.VerticalAlignment = VerticalAlignment.Center;
            _themeIconPath.SetResourceReference(Shape.StrokeProperty, "InkSecondary");
            Grid.SetColumn(_themeIconPath, 0);
            g.Children.Add(_themeIconPath);

            _themeMenuText = new TextBlock();
            _themeMenuText.FontSize = 13;
            _themeMenuText.FontWeight = FontWeights.Medium;
            _themeMenuText.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(_themeMenuText, 1);
            g.Children.Add(_themeMenuText);

            UpdateThemeRowVisual();

            btn.Content = g;
            btn.Click += delegate
            {
                if (ToggleThemeRequested != null) ToggleThemeRequested();
            };
            return btn;
        }

        private void UpdateThemeRowVisual()
        {
            if (_themeIconPath == null || _themeMenuText == null) return;
            if (_isDark)
            {
                _themeIconPath.Data = Geometry.Parse(
                    "M 12,7 A 5,5 0 1 1 11.99,7 Z M 12,1 L 12,3 M 12,21 L 12,23 M 4.22,4.22 L 5.64,5.64 M 18.36,18.36 L 19.78,19.78 M 1,12 L 3,12 M 21,12 L 23,12 M 4.22,19.78 L 5.64,18.36 M 18.36,5.64 L 19.78,4.22");
                _themeMenuText.Text = "切换浅色主题 · Cloud Dancer";
            }
            else
            {
                _themeIconPath.Data = Geometry.Parse(
                    "M 21,12.79 A 9,9 0 1 1 11.21,3 A 7,7 0 0 0 21,12.79 Z");
                _themeMenuText.Text = "切换深色主题 · Obsidian";
            }
        }

        public void RefreshContent()
        {
            if (_controller == null || _controller.Config == null || _screensPanel == null) return;
            _isRebuilding = true;
            try
            {
                _screensPanel.Children.Clear();

                IList<MonitorDescriptor> monitors = _demoMonitorsOverride != null ? _demoMonitorsOverride : _controller.Monitors;
                int total = (monitors != null) ? monitors.Count : 0;
                int enabledCount = 0;

                if (monitors != null)
                {
                    for (int i = 0; i < monitors.Count; i++)
                    {
                        MonitorDescriptor m = monitors[i];
                        ScreenProfile p = _controller.Config.GetOrCreateProfile(m.ScreenKey, m.IsPrimary, m.IsPortrait);
                        if (p.Enabled) enabledCount++;
                        _screensPanel.Children.Add(BuildScreenQuickRow(m, p));
                    }
                }

                _hdrBadgeText.Text = string.Format("{0}/{1} 屏已启用", enabledCount, total);
                _hdrBadgeDot.SetResourceReference(Shape.FillProperty, enabledCount > 0 ? "StatusOnline" : "StatusSleep");
            }
            finally
            {
                _isRebuilding = false;
            }
        }

        private UIElement BuildScreenQuickRow(MonitorDescriptor m, ScreenProfile p)
        {
            Border rowBg = new Border();
            rowBg.CornerRadius = new CornerRadius(8);
            rowBg.Padding = new Thickness(9, 7, 8, 7);
            rowBg.Margin = new Thickness(0, 1.5, 0, 1.5);
            rowBg.Background = Brushes.Transparent;
            rowBg.Cursor = Cursors.Hand;

            rowBg.MouseEnter += delegate { rowBg.SetResourceReference(Border.BackgroundProperty, "TrayItemHoverBg"); };
            rowBg.MouseLeave += delegate { rowBg.Background = Brushes.Transparent; };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Ellipse dot = new Ellipse();
            dot.Width = 6.5;
            dot.Height = 6.5;
            dot.Margin = new Thickness(0, 0, 8, 0);
            dot.VerticalAlignment = VerticalAlignment.Center;
            dot.SetResourceReference(Shape.FillProperty, p.Enabled ? "StatusOnline" : "StatusSleep");
            Grid.SetColumn(dot, 0);
            g.Children.Add(dot);

            StackPanel info = new StackPanel();
            info.VerticalAlignment = VerticalAlignment.Center;

            string role = m.IsPrimary ? (m.IsPortrait ? "主屏(竖)" : "主屏") : (m.IsPortrait ? "竖屏" : "横屏");
            TextBlock nameTxt = new TextBlock();
            nameTxt.Text = string.Format("[{0}] {1}", m.DisplayNumber, role);
            nameTxt.FontSize = 13;
            nameTxt.FontWeight = FontWeights.Medium;
            nameTxt.SetResourceReference(TextBlock.ForegroundProperty, p.Enabled ? "InkPrimary" : "InkSecondary");
            info.Children.Add(nameTxt);

            string res = string.IsNullOrEmpty(m.ResolutionLabel)
                ? string.Format("{0}×{1}", m.MonW, m.MonH)
                : m.ResolutionLabel;
            string modeLabel = (p.Mode == LayoutMode.SingleRow) ? "单层分栏" : "上下分镜";
            TextBlock subTxt = new TextBlock();
            subTxt.Text = p.Enabled ? string.Format("{0} · {1}", res, modeLabel) : string.Format("{0} · 未启用", res);
            subTxt.FontSize = 11.5;
            subTxt.FontFamily = Themes.AppFontFamily;
            Themes.ApplyTabularFigures(subTxt);
            subTxt.Margin = new Thickness(0, 3, 0, 0);
            subTxt.SetResourceReference(TextBlock.ForegroundProperty, "InkMuted");
            info.Children.Add(subTxt);

            Grid.SetColumn(info, 1);
            g.Children.Add(info);

            CheckBox sw = new CheckBox();
            sw.IsChecked = p.Enabled;
            sw.SetResourceReference(StyleProperty, "CompactPillToggleStyle");
            sw.Margin = new Thickness(8, 0, 0, 0);

            string screenKey = m.ScreenKey;
            Action<bool> applyToggle = delegate(bool nextVal)
            {
                if (_isRebuilding) return;
                if (ScreenToggled != null)
                {
                    ScreenToggled(screenKey, nextVal);
                }
                RefreshContent();
            };

            sw.Checked += delegate { applyToggle(true); };
            sw.Unchecked += delegate { applyToggle(false); };

            // Clicking anywhere on the row also toggles smoothly
            rowBg.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.OriginalSource is DependencyObject)
                {
                    DependencyObject cur = (DependencyObject)e.OriginalSource;
                    while (cur != null)
                    {
                        if (cur == sw) return;
                        cur = VisualTreeHelper.GetParent(cur);
                    }
                }
                sw.IsChecked = !(sw.IsChecked == true);
            };

            Grid.SetColumn(sw, 2);
            g.Children.Add(sw);

            rowBg.Child = g;
            return rowBg;
        }
    }
}
