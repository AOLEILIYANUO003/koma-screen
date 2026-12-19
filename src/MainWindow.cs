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
using System.Windows.Shell;
using System.Windows.Threading;

namespace Koma
{
    public class MainWindow : Window
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWCP_ROUND = 2;
        private const int WM_GETMINMAXINFO = 0x0024;
        private const uint MONITOR_DEFAULTTONEAREST = 2;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref uint attrValue, int attrSize);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MINMAXINFO
        {
            public POINT ptReserved;
            public POINT ptMaxSize;
            public POINT ptMaxPosition;
            public POINT ptMinTrackSize;
            public POINT ptMaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        private readonly KomaController _controller;
        private IList<MonitorDescriptor> _demoMonitorsOverride;
        private bool _isSyncing;
        private bool _isDark;
        private bool _isScreenshotMode;
        private bool _allowRealClose;
        private IntPtr _hwnd = IntPtr.Zero;

        // Header controls & window shell
        private Border _outerFrame;
        private ScrollViewer _bodyScrollViewer;
        private RadioButton _tabLayoutRadio;
        private RadioButton _tabGuideRadio;
        private Path _themeIconPath;

        // Debounced window size persistence
        private DispatcherTimer _saveSizeTimer;
        private bool _hasPendingSizeSave;
        private int _pendingWindowWidth;
        private int _pendingWindowHeight;

        // Tab views
        private StackPanel _layoutTabPanel;
        private StackPanel _guideTabPanel;

        // Tab 1 Card 1: Multi-monitor topology bar
        private MonitorTopologyBar _topologyBar;

        // Tab 1 Card 2: Preview & precision params
        private Grid _canvasParamsGrid;
        private ColumnDefinition _previewColDef;
        private InteractivePreviewControl _previewControl;
        private StackPanel _paramsRightCol;
        private TextBlock _valTop;
        private Slider _sldTop;
        private StackPanel _splitSectionPanel;
        private TextBlock _valSplit;
        private Slider _sldSplit;
        private TextBlock _valGap;
        private Slider _sldGap;

        // Compact Default LR inside Card 2
        private StackPanel _lrSplitRowsPanel;
        private Slider _sldTopLR;
        private TextBlock _valTopLR;
        private Slider _sldMidLR;
        private TextBlock _valMidLR;
        private Slider _sldBotLR;
        private TextBlock _valBotLR;

        private Grid _lrSingleRowGrid;
        private Slider _sldSingleLR;
        private TextBlock _valSingleLR;

        // Tab 1 Card 3: Global interaction
        private RadioButton _rbSnapDirect;
        private RadioButton _rbSnapShift;
        private RadioButton _rbSnapOff;
        private CheckBox _chkAutoFit;
        private CheckBox _chkLockTop;
        private TextBlock _lockTopSubtitle;
        private CheckBox _chkStartup;

        // Tab 2: Guide & Hotkeys
        private CheckBox _chkHotkeysEnabled;
        private Ellipse _hotkeyBadgeDot;
        private TextBlock _hotkeyBadgeText;
        private StackPanel _snapShortcutRowsPanel;

        // Footer
        private Button _btnResetScreen;
        private TextBlock _footerStatusText;

        public event Action<IntPtr> HandleReady;
        public event Action<string> ThemeToggleRequested;
        public event Action LayoutPreviewNeedsRefresh;
        public event Action PanelHidden;
        public event Action UiStateMutated;

        public IntPtr Handle
        {
            get { return _hwnd; }
        }

        public MainWindow(KomaController controller, bool initialDark, bool isScreenshotMode)
        {
            _controller = controller;
            _isDark = initialDark;
            _isScreenshotMode = isScreenshotMode;

            Title = "Koma";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = false;
            ResizeMode = ResizeMode.CanResize;
            MinWidth = 520;
            MinHeight = 480;
            SizeToContent = SizeToContent.Manual;

            Rect wa = SystemParameters.WorkArea;
            double defaultW = 584;
            double defaultH = Math.Min(790, Math.Max(540, wa.Height - 48));
            double initW = defaultW;
            double initH = defaultH;
            if (!_isScreenshotMode && _controller != null && _controller.Config != null)
            {
                if (_controller.Config.WindowWidth >= 520 && _controller.Config.WindowHeight >= 480)
                {
                    initW = _controller.Config.WindowWidth;
                    initH = _controller.Config.WindowHeight;
                }
            }
            if (wa.Width > 0) initW = Math.Min(initW, wa.Width);
            if (wa.Height > 0) initH = Math.Min(initH, wa.Height);
            Width = Math.Max(MinWidth, initW);
            Height = Math.Max(MinHeight, initH);

            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            FontFamily = Themes.AppFontFamily;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            TextOptions.SetTextHintingMode(this, TextHintingMode.Auto);

            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 0;
            chrome.ResizeBorderThickness = new Thickness(6);
            chrome.GlassFrameThickness = new Thickness(0);
            chrome.CornerRadius = new CornerRadius(12);
            WindowChrome.SetWindowChrome(this, chrome);

            SetResourceReference(BackgroundProperty, "WindowBg");

            _saveSizeTimer = new DispatcherTimer();
            _saveSizeTimer.Interval = TimeSpan.FromMilliseconds(300);
            _saveSizeTimer.Tick += delegate { FlushPendingSizeSave(); };

            Content = BuildVisualTree();

            PreviewKeyDown += OnWindowPreviewKeyDown;
            Closing += OnWindowClosing;
            IsVisibleChanged += OnWindowIsVisibleChanged;
            StateChanged += OnWindowStateChanged;
            SizeChanged += OnWindowSizeChanged;

            SyncFromController();
        }

        public void ApplyDemoWindowSize(int width, int height)
        {
            if (!_isScreenshotMode) return;
            if (width > 0)
            {
                Width = Math.Max(MinWidth, Math.Min(3840, width));
            }
            if (height > 0)
            {
                Height = Math.Max(MinHeight, Math.Min(2160, height));
            }
        }

        public void SetDemoMonitorsOverride(IList<MonitorDescriptor> demoMonitors, string defaultSelectedKey)
        {
            _demoMonitorsOverride = demoMonitors;
            if (_controller != null && !string.IsNullOrEmpty(defaultSelectedKey))
            {
                _controller.SelectedScreenKey = defaultSelectedKey;
            }
            SyncFromController();
        }

        private IList<MonitorDescriptor> GetEffectiveMonitors()
        {
            if (_demoMonitorsOverride != null) return _demoMonitorsOverride;
            return (_controller != null) ? _controller.Monitors : null;
        }

        private MonitorDescriptor GetSelectedMonitor()
        {
            IList<MonitorDescriptor> list = GetEffectiveMonitors();
            if (list == null || list.Count == 0) return null;

            string sel = (_controller != null) ? _controller.SelectedScreenKey : null;
            if (!string.IsNullOrEmpty(sel))
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (string.Equals(list[i].ScreenKey, sel, StringComparison.OrdinalIgnoreCase))
                    {
                        return list[i];
                    }
                }
            }

            // Prefer first enabled monitor, else first portrait secondary, else first
            if (_controller != null && _controller.Config != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    ScreenProfile p = _controller.Config.GetOrCreateProfile(list[i].ScreenKey, list[i].IsPrimary, list[i].IsPortrait);
                    if (p.Enabled)
                    {
                        _controller.SelectedScreenKey = list[i].ScreenKey;
                        return list[i];
                    }
                }
            }

            if (_controller != null) _controller.SelectedScreenKey = list[0].ScreenKey;
            return list[0];
        }

        private ScreenProfile GetSelectedProfile(out MonitorDescriptor mon)
        {
            mon = GetSelectedMonitor();
            if (mon == null || _controller == null || _controller.Config == null) return null;
            return _controller.Config.GetOrCreateProfile(mon.ScreenKey, mon.IsPrimary, mon.IsPortrait);
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hwnd = new WindowInteropHelper(this).Handle;
            HwndSource src = HwndSource.FromHwnd(_hwnd);
            if (src != null)
            {
                src.AddHook(WndProcHook);
            }
            ApplyDwmWindowStyle();
            if (HandleReady != null)
            {
                HandleReady(_hwnd);
            }
        }

        private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_GETMINMAXINFO)
            {
                HandleWmGetMinMaxInfo(hwnd, lParam);
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void HandleWmGetMinMaxInfo(IntPtr hwnd, IntPtr lParam)
        {
            MINMAXINFO mmi = (MINMAXINFO)Marshal.PtrToStructure(lParam, typeof(MINMAXINFO));
            IntPtr hMonitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
            if (hMonitor != IntPtr.Zero)
            {
                MONITORINFO mi = new MONITORINFO();
                mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                if (GetMonitorInfo(hMonitor, ref mi))
                {
                    RECT rcWork = mi.rcWork;
                    RECT rcMonitor = mi.rcMonitor;
                    mmi.ptMaxPosition.x = Math.Abs(rcWork.left - rcMonitor.left);
                    mmi.ptMaxPosition.y = Math.Abs(rcWork.top - rcMonitor.top);
                    mmi.ptMaxSize.x = Math.Abs(rcWork.right - rcWork.left);
                    mmi.ptMaxSize.y = Math.Abs(rcWork.bottom - rcWork.top);
                }
            }

            double dpiX = 1.0;
            double dpiY = 1.0;
            try
            {
                DpiScale dpi = VisualTreeHelper.GetDpi(this);
                if (dpi.DpiScaleX > 0.5) dpiX = dpi.DpiScaleX;
                if (dpi.DpiScaleY > 0.5) dpiY = dpi.DpiScaleY;
            }
            catch { }
            mmi.ptMinTrackSize.x = (int)Math.Round(MinWidth * dpiX);
            mmi.ptMinTrackSize.y = (int)Math.Round(MinHeight * dpiY);

            Marshal.StructureToPtr(mmi, lParam, true);
        }

        private void OnWindowStateChanged(object sender, EventArgs e)
        {
            if (_outerFrame == null) return;
            if (WindowState == WindowState.Maximized)
            {
                _outerFrame.CornerRadius = new CornerRadius(0);
                _outerFrame.BorderThickness = new Thickness(0);
            }
            else
            {
                _outerFrame.CornerRadius = new CornerRadius(12);
                _outerFrame.BorderThickness = new Thickness(1);
            }
        }

        private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!IsLoaded || WindowState != WindowState.Normal || _isScreenshotMode) return;
            int w = (int)Math.Round(e.NewSize.Width);
            int h = (int)Math.Round(e.NewSize.Height);
            if (w < 520 || h < 480) return;

            _pendingWindowWidth = w;
            _pendingWindowHeight = h;
            _hasPendingSizeSave = true;
            if (_saveSizeTimer != null)
            {
                _saveSizeTimer.Stop();
                _saveSizeTimer.Start();
            }
        }

        private void FlushPendingSizeSave()
        {
            if (_saveSizeTimer != null) _saveSizeTimer.Stop();
            if (!_hasPendingSizeSave || _isScreenshotMode || _controller == null || _controller.Config == null) return;
            _hasPendingSizeSave = false;
            _controller.Config.WindowWidth = _pendingWindowWidth;
            _controller.Config.WindowHeight = _pendingWindowHeight;
            _controller.SaveConfig();
        }

        private void ApplyDwmWindowStyle()
        {
            if (_hwnd == IntPtr.Zero) return;
            try
            {
                int roundPref = DWMWCP_ROUND;
                DwmSetWindowAttribute(_hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref roundPref, sizeof(int));

                int darkVal = _isDark ? 1 : 0;
                DwmSetWindowAttribute(_hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkVal, sizeof(int));

                uint borderRef = _isDark ? 0x00322926u : 0x00CED8DDu;
                DwmSetWindowAttribute(_hwnd, DWMWA_BORDER_COLOR, ref borderRef, sizeof(uint));
            }
            catch { }
        }

        public void SetThemeState(bool isDark)
        {
            _isDark = isDark;
            UpdateThemeIcon();
            ApplyDwmWindowStyle();
            RefreshTopologyAndPreview();
        }

        public void SelectTab(string tabName)
        {
            bool goGuide = string.Equals(tabName, "guide", StringComparison.OrdinalIgnoreCase);
            if (_tabGuideRadio != null && _tabLayoutRadio != null)
            {
                _tabGuideRadio.IsChecked = goGuide;
                _tabLayoutRadio.IsChecked = !goGuide;
            }
            ApplyActiveTabVisibility(goGuide);
        }

        private void ApplyActiveTabVisibility(bool showGuide)
        {
            if (_layoutTabPanel != null)
            {
                _layoutTabPanel.Visibility = showGuide ? Visibility.Collapsed : Visibility.Visible;
            }
            if (_guideTabPanel != null)
            {
                _guideTabPanel.Visibility = showGuide ? Visibility.Visible : Visibility.Collapsed;
            }
            if (_btnResetScreen != null)
            {
                _btnResetScreen.Visibility = showGuide ? Visibility.Collapsed : Visibility.Visible;
            }
            if (_bodyScrollViewer != null)
            {
                _bodyScrollViewer.ScrollToTop();
            }
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (_isScreenshotMode)
                {
                    Application.Current.Shutdown(0);
                }
                else
                {
                    HidePanel();
                }
                e.Handled = true;
            }
            else if (e.Key == Key.F1)
            {
                bool isCurrentlyGuide = (_guideTabPanel != null && _guideTabPanel.Visibility == Visibility.Visible);
                SelectTab(isCurrentlyGuide ? "layout" : "guide");
                e.Handled = true;
            }
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            FlushPendingSizeSave();
            if (!_allowRealClose && !_isScreenshotMode && Application.Current != null && Application.Current.ShutdownMode == ShutdownMode.OnExplicitShutdown)
            {
                e.Cancel = true;
                HidePanel();
            }
        }

        public void ForceCloseForIdle()
        {
            FlushPendingSizeSave();
            if (_saveSizeTimer != null)
            {
                _saveSizeTimer.Stop();
                _saveSizeTimer = null;
            }
            if (_hwnd != IntPtr.Zero)
            {
                try
                {
                    HwndSource src = HwndSource.FromHwnd(_hwnd);
                    if (src != null)
                    {
                        src.RemoveHook(WndProcHook);
                    }
                }
                catch { }
            }
            _allowRealClose = true;
            Close();
        }

        private void OnWindowIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (IsVisible)
            {
                SyncFromController();
            }
        }

        public void HidePanel()
        {
            FlushPendingSizeSave();
            if (IsVisible)
            {
                Hide();
            }
            if (PanelHidden != null)
            {
                PanelHidden();
            }
        }

        public void ShowAndActivate()
        {
            SyncFromController();
            if (!IsVisible)
            {
                Show();
                CenterInPrimaryWorkArea();
            }
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            Activate();
            Focus();
        }

        private void CenterInPrimaryWorkArea()
        {
            try
            {
                UpdateLayout();
                Rect wa = SystemParameters.WorkArea;
                double w = ActualWidth > 0 ? ActualWidth : Width;
                double h = ActualHeight > 0 ? ActualHeight : Height;
                Left = Math.Round(wa.Left + (wa.Width - w) * 0.5);
                Top = Math.Round(Math.Max(wa.Top + 12, wa.Top + (wa.Height - h) * 0.45));
            }
            catch { }
        }

        public void SyncFromController()
        {
            if (_controller == null || _controller.Config == null) return;
            _isSyncing = true;
            try
            {
                AppConfig cfg = _controller.Config;
                MonitorDescriptor mon;
                ScreenProfile prof = GetSelectedProfile(out mon);

                if (prof != null)
                {
                    _sldTop.Value = prof.TopPct;
                    _sldSplit.Value = prof.SplitPct;
                    _sldGap.Value = prof.GapPx;
                    _sldTopLR.Value = prof.TopLRPct;
                    _sldMidLR.Value = prof.MidLRPct;
                    _sldBotLR.Value = prof.BotLRPct;
                    _sldSingleLR.Value = prof.MidLRPct;

                    bool isSplit = (prof.Mode == LayoutMode.SplitRows);
                    _splitSectionPanel.Visibility = isSplit ? Visibility.Visible : Visibility.Collapsed;
                    _lrSplitRowsPanel.Visibility = isSplit ? Visibility.Visible : Visibility.Collapsed;
                    _lrSingleRowGrid.Visibility = isSplit ? Visibility.Collapsed : Visibility.Visible;

                    _paramsRightCol.IsEnabled = prof.Enabled;
                    _paramsRightCol.Opacity = prof.Enabled ? 1.0 : 0.46;

                    _chkLockTop.IsChecked = prof.LockTop;
                    _chkLockTop.IsEnabled = prof.Enabled;
                    if (_lockTopSubtitle != null && mon != null)
                    {
                        _lockTopSubtitle.Text = string.Format("阻止显示器 {0} 窗口最大化或贴靠越过顶部安全线", mon.DisplayNumber);
                    }
                }

                _rbSnapDirect.IsChecked = (cfg.DragSnapMode == 1);
                _rbSnapShift.IsChecked = (cfg.DragSnapMode == 2);
                _rbSnapOff.IsChecked = (cfg.DragSnapMode == 0);

                _chkAutoFit.IsChecked = cfg.SmartAutoFit;
                _chkStartup.IsChecked = _controller.IsStartupEnabled();

                _chkHotkeysEnabled.IsChecked = cfg.HotkeysEnabled;
                UpdateHotkeyVisualState(cfg.HotkeysEnabled);

                UpdateValueLabels();
                UpdateFooterStatus();
                RefreshTopologyAndPreview();
            }
            finally
            {
                _isSyncing = false;
            }
        }

        private void UpdateHotkeyVisualState(bool enabled)
        {
            if (_hotkeyBadgeDot != null)
            {
                _hotkeyBadgeDot.SetResourceReference(Shape.FillProperty, enabled ? "StatusOnline" : "StatusSleep");
            }
            if (_hotkeyBadgeText != null)
            {
                _hotkeyBadgeText.Text = enabled ? "已启用" : "已暂停";
            }
            if (_snapShortcutRowsPanel != null)
            {
                _snapShortcutRowsPanel.Opacity = enabled ? 1.0 : 0.42;
            }
        }

        private void UpdateValueLabels()
        {
            MonitorDescriptor mon;
            ScreenProfile p = GetSelectedProfile(out mon);
            if (p == null) return;

            int monH = (mon != null && mon.MonH > 100) ? mon.MonH : 2560;
            int topPx = (int)Math.Round(monH * (p.TopPct / 100.0));
            if (_demoMonitorsOverride == null && mon != null)
            {
                ZoneRects z = _controller.GetZoneRects(mon.ScreenKey);
                if (z != null) topPx = z.TopPx;
            }

            _valTop.Text = (p.TopPct == 0)
                ? "0% · 关闭"
                : string.Format("{0}% · {1}px", p.TopPct, topPx);
            _valSplit.Text = string.Format("{0} / {1}", p.SplitPct, 100 - p.SplitPct);
            _valGap.Text = (p.GapPx == 0) ? "0 px · 无缝" : string.Format("{0} px", p.GapPx);

            _valTopLR.Text = string.Format("{0} / {1}", p.TopLRPct, 100 - p.TopLRPct);
            _valMidLR.Text = string.Format("{0} / {1}", p.MidLRPct, 100 - p.MidLRPct);
            _valBotLR.Text = string.Format("{0} / {1}", p.BotLRPct, 100 - p.BotLRPct);
            _valSingleLR.Text = string.Format("{0} / {1}", p.MidLRPct, 100 - p.MidLRPct);
        }

        private void UpdateFooterStatus()
        {
            if (_footerStatusText == null || _controller == null || _controller.Config == null) return;
            IList<MonitorDescriptor> list = GetEffectiveMonitors();
            int total = (list != null) ? list.Count : 0;
            int enabled = 0;
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    ScreenProfile p = _controller.Config.GetOrCreateProfile(list[i].ScreenKey, list[i].IsPrimary, list[i].IsPortrait);
                    if (p.Enabled) enabled++;
                }
            }
            _footerStatusText.Text = string.Format("已启用 {0} / {1} 块屏幕", enabled, total);
        }

        private void RefreshTopologyAndPreview()
        {
            if (_controller == null || _controller.Config == null) return;
            MonitorDescriptor mon;
            ScreenProfile prof = GetSelectedProfile(out mon);
            string selKey = (mon != null) ? mon.ScreenKey : _controller.SelectedScreenKey;

            if (_topologyBar != null)
            {
                _topologyBar.UpdateState(GetEffectiveMonitors(), _controller.Config, selKey, _isDark);
            }
            if (_previewControl != null && prof != null)
            {
                int mw = (mon != null && mon.MonW > 100) ? mon.MonW : 1440;
                int mh = (mon != null && mon.MonH > 100) ? mon.MonH : 2560;
                _previewControl.UpdateState(prof, mw, mh, _isDark);
            }
        }

        private UIElement BuildVisualTree()
        {
            _outerFrame = new Border();
            _outerFrame.SetResourceReference(Border.BackgroundProperty, "WindowBg");
            _outerFrame.SetResourceReference(Border.BorderBrushProperty, "WindowBorder");
            _outerFrame.BorderThickness = new Thickness(1);
            _outerFrame.CornerRadius = new CornerRadius(12);
            _outerFrame.SnapsToDevicePixels = true;

            Grid rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Row 0: Fixed full-width header
            UIElement header = BuildHeader();
            Grid.SetRow(header, 0);
            rootGrid.Children.Add(header);

            // Row 1: Scrollable centered body (MaxWidth = 860)
            _bodyScrollViewer = new ScrollViewer();
            _bodyScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _bodyScrollViewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _bodyScrollViewer.CanContentScroll = false;
            _bodyScrollViewer.SetResourceReference(StyleProperty, "ThinScrollViewerStyle");

            StackPanel bodyInner = new StackPanel();
            bodyInner.MaxWidth = 860;
            bodyInner.HorizontalAlignment = HorizontalAlignment.Stretch;
            bodyInner.Margin = new Thickness(18, 6, 18, 10);

            _layoutTabPanel = BuildLayoutTab();
            bodyInner.Children.Add(_layoutTabPanel);

            _guideTabPanel = BuildGuideTab();
            _guideTabPanel.Visibility = Visibility.Collapsed;
            bodyInner.Children.Add(_guideTabPanel);

            _bodyScrollViewer.Content = bodyInner;
            Grid.SetRow(_bodyScrollViewer, 1);
            rootGrid.Children.Add(_bodyScrollViewer);

            // Row 2: Fixed footer with full-width hairline divider
            StackPanel footerContainer = new StackPanel();

            Border footerDivider = new Border();
            footerDivider.Height = 1;
            footerDivider.SetResourceReference(Border.BackgroundProperty, "DividerLine");
            footerContainer.Children.Add(footerDivider);

            Border footerWrap = new Border();
            footerWrap.MaxWidth = 860;
            footerWrap.HorizontalAlignment = HorizontalAlignment.Stretch;
            footerWrap.Margin = new Thickness(18, 10, 18, 14);
            footerWrap.Child = BuildFooter();
            footerContainer.Children.Add(footerWrap);

            Grid.SetRow(footerContainer, 2);
            rootGrid.Children.Add(footerContainer);

            _outerFrame.Child = rootGrid;
            return _outerFrame;
        }

        private static bool IsClickInsideInteractiveControl(DependencyObject source, DependencyObject stopAt)
        {
            DependencyObject cur = source;
            while (cur != null && cur != stopAt)
            {
                if (cur is System.Windows.Controls.Primitives.ButtonBase ||
                    cur is System.Windows.Controls.Primitives.RangeBase ||
                    cur is TextBox)
                {
                    return true;
                }
                if (cur is Visual || cur is System.Windows.Media.Media3D.Visual3D)
                {
                    cur = VisualTreeHelper.GetParent(cur);
                }
                else
                {
                    cur = LogicalTreeHelper.GetParent(cur);
                }
            }
            return false;
        }

        private UIElement BuildHeader()
        {
            Grid header = new Grid();
            header.Height = 52;
            header.Background = Brushes.Transparent;
            header.Margin = new Thickness(18, 6, 14, 0);
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (IsClickInsideInteractiveControl(e.OriginalSource as DependencyObject, header))
                {
                    return;
                }
                if (e.ClickCount == 2)
                {
                    WindowState = (WindowState == WindowState.Maximized) ? WindowState.Normal : WindowState.Maximized;
                    e.Handled = true;
                }
                else if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Left: Brand mark + Koma + subtle 屏幕分镜 tag
            StackPanel left = new StackPanel();
            left.Orientation = Orientation.Horizontal;
            left.VerticalAlignment = VerticalAlignment.Center;

            left.Children.Add(IconFactory.CreateBrandMark(22));

            TextBlock title = new TextBlock();
            title.Text = "Koma";
            title.FontSize = 16.5;
            title.FontWeight = FontWeights.SemiBold;
            title.Margin = new Thickness(8, 0, 0, 0);
            title.VerticalAlignment = VerticalAlignment.Center;
            title.SetResourceReference(TextBlock.ForegroundProperty, "InkPrimary");
            left.Children.Add(title);

            Border subTag = new Border();
            subTag.CornerRadius = new CornerRadius(5);
            subTag.Padding = new Thickness(6.5, 2, 6.5, 2);
            subTag.Margin = new Thickness(8, 1, 0, 0);
            subTag.VerticalAlignment = VerticalAlignment.Center;
            subTag.SetResourceReference(Border.BackgroundProperty, "RecessedBg");

            TextBlock subTxt = new TextBlock();
            subTxt.Text = "屏幕分镜";
            subTxt.FontSize = 11;
            subTxt.FontWeight = FontWeights.Medium;
            subTxt.SetResourceReference(TextBlock.ForegroundProperty, "InkSecondary");
            subTag.Child = subTxt;
            left.Children.Add(subTag);

            Grid.SetColumn(left, 0);
            header.Children.Add(left);

            // Center: Top Minimalist 2-Tab Pill Switcher (分镜布局 | 快捷键与玩法)
            Border tabPill = new Border();
            tabPill.CornerRadius = new CornerRadius(9);
            tabPill.Padding = new Thickness(2.5);
            tabPill.HorizontalAlignment = HorizontalAlignment.Center;
            tabPill.VerticalAlignment = VerticalAlignment.Center;
            tabPill.SetResourceReference(Border.BackgroundProperty, "SegmentBg");

            StackPanel tabSp = new StackPanel();
            tabSp.Orientation = Orientation.Horizontal;

            _tabLayoutRadio = new RadioButton();
            _tabLayoutRadio.GroupName = "KomaMainNavTabs";
            _tabLayoutRadio.Content = "分镜布局";
            _tabLayoutRadio.IsChecked = true;
            _tabLayoutRadio.SetResourceReference(StyleProperty, "NavTabRadioStyle");
            _tabLayoutRadio.Checked += delegate { ApplyActiveTabVisibility(false); };
            tabSp.Children.Add(_tabLayoutRadio);

            _tabGuideRadio = new RadioButton();
            _tabGuideRadio.GroupName = "KomaMainNavTabs";
            _tabGuideRadio.Content = "快捷键与玩法";
            _tabGuideRadio.SetResourceReference(StyleProperty, "NavTabRadioStyle");
            _tabGuideRadio.Checked += delegate { ApplyActiveTabVisibility(true); };
            tabSp.Children.Add(_tabGuideRadio);

            tabPill.Child = tabSp;
            Grid.SetColumn(tabPill, 1);
            header.Children.Add(tabPill);

            // Right: Theme Toggle + Close
            StackPanel right = new StackPanel();
            right.Orientation = Orientation.Horizontal;
            right.VerticalAlignment = VerticalAlignment.Center;

            Button btnTheme = new Button();
            btnTheme.SetResourceReference(StyleProperty, "HeaderIconButtonStyle");
            btnTheme.ToolTip = "切换浅色 / 深色主题";
            btnTheme.Margin = new Thickness(0, 0, 3, 0);
            _themeIconPath = new Path();
            _themeIconPath.Width = 14;
            _themeIconPath.Height = 14;
            _themeIconPath.Stretch = Stretch.Uniform;
            _themeIconPath.StrokeThickness = 1.6;
            _themeIconPath.StrokeStartLineCap = PenLineCap.Round;
            _themeIconPath.StrokeEndLineCap = PenLineCap.Round;
            _themeIconPath.StrokeLineJoin = PenLineJoin.Round;
            _themeIconPath.SetResourceReference(Shape.StrokeProperty, "InkSecondary");
            UpdateThemeIcon();
            btnTheme.Content = _themeIconPath;
            btnTheme.Click += delegate
            {
                string nextTheme = _isDark ? "light" : "dark";
                if (ThemeToggleRequested != null) ThemeToggleRequested(nextTheme);
            };
            right.Children.Add(btnTheme);

            Button btnClose = new Button();
            btnClose.SetResourceReference(StyleProperty, "HeaderCloseButtonStyle");
            btnClose.ToolTip = "收起面板（托盘继续运行）";
            Path closePath = new Path();
            closePath.Data = Geometry.Parse("M 1,1 L 9,9 M 9,1 L 1,9");
            closePath.Width = 10;
            closePath.Height = 10;
            closePath.Stretch = Stretch.Uniform;
            closePath.StrokeThickness = 1.6;
            closePath.StrokeStartLineCap = PenLineCap.Round;
            closePath.StrokeEndLineCap = PenLineCap.Round;
            closePath.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Button), 1)
            });
            btnClose.Content = closePath;
            btnClose.Click += delegate
            {
                if (_isScreenshotMode) Application.Current.Shutdown(0);
                else HidePanel();
            };
            right.Children.Add(btnClose);

            Grid.SetColumn(right, 2);
            header.Children.Add(right);

            return header;
        }

        private void UpdateThemeIcon()
        {
            if (_themeIconPath == null) return;
            if (_isDark)
            {
                _themeIconPath.Data = Geometry.Parse(
                    "M 12,7 A 5,5 0 1 1 11.99,7 Z M 12,1 L 12,3 M 12,21 L 12,23 M 4.22,4.22 L 5.64,5.64 M 18.36,18.36 L 19.78,19.78 M 1,12 L 3,12 M 21,12 L 23,12 M 4.22,19.78 L 5.64,18.36 M 18.36,5.64 L 19.78,4.22");
            }
            else
            {
                _themeIconPath.Data = Geometry.Parse(
                    "M 21,12.79 A 9,9 0 1 1 11.21,3 A 7,7 0 0 0 21,12.79 Z");
            }
        }

        private Border CreateBentoCard(Thickness padding, double bottomMargin)
        {
            Border card = new Border();
            card.CornerRadius = new CornerRadius(12);
            card.BorderThickness = new Thickness(1, 1, 1, 1.5);
            card.Padding = padding;
            card.Margin = new Thickness(0, 0, 0, bottomMargin);
            card.SetResourceReference(Border.BackgroundProperty, "CardBg");
            card.SetResourceReference(Border.BorderBrushProperty, "CardBorder");
            card.SnapsToDevicePixels = true;

            return card;
        }

        // ============================================================
        // TAB 1: 分镜布局 (Layout Studio)
        // ============================================================
        private StackPanel BuildLayoutTab()
        {
            StackPanel tab = new StackPanel();
            tab.Children.Add(BuildTopologyCard());
            tab.Children.Add(BuildCanvasAndParamsCard());
            tab.Children.Add(BuildGlobalInteractionCard());
            return tab;
        }

        private UIElement BuildTopologyCard()
        {
            Border card = CreateBentoCard(new Thickness(14, 12, 14, 12), 10);

            _topologyBar = new MonitorTopologyBar();
            _topologyBar.MonitorSelected += delegate(string screenKey)
            {
                if (_controller == null) return;
                _controller.SelectedScreenKey = screenKey;
                if (!_isScreenshotMode)
                {
                    _controller.Config.LastSelectedScreenKey = screenKey;
                    _controller.SaveConfig();
                }
                SyncFromController();
                if (LayoutPreviewNeedsRefresh != null) LayoutPreviewNeedsRefresh();
            };

            _topologyBar.MonitorEnabledChanged += delegate(string screenKey, bool enabled)
            {
                if (_controller == null) return;
                MonitorDescriptor m = FindMonitorByKey(screenKey);
                ScreenProfile p = _controller.Config.GetOrCreateProfile(screenKey, m != null && m.IsPrimary, m != null && m.IsPortrait);
                p.Enabled = enabled;
                if (!_isScreenshotMode)
                {
                    _controller.ApplyLayoutChange(screenKey, true);
                }
                SyncFromController();
                if (LayoutPreviewNeedsRefresh != null) LayoutPreviewNeedsRefresh();
                if (UiStateMutated != null) UiStateMutated();
            };

            _topologyBar.MonitorModeChanged += delegate(string screenKey, LayoutMode mode)
            {
                if (_controller == null) return;
                MonitorDescriptor m = FindMonitorByKey(screenKey);
                ScreenProfile p = _controller.Config.GetOrCreateProfile(screenKey, m != null && m.IsPrimary, m != null && m.IsPortrait);
                p.Mode = mode;
                if (!_isScreenshotMode)
                {
                    _controller.ApplyLayoutChange(screenKey, true);
                }
                SyncFromController();
                if (LayoutPreviewNeedsRefresh != null) LayoutPreviewNeedsRefresh();
                if (UiStateMutated != null) UiStateMutated();
            };

            card.Child = _topologyBar;
            return card;
        }

        private MonitorDescriptor FindMonitorByKey(string key)
        {
            IList<MonitorDescriptor> list = GetEffectiveMonitors();
            if (list == null || string.IsNullOrEmpty(key)) return null;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].ScreenKey, key, StringComparison.OrdinalIgnoreCase))
                {
                    return list[i];
                }
            }
            return null;
        }

        private UIElement BuildCanvasAndParamsCard()
        {
            Border card = CreateBentoCard(new Thickness(16, 14, 16, 14), 10);

            Grid grid = new Grid();
            _canvasParamsGrid = grid;
            _previewColDef = new ColumnDefinition { Width = new GridLength(180) };
            grid.ColumnDefinitions.Add(_previewColDef);
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.SizeChanged += OnCanvasParamsGridSizeChanged;

            // Left: Adaptive Koma Interactive Preview
            StackPanel leftCol = new StackPanel();
            leftCol.VerticalAlignment = VerticalAlignment.Center;

            _previewControl = new InteractivePreviewControl();
            _previewControl.Width = 176;
            _previewControl.Height = 224;
            _previewControl.HorizontalAlignment = HorizontalAlignment.Center;
            _previewControl.ValueChanged += OnPreviewControlValueChanged;
            leftCol.Children.Add(_previewControl);

            TextBlock dragHint = new TextBlock();
            dragHint.Text = "拖动分镜框线实时调节";
            dragHint.FontSize = 11.5;
            dragHint.HorizontalAlignment = HorizontalAlignment.Center;
            dragHint.Margin = new Thickness(0, 6, 0, 0);
            dragHint.SetResourceReference(TextBlock.ForegroundProperty, "InkMuted");
            leftCol.Children.Add(dragHint);

            Grid.SetColumn(leftCol, 0);
            grid.Children.Add(leftCol);

            // Right: Precision Layout Parameters + Compact Default LR
            _paramsRightCol = new StackPanel();
            _paramsRightCol.Margin = new Thickness(16, 0, 0, 0);
            _paramsRightCol.VerticalAlignment = VerticalAlignment.Center;

            // 1. Top Safe Zone with - / + steppers
            Grid topHdr = new Grid();
            topHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topHdr.Children.Add(CreateDotLabel("AccentTop", "顶部安全区"));

            StackPanel topRight = new StackPanel();
            topRight.Orientation = Orientation.Horizontal;
            topRight.VerticalAlignment = VerticalAlignment.Center;

            Border topValPill = CreateValuePill(out _valTop);
            topValPill.Margin = new Thickness(0, 0, 5, 0);
            topRight.Children.Add(topValPill);

            Button btnMinus = new Button();
            btnMinus.Content = "−";
            btnMinus.SetResourceReference(StyleProperty, "StepperButtonStyle");
            btnMinus.Margin = new Thickness(0, 0, 3, 0);
            btnMinus.Click += delegate { StepTopPct(-1); };
            topRight.Children.Add(btnMinus);

            Button btnPlus = new Button();
            btnPlus.Content = "+";
            btnPlus.SetResourceReference(StyleProperty, "StepperButtonStyle");
            btnPlus.Click += delegate { StepTopPct(1); };
            topRight.Children.Add(btnPlus);

            Grid.SetColumn(topRight, 1);
            topHdr.Children.Add(topRight);
            _paramsRightCol.Children.Add(topHdr);

            _sldTop = CreateSleekSlider(0, 50, "AccentTop");
            _sldTop.Margin = new Thickness(0, 3, 0, 11);
            _sldTop.ValueChanged += delegate { OnSliderChanged("top", (int)Math.Round(_sldTop.Value), false); };
            _sldTop.PreviewMouseLeftButtonUp += delegate { CommitLayoutSoon(); };
            _paramsRightCol.Children.Add(_sldTop);

            // 2. Mid / Bot Split (Hidden cleanly in SingleRow mode)
            _splitSectionPanel = new StackPanel();
            Grid splitHdr = new Grid();
            splitHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            splitHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            splitHdr.Children.Add(CreateDotLabel("AccentMid", "中 / 下分割"));
            Border splitValPill = CreateValuePill(out _valSplit);
            Grid.SetColumn(splitValPill, 1);
            splitHdr.Children.Add(splitValPill);
            _splitSectionPanel.Children.Add(splitHdr);

            _sldSplit = CreateSleekSlider(30, 70, "AccentMid");
            _sldSplit.Margin = new Thickness(0, 3, 0, 11);
            _sldSplit.ValueChanged += delegate { OnSliderChanged("split", (int)Math.Round(_sldSplit.Value), false); };
            _splitSectionPanel.Children.Add(_sldSplit);
            _paramsRightCol.Children.Add(_splitSectionPanel);

            // 3. Window Gap
            Grid gapHdr = new Grid();
            gapHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            gapHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            gapHdr.Children.Add(CreateDotLabel("AccentBot", "窗口呼吸间距"));
            Border gapValPill = CreateValuePill(out _valGap);
            Grid.SetColumn(gapValPill, 1);
            gapHdr.Children.Add(gapValPill);
            _paramsRightCol.Children.Add(gapHdr);

            _sldGap = CreateSleekSlider(0, 24, "InkPrimary");
            _sldGap.Margin = new Thickness(0, 3, 0, 9);
            _sldGap.ValueChanged += delegate { OnSliderChanged("gap", (int)Math.Round(_sldGap.Value), false); };
            _paramsRightCol.Children.Add(_sldGap);

            // Hairline divider before compact Default LR section
            Border lrDiv = new Border();
            lrDiv.Height = 1;
            lrDiv.Margin = new Thickness(0, 2, 0, 10);
            lrDiv.SetResourceReference(Border.BackgroundProperty, "DividerLine");
            _paramsRightCol.Children.Add(lrDiv);

            Grid lrHdr = new Grid();
            lrHdr.Margin = new Thickness(0, 0, 0, 6);
            lrHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            lrHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock lrTitle = new TextBlock();
            lrTitle.Text = "默认左右比例";
            lrTitle.FontSize = 12.5;
            lrTitle.FontWeight = FontWeights.Medium;
            lrTitle.SetResourceReference(TextBlock.ForegroundProperty, "InkSecondary");
            lrHdr.Children.Add(lrTitle);

            TextBlock lrHint = new TextBlock();
            lrHint.Text = "拉中缝自动覆盖";
            lrHint.FontSize = 11;
            lrHint.VerticalAlignment = VerticalAlignment.Center;
            lrHint.SetResourceReference(TextBlock.ForegroundProperty, "InkMuted");
            Grid.SetColumn(lrHint, 1);
            lrHdr.Children.Add(lrHint);
            _paramsRightCol.Children.Add(lrHdr);

            // SplitRows: 3 compact rows (Top / Mid / Bot)
            _lrSplitRowsPanel = new StackPanel();
            _lrSplitRowsPanel.Children.Add(BuildCompactLRRow("AccentTop", "顶部", "toplr", out _sldTopLR, out _valTopLR, 7));
            _lrSplitRowsPanel.Children.Add(BuildCompactLRRow("AccentMid", "中区", "midlr", out _sldMidLR, out _valMidLR, 7));
            _lrSplitRowsPanel.Children.Add(BuildCompactLRRow("AccentBot", "下区", "botlr", out _sldBotLR, out _valBotLR, 0));
            _paramsRightCol.Children.Add(_lrSplitRowsPanel);

            // SingleRow: 1 clean row (主区左右)
            _lrSingleRowGrid = BuildCompactLRRow("AccentMid", "主区左右", "midlr", out _sldSingleLR, out _valSingleLR, 0);
            _lrSingleRowGrid.Visibility = Visibility.Collapsed;
            _paramsRightCol.Children.Add(_lrSingleRowGrid);

            Grid.SetColumn(_paramsRightCol, 1);
            grid.Children.Add(_paramsRightCol);

            card.Child = grid;
            return card;
        }

        private void OnCanvasParamsGridSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (_canvasParamsGrid == null || _previewColDef == null || _previewControl == null) return;
            double cardW = _canvasParamsGrid.ActualWidth;
            if (cardW < 100) return;

            double targetCol = Math.Max(168, Math.Min(280, Math.Round(cardW * 0.34)));
            _previewColDef.Width = new GridLength(targetCol);
            _previewControl.Width = targetCol - 6;
            _previewControl.Height = Math.Max(214, Math.Min(320, Math.Round(targetCol * 1.24)));
        }

        private Grid BuildCompactLRRow(string dotColorKey, string label, string key, out Slider slider, out TextBlock valBlock, double bottomMargin)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 0, 0, bottomMargin);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(label.Length > 2 ? 72 : 52) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) });

            StackPanel left = new StackPanel();
            left.Orientation = Orientation.Horizontal;
            left.VerticalAlignment = VerticalAlignment.Center;

            Ellipse dot = new Ellipse();
            dot.Width = 6;
            dot.Height = 6;
            dot.Margin = new Thickness(0, 0, 7, 0);
            dot.SetResourceReference(Shape.FillProperty, dotColorKey);
            left.Children.Add(dot);

            TextBlock lbl = new TextBlock();
            lbl.Text = label;
            lbl.FontSize = 12.5;
            lbl.FontWeight = FontWeights.Medium;
            lbl.SetResourceReference(TextBlock.ForegroundProperty, "InkSecondary");
            left.Children.Add(lbl);

            Grid.SetColumn(left, 0);
            row.Children.Add(left);

            Slider sld = CreateSleekSlider(15, 85, dotColorKey);
            sld.Margin = new Thickness(4, 0, 8, 0);
            sld.ValueChanged += delegate { OnSliderChanged(key, (int)Math.Round(sld.Value), false); };
            Grid.SetColumn(sld, 1);
            row.Children.Add(sld);
            slider = sld;

            TextBlock val = new TextBlock();
            val.FontSize = 12;
            val.FontWeight = FontWeights.SemiBold;
            val.FontFamily = Themes.MonoFontFamily;
            Themes.ApplyTabularFigures(val);
            val.HorizontalAlignment = HorizontalAlignment.Right;
            val.VerticalAlignment = VerticalAlignment.Center;
            val.SetResourceReference(TextBlock.ForegroundProperty, "InkPrimary");
            Grid.SetColumn(val, 2);
            row.Children.Add(val);
            valBlock = val;

            return row;
        }

        private UIElement BuildGlobalInteractionCard()
        {
            Border card = CreateBentoCard(new Thickness(16, 14, 16, 14), 10);

            StackPanel sp = new StackPanel();

            // Drag Snap Mode Segmented Control Row
            Grid segRow = new Grid();
            segRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            segRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock segLbl = new TextBlock();
            segLbl.Text = "拖拽吸附";
            segLbl.FontSize = 13;
            segLbl.FontWeight = FontWeights.Medium;
            segLbl.VerticalAlignment = VerticalAlignment.Center;
            segLbl.SetResourceReference(TextBlock.ForegroundProperty, "InkPrimary");
            segRow.Children.Add(segLbl);

            Border segContainer = new Border();
            segContainer.CornerRadius = new CornerRadius(9);
            segContainer.Padding = new Thickness(2.5);
            segContainer.SetResourceReference(Border.BackgroundProperty, "SegmentBg");

            Grid segGrid = new Grid();
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _rbSnapDirect = CreateSegmentRadio("直拖吸附", 1);
            _rbSnapShift = CreateSegmentRadio("Shift 吸附", 2);
            _rbSnapOff = CreateSegmentRadio("仅快捷键", 0);

            Grid.SetColumn(_rbSnapDirect, 0);
            Grid.SetColumn(_rbSnapShift, 1);
            Grid.SetColumn(_rbSnapOff, 2);
            segGrid.Children.Add(_rbSnapDirect);
            segGrid.Children.Add(_rbSnapShift);
            segGrid.Children.Add(_rbSnapOff);

            segContainer.Child = segGrid;
            Grid.SetColumn(segContainer, 1);
            segRow.Children.Add(segContainer);
            sp.Children.Add(segRow);

            Border div = new Border();
            div.Height = 1;
            div.Margin = new Thickness(0, 12, 0, 12);
            div.SetResourceReference(Border.BackgroundProperty, "DividerLine");
            sp.Children.Add(div);

            TextBlock unusedAutoFitSub;
            sp.Children.Add(BuildToggleRow(
                "无极智能贴合",
                "自动填满同区剩余空位，拉中间边框双向联动对面窗口",
                out _chkAutoFit, out unusedAutoFitSub, 13, delegate
                {
                    if (_isSyncing) return;
                    _controller.Config.SmartAutoFit = (_chkAutoFit.IsChecked == true);
                    if (!_isScreenshotMode) _controller.SaveConfig();
                }));

            sp.Children.Add(BuildToggleRow(
                "锁定此屏顶部留空",
                "阻止当前屏幕窗口最大化或贴靠越过顶部安全线",
                out _chkLockTop, out _lockTopSubtitle, 13, delegate
                {
                    if (_isSyncing) return;
                    MonitorDescriptor m;
                    ScreenProfile p = GetSelectedProfile(out m);
                    if (p == null) return;
                    p.LockTop = (_chkLockTop.IsChecked == true);
                    if (!_isScreenshotMode)
                    {
                        _controller.ApplyLayoutChange(p.ScreenKey, true);
                    }
                    UpdateFooterStatus();
                    if (UiStateMutated != null) UiStateMutated();
                }));

            TextBlock unusedStartupSub;
            sp.Children.Add(BuildToggleRow(
                "开机自动启动",
                "登录 Windows 时静默托盘运行，退出自动恢复工作区",
                out _chkStartup, out unusedStartupSub, 0, delegate
                {
                    if (_isSyncing || _isScreenshotMode) return;
                    _controller.SetStartupEnabled(_chkStartup.IsChecked == true);
                }));

            card.Child = sp;
            return card;
        }

        // ============================================================
        // TAB 2: 快捷键与玩法 (Beginner-Friendly Guide)
        // ============================================================
        private StackPanel BuildGuideTab()
        {
            StackPanel tab = new StackPanel();

            // Card 1: Global Hotkeys Master Toggle
            Border hkCard = CreateBentoCard(new Thickness(16, 14, 16, 14), 10);
            TextBlock unusedHkSub;
            hkCard.Child = BuildToggleRow(
                "启用窗口分区快捷键",
                "游戏或使用 Blender / CAD 时一键防冲突；Win+Alt+S 始终保留",
                out _chkHotkeysEnabled, out unusedHkSub, 0, delegate
                {
                    if (_isSyncing) return;
                    bool next = (_chkHotkeysEnabled.IsChecked == true);
                    _controller.Config.HotkeysEnabled = next;
                    if (!_isScreenshotMode)
                    {
                        _controller.SetHotkeysEnabled(next);
                    }
                    UpdateHotkeyVisualState(next);
                });
            tab.Children.Add(hkCard);

            // Card 2: 3-Step Illustrated Gesture Micro-Cards
            Border gestureCard = CreateBentoCard(new Thickness(16, 14, 16, 14), 10);
            StackPanel gSp = new StackPanel();

            Grid gHdr = new Grid();
            gHdr.Margin = new Thickness(0, 0, 0, 11);
            gHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            gHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock gTitle = new TextBlock();
            gTitle.Text = "3 步零门槛手势玩法";
            gTitle.FontSize = 13.5;
            gTitle.FontWeight = FontWeights.SemiBold;
            gTitle.SetResourceReference(TextBlock.ForegroundProperty, "InkPrimary");
            gHdr.Children.Add(gTitle);

            TextBlock gHint = new TextBlock();
            gHint.Text = "无需记忆，鼠标拖动即刻上手";
            gHint.FontSize = 11.5;
            gHint.VerticalAlignment = VerticalAlignment.Center;
            gHint.SetResourceReference(TextBlock.ForegroundProperty, "InkMuted");
            Grid.SetColumn(gHint, 1);
            gHdr.Children.Add(gHint);
            gSp.Children.Add(gHdr);

            Grid cardsGrid = new Grid();
            cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            UIElement m1 = BuildGestureMicroCard(
                BuildDiagramDragSnap(),
                "1. 直拖即吸附",
                "拖入左 / 中 / 右分镜，松手即刻毛玻璃落位");
            Grid.SetColumn(m1, 0);
            cardsGrid.Children.Add(m1);

            UIElement m2 = BuildGestureMicroCard(
                BuildDiagramRightClickToggle(),
                "2. 拖动中点右键",
                "临时开关本次吸附，自由停靠不弹杂乱菜单");
            Grid.SetColumn(m2, 2);
            cardsGrid.Children.Add(m2);

            UIElement m3 = BuildGestureMicroCard(
                BuildDiagramLinkedResize(),
                "3. 拉边框无极联动",
                "拖拽两窗中间边框，对面窗口无缝同步伸缩");
            Grid.SetColumn(m3, 4);
            cardsGrid.Children.Add(m3);

            gSp.Children.Add(cardsGrid);
            gestureCard.Child = gSp;
            tab.Children.Add(gestureCard);

            // Card 3: Shortcut Reference Sheet
            Border scCard = CreateBentoCard(new Thickness(16, 14, 16, 12), 10);
            StackPanel scSp = new StackPanel();

            Grid scHdr = new Grid();
            scHdr.Margin = new Thickness(0, 0, 0, 11);
            scHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            scHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock scTitle = new TextBlock();
            scTitle.Text = "快捷键速查表";
            scTitle.FontSize = 13.5;
            scTitle.FontWeight = FontWeights.SemiBold;
            scTitle.VerticalAlignment = VerticalAlignment.Center;
            scTitle.SetResourceReference(TextBlock.ForegroundProperty, "InkPrimary");
            scHdr.Children.Add(scTitle);

            Border hkPill = new Border();
            hkPill.CornerRadius = new CornerRadius(10);
            hkPill.Padding = new Thickness(8, 2.5, 9, 2.5);
            hkPill.SetResourceReference(Border.BackgroundProperty, "RecessedBg");
            StackPanel hkPillSp = new StackPanel();
            hkPillSp.Orientation = Orientation.Horizontal;
            hkPillSp.VerticalAlignment = VerticalAlignment.Center;

            _hotkeyBadgeDot = new Ellipse();
            _hotkeyBadgeDot.Width = 6.5;
            _hotkeyBadgeDot.Height = 6.5;
            _hotkeyBadgeDot.Margin = new Thickness(0, 0, 5.5, 0);
            _hotkeyBadgeDot.SetResourceReference(Shape.FillProperty, "StatusOnline");
            hkPillSp.Children.Add(_hotkeyBadgeDot);

            _hotkeyBadgeText = new TextBlock();
            _hotkeyBadgeText.Text = "已启用";
            _hotkeyBadgeText.FontSize = 11.5;
            _hotkeyBadgeText.FontWeight = FontWeights.Medium;
            _hotkeyBadgeText.SetResourceReference(TextBlock.ForegroundProperty, "InkSecondary");
            hkPillSp.Children.Add(_hotkeyBadgeText);

            hkPill.Child = hkPillSp;
            Grid.SetColumn(hkPill, 1);
            scHdr.Children.Add(hkPill);
            scSp.Children.Add(scHdr);

            _snapShortcutRowsPanel = new StackPanel();
            _snapShortcutRowsPanel.Children.Add(BuildKeyRow(new string[] { "Win", "Alt", "1" }, "移至当前屏「中区」（单层模式为全主区）", "AccentMid"));
            _snapShortcutRowsPanel.Children.Add(BuildKeyRow(new string[] { "Win", "Alt", "2" }, "移至当前屏「下区」", "AccentBot"));
            _snapShortcutRowsPanel.Children.Add(BuildKeyRow(new string[] { "Win", "Alt", "3" }, "铺满当前屏「主可用区」", "InkPrimary"));
            _snapShortcutRowsPanel.Children.Add(BuildKeyRow(new string[] { "Win", "Alt", "0" }, "移至「顶部安全区」", "AccentTop"));
            _snapShortcutRowsPanel.Children.Add(BuildKeyRow(new string[] { "Win", "Alt", "← / →" }, "当前分区左 / 右半屏（智能补空）", "AccentMid"));
            _snapShortcutRowsPanel.Children.Add(BuildKeyRow(new string[] { "Win", "Alt", "`" }, "抛至下一块已启用屏幕（跨屏接力）", "AccentTop"));
            scSp.Children.Add(_snapShortcutRowsPanel);

            Border scDiv = new Border();
            scDiv.Height = 1;
            scDiv.Margin = new Thickness(0, 3, 0, 7);
            scDiv.SetResourceReference(Border.BackgroundProperty, "DividerLine");
            scSp.Children.Add(scDiv);

            // Always-on panel toggle shortcut
            scSp.Children.Add(BuildKeyRow(new string[] { "Win", "Alt", "S" }, "打开 / 收起 Koma 面板与参考线（常驻）", "InkPrimary"));

            scCard.Child = scSp;
            tab.Children.Add(scCard);

            return tab;
        }

        private UIElement BuildGestureMicroCard(UIElement diagram, string title, string caption)
        {
            Border card = new Border();
            card.CornerRadius = new CornerRadius(9);
            card.BorderThickness = new Thickness(1);
            card.Padding = new Thickness(12, 12, 12, 12);
            card.SetResourceReference(Border.BackgroundProperty, "MicroCardBg");
            card.SetResourceReference(Border.BorderBrushProperty, "MicroCardBorder");
            card.SnapsToDevicePixels = true;

            StackPanel sp = new StackPanel();

            Border diagHost = new Border();
            diagHost.Height = 56;
            diagHost.Margin = new Thickness(0, 0, 0, 8);
            diagHost.HorizontalAlignment = HorizontalAlignment.Center;
            diagHost.VerticalAlignment = VerticalAlignment.Center;
            diagHost.Child = diagram;
            sp.Children.Add(diagHost);

            TextBlock t = new TextBlock();
            t.Text = title;
            t.FontSize = 13;
            t.FontWeight = FontWeights.Medium;
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.SetResourceReference(TextBlock.ForegroundProperty, "InkPrimary");
            sp.Children.Add(t);

            TextBlock c = new TextBlock();
            c.Text = caption;
            c.FontSize = 11.5;
            c.TextAlignment = TextAlignment.Center;
            c.TextWrapping = TextWrapping.Wrap;
            c.Margin = new Thickness(0, 4, 0, 0);
            c.LineHeight = 18;
            c.SetResourceReference(TextBlock.ForegroundProperty, "InkMuted");
            sp.Children.Add(c);

            card.Child = sp;
            return card;
        }

        private UIElement BuildDiagramDragSnap()
        {
            Canvas cv = new Canvas();
            cv.Width = 110;
            cv.Height = 52;

            // Screen frame
            Rectangle screen = new Rectangle();
            screen.Width = 92;
            screen.Height = 46;
            screen.RadiusX = 5;
            screen.RadiusY = 5;
            screen.StrokeThickness = 1.2;
            screen.SetResourceReference(Shape.FillProperty, "CardBg");
            screen.SetResourceReference(Shape.StrokeProperty, "MonitorTileBorder");
            Canvas.SetLeft(screen, 9);
            Canvas.SetTop(screen, 3);
            cv.Children.Add(screen);

            // Target snapped zone (right half glowing Cobalt)
            Rectangle targetZone = new Rectangle();
            targetZone.Width = 40;
            targetZone.Height = 36;
            targetZone.RadiusX = 3.5;
            targetZone.RadiusY = 3.5;
            targetZone.StrokeThickness = 1.4;
            targetZone.SetResourceReference(Shape.FillProperty, "AccentMidSoft");
            targetZone.SetResourceReference(Shape.StrokeProperty, "AccentMid");
            Canvas.SetLeft(targetZone, 56);
            Canvas.SetTop(targetZone, 8);
            cv.Children.Add(targetZone);

            // Floating dragged window gliding into target zone
            Rectangle dragWin = new Rectangle();
            dragWin.Width = 34;
            dragWin.Height = 24;
            dragWin.RadiusX = 3;
            dragWin.RadiusY = 3;
            dragWin.StrokeThickness = 1.2;
            dragWin.SetResourceReference(Shape.FillProperty, "RecessedBg");
            dragWin.SetResourceReference(Shape.StrokeProperty, "InkSecondary");
            Canvas.SetLeft(dragWin, 15);
            Canvas.SetTop(dragWin, 14);
            cv.Children.Add(dragWin);

            // Motion arrow from dragged window to snapped zone
            Path arrow = new Path();
            arrow.Data = Geometry.Parse("M 43,26 L 62,26 M 57,21.5 L 62.5,26 L 57,30.5");
            arrow.StrokeThickness = 1.6;
            arrow.StrokeStartLineCap = PenLineCap.Round;
            arrow.StrokeEndLineCap = PenLineCap.Round;
            arrow.StrokeLineJoin = PenLineJoin.Round;
            arrow.SetResourceReference(Shape.StrokeProperty, "AccentMid");
            cv.Children.Add(arrow);

            return cv;
        }

        private UIElement BuildDiagramRightClickToggle()
        {
            Canvas cv = new Canvas();
            cv.Width = 110;
            cv.Height = 52;

            // Minimalist Mouse body
            Rectangle mouseBody = new Rectangle();
            mouseBody.Width = 28;
            mouseBody.Height = 40;
            mouseBody.RadiusX = 12;
            mouseBody.RadiusY = 12;
            mouseBody.StrokeThickness = 1.4;
            mouseBody.SetResourceReference(Shape.FillProperty, "CardBg");
            mouseBody.SetResourceReference(Shape.StrokeProperty, "InkSecondary");
            Canvas.SetLeft(mouseBody, 22);
            Canvas.SetTop(mouseBody, 6);
            cv.Children.Add(mouseBody);

            // Highlighted Right Click Button quadrant (Vermilion!)
            Path rightBtn = new Path();
            rightBtn.Data = Geometry.Parse("M 36,6.8 L 38,6.8 A 11,11 0 0 1 49.2,17.8 L 49.2,23 L 36,23 Z");
            rightBtn.SetResourceReference(Shape.FillProperty, "AccentTop");
            cv.Children.Add(rightBtn);

            // Mouse center separator lines
            Line midH = new Line();
            midH.X1 = 23; midH.X2 = 49; midH.Y1 = 23; midH.Y2 = 23;
            midH.StrokeThickness = 1.1;
            midH.SetResourceReference(Shape.StrokeProperty, "MonitorTileBorder");
            cv.Children.Add(midH);

            Line midV = new Line();
            midV.X1 = 36; midV.X2 = 36; midV.Y1 = 7; midV.Y2 = 23;
            midV.StrokeThickness = 1.1;
            midV.SetResourceReference(Shape.StrokeProperty, "MonitorTileBorder");
            cv.Children.Add(midV);

            // Clean ON/OFF pill indicator to the right
            Border togglePill = new Border();
            togglePill.CornerRadius = new CornerRadius(6);
            togglePill.BorderThickness = new Thickness(1);
            togglePill.Padding = new Thickness(6, 2.5, 6, 2.5);
            togglePill.SetResourceReference(Border.BackgroundProperty, "CardBg");
            togglePill.SetResourceReference(Border.BorderBrushProperty, "AccentTop");
            TextBlock pillTxt = new TextBlock();
            pillTxt.Text = "吸附";
            pillTxt.FontSize = 10;
            pillTxt.FontWeight = FontWeights.Medium;
            pillTxt.SetResourceReference(TextBlock.ForegroundProperty, "AccentTop");
            togglePill.Child = pillTxt;
            Canvas.SetLeft(togglePill, 58);
            Canvas.SetTop(togglePill, 15);
            cv.Children.Add(togglePill);

            return cv;
        }

        private UIElement BuildDiagramLinkedResize()
        {
            Canvas cv = new Canvas();
            cv.Width = 110;
            cv.Height = 52;

            // Left panel (Cobalt)
            Rectangle leftP = new Rectangle();
            leftP.Width = 42;
            leftP.Height = 38;
            leftP.RadiusX = 4;
            leftP.RadiusY = 4;
            leftP.StrokeThickness = 1.2;
            leftP.SetResourceReference(Shape.FillProperty, "AccentMidSoft");
            leftP.SetResourceReference(Shape.StrokeProperty, "AccentMid");
            Canvas.SetLeft(leftP, 8);
            Canvas.SetTop(leftP, 7);
            cv.Children.Add(leftP);

            // Right panel (Emerald)
            Rectangle rightP = new Rectangle();
            rightP.Width = 42;
            rightP.Height = 38;
            rightP.RadiusX = 4;
            rightP.RadiusY = 4;
            rightP.StrokeThickness = 1.2;
            rightP.SetResourceReference(Shape.FillProperty, "AccentBotSoft");
            rightP.SetResourceReference(Shape.StrokeProperty, "AccentBot");
            Canvas.SetLeft(rightP, 60);
            Canvas.SetTop(rightP, 7);
            cv.Children.Add(rightP);

            // Central linked resize bar
            Line div = new Line();
            div.X1 = 55; div.X2 = 55; div.Y1 = 5; div.Y2 = 47;
            div.StrokeThickness = 2.0;
            div.SetResourceReference(Shape.StrokeProperty, "InkPrimary");
            cv.Children.Add(div);

            // Bidirectional arrows <->
            Path biArrow = new Path();
            biArrow.Data = Geometry.Parse("M 42,26 L 68,26 M 46,22 L 41.5,26 L 46,30 M 64,22 L 68.5,26 L 64,30");
            biArrow.StrokeThickness = 1.6;
            biArrow.StrokeStartLineCap = PenLineCap.Round;
            biArrow.StrokeEndLineCap = PenLineCap.Round;
            biArrow.StrokeLineJoin = PenLineJoin.Round;
            biArrow.SetResourceReference(Shape.StrokeProperty, "InkPrimary");
            cv.Children.Add(biArrow);

            return cv;
        }

        private UIElement BuildKeyRow(string[] keys, string desc, string dotColorKey)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 0, 0, 8);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(178) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel keySp = new StackPanel();
            keySp.Orientation = Orientation.Horizontal;
            keySp.VerticalAlignment = VerticalAlignment.Center;

            for (int i = 0; i < keys.Length; i++)
            {
                if (i > 0)
                {
                    TextBlock plus = new TextBlock();
                    plus.Text = "+";
                    plus.FontSize = 11;
                    plus.Margin = new Thickness(4, 0, 4, 0);
                    plus.VerticalAlignment = VerticalAlignment.Center;
                    plus.SetResourceReference(TextBlock.ForegroundProperty, "InkMuted");
                    keySp.Children.Add(plus);
                }

                Border cap = new Border();
                cap.CornerRadius = new CornerRadius(5);
                cap.BorderThickness = new Thickness(1);
                cap.Padding = new Thickness(7, 2.5, 7, 2.5);
                cap.SetResourceReference(Border.BackgroundProperty, "KeycapBg");
                cap.SetResourceReference(Border.BorderBrushProperty, "KeycapBorder");

                TextBlock kt = new TextBlock();
                kt.Text = keys[i];
                kt.FontSize = 11;
                kt.FontWeight = FontWeights.SemiBold;
                kt.FontFamily = Themes.MonoFontFamily;
                Themes.ApplyTabularFigures(kt);
                kt.SetResourceReference(TextBlock.ForegroundProperty, "KeycapFg");
                cap.Child = kt;
                keySp.Children.Add(cap);
            }

            Grid.SetColumn(keySp, 0);
            row.Children.Add(keySp);

            Grid descGrid = new Grid();
            descGrid.VerticalAlignment = VerticalAlignment.Center;
            descGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            descGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Ellipse dot = new Ellipse();
            dot.Width = 6;
            dot.Height = 6;
            dot.Margin = new Thickness(0, 0, 8, 0);
            dot.VerticalAlignment = VerticalAlignment.Center;
            dot.SetResourceReference(Shape.FillProperty, dotColorKey);
            Grid.SetColumn(dot, 0);
            descGrid.Children.Add(dot);

            TextBlock dt = new TextBlock();
            dt.Text = desc;
            dt.FontSize = 12.5;
            dt.TextWrapping = TextWrapping.Wrap;
            dt.VerticalAlignment = VerticalAlignment.Center;
            dt.SetResourceReference(TextBlock.ForegroundProperty, "InkPrimary");
            Grid.SetColumn(dt, 1);
            descGrid.Children.Add(dt);

            Grid.SetColumn(descGrid, 1);
            row.Children.Add(descGrid);

            return row;
        }

        // ============================================================
        // FOOTER
        // ============================================================
        private UIElement BuildFooter()
        {
            Grid footer = new Grid();
            footer.Margin = new Thickness(0, 2, 0, 0);
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel();
            left.Orientation = Orientation.Horizontal;
            left.VerticalAlignment = VerticalAlignment.Center;

            _btnResetScreen = new Button();
            _btnResetScreen.Content = "重置此屏默认";
            _btnResetScreen.SetResourceReference(StyleProperty, "GhostButtonStyle");
            _btnResetScreen.Margin = new Thickness(0, 0, 10, 0);
            _btnResetScreen.Click += delegate
            {
                MonitorDescriptor mon;
                ScreenProfile p = GetSelectedProfile(out mon);
                if (p == null) return;
                if (_isScreenshotMode)
                {
                    p.ResetToOrientationDefaults(mon != null && mon.IsPortrait);
                }
                else
                {
                    _controller.ResetScreenDefaults(p.ScreenKey);
                }
                SyncFromController();
                if (LayoutPreviewNeedsRefresh != null) LayoutPreviewNeedsRefresh();
                if (UiStateMutated != null) UiStateMutated();
            };
            left.Children.Add(_btnResetScreen);

            _footerStatusText = new TextBlock();
            _footerStatusText.FontSize = 12;
            _footerStatusText.VerticalAlignment = VerticalAlignment.Center;
            _footerStatusText.TextTrimming = TextTrimming.CharacterEllipsis;
            _footerStatusText.SetResourceReference(TextBlock.ForegroundProperty, "InkMuted");
            left.Children.Add(_footerStatusText);

            Grid.SetColumn(left, 0);
            footer.Children.Add(left);

            // Right Primary Ink CTA Button
            Button btnDone = new Button();
            btnDone.SetResourceReference(StyleProperty, "PrimaryInkButtonStyle");
            btnDone.Padding = new Thickness(15, 8, 12, 8);

            StackPanel ctaContent = new StackPanel();
            ctaContent.Orientation = Orientation.Horizontal;
            ctaContent.VerticalAlignment = VerticalAlignment.Center;

            TextBlock ctaText = new TextBlock();
            ctaText.Text = "完成并隐藏参考线";
            ctaText.VerticalAlignment = VerticalAlignment.Center;
            ctaContent.Children.Add(ctaText);

            Border keyPill = new Border();
            keyPill.CornerRadius = new CornerRadius(5);
            keyPill.Padding = new Thickness(6, 2, 6, 2);
            keyPill.Margin = new Thickness(9, 0, 0, 0);
            keyPill.VerticalAlignment = VerticalAlignment.Center;
            keyPill.SetResourceReference(Border.BackgroundProperty, "PrimaryBtnKeycapBg");

            TextBlock keyTxt = new TextBlock();
            keyTxt.Text = "Win+Alt+S";
            keyTxt.FontSize = 10.5;
            keyTxt.FontWeight = FontWeights.SemiBold;
            keyTxt.FontFamily = Themes.MonoFontFamily;
            Themes.ApplyTabularFigures(keyTxt);
            keyTxt.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryBtnKeycapFg");
            keyPill.Child = keyTxt;
            ctaContent.Children.Add(keyPill);

            btnDone.Content = ctaContent;
            btnDone.Click += delegate
            {
                if (_isScreenshotMode) Application.Current.Shutdown(0);
                else HidePanel();
            };

            Grid.SetColumn(btnDone, 1);
            footer.Children.Add(btnDone);

            return footer;
        }

        // ============================================================
        // SHARED COMPONENT HELPERS & STATE HANDLERS
        // ============================================================
        private RadioButton CreateSegmentRadio(string text, int modeValue)
        {
            RadioButton rb = new RadioButton();
            rb.GroupName = "KomaDragSnapModeGroup";
            rb.Content = text;
            rb.SetResourceReference(StyleProperty, "SegmentRadioStyle");
            rb.Checked += delegate
            {
                if (_isSyncing) return;
                _controller.Config.DragSnapMode = modeValue;
                if (!_isScreenshotMode) _controller.SaveConfig();
            };
            return rb;
        }

        private UIElement BuildToggleRow(string title, string subtitle, out CheckBox toggle, out TextBlock subtitleBlock, double bottomMargin, Action onChanged)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 0, 0, bottomMargin);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel textCol = new StackPanel();
            textCol.VerticalAlignment = VerticalAlignment.Center;
            textCol.Margin = new Thickness(0, 0, 12, 0);

            TextBlock t = new TextBlock();
            t.Text = title;
            t.FontSize = 13.5;
            t.FontWeight = FontWeights.Medium;
            t.SetResourceReference(TextBlock.ForegroundProperty, "InkPrimary");
            textCol.Children.Add(t);

            TextBlock s = new TextBlock();
            s.Text = subtitle;
            s.FontSize = 12;
            s.LineHeight = 17;
            s.Margin = new Thickness(0, 4, 0, 0);
            s.TextTrimming = TextTrimming.CharacterEllipsis;
            s.SetResourceReference(TextBlock.ForegroundProperty, "InkMuted");
            textCol.Children.Add(s);
            subtitleBlock = s;

            Grid.SetColumn(textCol, 0);
            row.Children.Add(textCol);

            CheckBox cb = new CheckBox();
            cb.SetResourceReference(StyleProperty, "PillToggleStyle");
            cb.Checked += delegate { onChanged(); };
            cb.Unchecked += delegate { onChanged(); };
            Grid.SetColumn(cb, 1);
            row.Children.Add(cb);
            toggle = cb;

            return row;
        }

        private StackPanel CreateDotLabel(string colorKey, string text)
        {
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            sp.VerticalAlignment = VerticalAlignment.Center;

            Ellipse dot = new Ellipse();
            dot.Width = 6;
            dot.Height = 6;
            dot.Margin = new Thickness(0, 0, 6.5, 0);
            dot.SetResourceReference(Shape.FillProperty, colorKey);
            sp.Children.Add(dot);

            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontSize = 13;
            tb.FontWeight = FontWeights.Medium;
            tb.SetResourceReference(TextBlock.ForegroundProperty, "InkPrimary");
            sp.Children.Add(tb);

            return sp;
        }

        private Border CreateValuePill(out TextBlock valText)
        {
            Border pill = new Border();
            pill.CornerRadius = new CornerRadius(6);
            pill.Padding = new Thickness(7.5, 2, 7.5, 2);
            pill.VerticalAlignment = VerticalAlignment.Center;
            pill.SetResourceReference(Border.BackgroundProperty, "RecessedBg");

            valText = new TextBlock();
            valText.FontSize = 11.5;
            valText.FontWeight = FontWeights.SemiBold;
            valText.FontFamily = Themes.MonoFontFamily;
            Themes.ApplyTabularFigures(valText);
            valText.SetResourceReference(TextBlock.ForegroundProperty, "InkPrimary");
            pill.Child = valText;

            return pill;
        }

        private Slider CreateSleekSlider(double min, double max, string accentBrushKey)
        {
            Slider s = new Slider();
            s.Minimum = min;
            s.Maximum = max;
            s.SmallChange = 1;
            s.LargeChange = 5;
            s.SetResourceReference(StyleProperty, "SleekSliderStyle");
            s.SetResourceReference(Control.ForegroundProperty, accentBrushKey);
            return s;
        }

        private void StepTopPct(int delta)
        {
            MonitorDescriptor mon;
            ScreenProfile p = GetSelectedProfile(out mon);
            if (p == null) return;

            int next = p.TopPct + delta;
            if (next < 0) next = 0;
            if (next > 50) next = 50;
            if (next == p.TopPct) return;

            _isSyncing = true;
            p.TopPct = next;
            _sldTop.Value = next;
            _isSyncing = false;

            UpdateValueLabels();
            RefreshTopologyAndPreview();
            if (!_isScreenshotMode) _controller.ApplyLayoutChange(p.ScreenKey, true);
            if (LayoutPreviewNeedsRefresh != null) LayoutPreviewNeedsRefresh();
        }

        private void OnSliderChanged(string key, int val, bool commitNow)
        {
            if (_isSyncing) return;
            MonitorDescriptor mon;
            ScreenProfile p = GetSelectedProfile(out mon);
            if (p == null) return;

            _isSyncing = true;
            try
            {
                ApplyProfileField(p, key, val);
                if (key == "midlr")
                {
                    _sldMidLR.Value = val;
                    _sldSingleLR.Value = val;
                }
            }
            finally
            {
                _isSyncing = false;
            }

            UpdateValueLabels();
            RefreshTopologyAndPreview();
            if (!_isScreenshotMode) _controller.ApplyLayoutChange(p.ScreenKey, commitNow);
            if (LayoutPreviewNeedsRefresh != null) LayoutPreviewNeedsRefresh();
        }

        private void OnPreviewControlValueChanged(string key, int val, bool isCommit)
        {
            if (_isSyncing) return;
            MonitorDescriptor mon;
            ScreenProfile p = GetSelectedProfile(out mon);
            if (p == null) return;

            _isSyncing = true;
            try
            {
                ApplyProfileField(p, key, val);
                if (key == "top") _sldTop.Value = val;
                else if (key == "split") _sldSplit.Value = val;
                else if (key == "toplr") _sldTopLR.Value = val;
                else if (key == "midlr")
                {
                    _sldMidLR.Value = val;
                    _sldSingleLR.Value = val;
                }
                else if (key == "botlr") _sldBotLR.Value = val;
                UpdateValueLabels();
            }
            finally
            {
                _isSyncing = false;
            }

            if (!_isScreenshotMode) _controller.ApplyLayoutChange(p.ScreenKey, isCommit);
            if (LayoutPreviewNeedsRefresh != null) LayoutPreviewNeedsRefresh();
        }

        private static void ApplyProfileField(ScreenProfile p, string key, int val)
        {
            if (key == "top") p.TopPct = val;
            else if (key == "split") p.SplitPct = val;
            else if (key == "gap") p.GapPx = val;
            else if (key == "toplr") p.TopLRPct = val;
            else if (key == "midlr") p.MidLRPct = val;
            else if (key == "botlr") p.BotLRPct = val;
        }

        private void CommitLayoutSoon()
        {
            if (_isSyncing || _isScreenshotMode) return;
            MonitorDescriptor mon;
            ScreenProfile p = GetSelectedProfile(out mon);
            if (p == null) return;
            _controller.ApplyLayoutChange(p.ScreenKey, true);
        }
    }
}
