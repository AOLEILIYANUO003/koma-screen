using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Koma
{
    public static class Program
    {
        private const string SingleInstanceMutexName = "Global\\Koma_SingleInstance";
        private const string ShowPanelMessageName = "Koma_ShowPanel_Msg";
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegisterWindowMessage(string lpString);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);

        private static Application _app;
        private static bool _themeApplied;
        private static KomaController _controller;
        private static TrayManager _tray;
        private static TrayPopupWindow _trayPopup;
        private static MainWindow _mainWindow;
        private static SnapOverlayWindow _snapOverlay;
        private static LayoutOverlayWindow _layoutOverlay;
        private static HwndSource _msgSource;
        private static int _wmShowPanel;
        private static bool _isCleanedUp;
        private static string _activeThemeOverride;
        private static bool _isScreenshotMode;
        private static IList<MonitorDescriptor> _demoMonitors;
        private static string _demoSelectedKey;
        private static int _demoWidth;
        private static int _demoHeight;
        private static DispatcherTimer _idleReclaimTimer;
        private static DispatcherTimer _startupTrimTimer;

        [STAThread]
        public static int Main(string[] args)
        {
            // Utility flag: generate app.ico and exit
            if (args != null && args.Length >= 2 && string.Equals(args[0], "--gen-icon", StringComparison.OrdinalIgnoreCase))
            {
                IconFactory.GenerateIcoFile(args[1]);
                return 0;
            }

            bool demoPanel = false;
            bool demoTrayMenu = false;
            int demoScreenCount = 0;
            int demoWidth = 0;
            int demoHeight = 0;
            string initialTab = "layout";
            _activeThemeOverride = null;
            _isScreenshotMode = false;

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = (args[i] ?? "").Trim();
                    if (string.Equals(a, "--screenshot-mode", StringComparison.OrdinalIgnoreCase))
                    {
                        _isScreenshotMode = true;
                        demoPanel = true;
                    }
                    else if (string.Equals(a, "--demo-tray-menu", StringComparison.OrdinalIgnoreCase))
                    {
                        _isScreenshotMode = true;
                        demoTrayMenu = true;
                    }
                    else if (a.StartsWith("--theme=", StringComparison.OrdinalIgnoreCase))
                    {
                        string val = a.Substring("--theme=".Length).Trim().ToLowerInvariant();
                        if (val == "light" || val == "dark")
                        {
                            _activeThemeOverride = val;
                        }
                    }
                    else if (a.StartsWith("--tab=", StringComparison.OrdinalIgnoreCase))
                    {
                        string val = a.Substring("--tab=".Length).Trim().ToLowerInvariant();
                        if (val == "guide" || val == "layout")
                        {
                            initialTab = val;
                        }
                    }
                    else if (a.StartsWith("--demo-screens=", StringComparison.OrdinalIgnoreCase))
                    {
                        string val = a.Substring("--demo-screens=".Length).Trim();
                        int parsed;
                        if (int.TryParse(val, out parsed) && parsed >= 2 && parsed <= 4)
                        {
                            demoScreenCount = parsed;
                        }
                    }
                    else if (a.StartsWith("--width=", StringComparison.OrdinalIgnoreCase))
                    {
                        string val = a.Substring("--width=".Length).Trim();
                        int parsed;
                        if (int.TryParse(val, out parsed) && parsed > 0)
                        {
                            demoWidth = parsed;
                        }
                    }
                    else if (a.StartsWith("--height=", StringComparison.OrdinalIgnoreCase))
                    {
                        string val = a.Substring("--height=".Length).Trim();
                        int parsed;
                        if (int.TryParse(val, out parsed) && parsed > 0)
                        {
                            demoHeight = parsed;
                        }
                    }
                }
            }

            _wmShowPanel = RegisterWindowMessage(ShowPanelMessageName);

            Mutex instanceMutex = null;
            bool createdNew = true;

            if (!_isScreenshotMode)
            {
                try
                {
                    instanceMutex = new Mutex(true, SingleInstanceMutexName, out createdNew);
                }
                catch
                {
                    createdNew = true;
                }

                if (!createdNew)
                {
                    if (_wmShowPanel != 0)
                    {
                        PostMessage(HWND_BROADCAST, _wmShowPanel, IntPtr.Zero, IntPtr.Zero);
                    }
                    if (instanceMutex != null) instanceMutex.Dispose();
                    return 0;
                }
            }

            try
            {
                RunApplication(demoPanel, demoTrayMenu, initialTab, demoScreenCount, demoWidth, demoHeight);
            }
            finally
            {
                CleanupResources();
                if (instanceMutex != null)
                {
                    try
                    {
                        if (createdNew) instanceMutex.ReleaseMutex();
                    }
                    catch { }
                    instanceMutex.Dispose();
                }
            }

            return 0;
        }

        private static void RunApplication(bool demoPanel, bool demoTrayMenu, string initialTab, int demoScreenCount, int demoWidth, int demoHeight)
        {
            // Software-only 2D rendering eliminates ~150MB of GPU driver/shader compiler DLLs & ~15 threads
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

            // Ensure WPF pack://application:,,,/ resolves embedded Koma.g.resources reliably
            if (Application.ResourceAssembly == null)
            {
                Application.ResourceAssembly = typeof(Program).Assembly;
            }
            _app = new Application();
            _app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _themeApplied = false;
            _demoWidth = demoWidth;
            _demoHeight = demoHeight;

            _controller = new KomaController();

            // Hidden message window for hotkeys, display change, and single-instance show broadcast
            HwndSourceParameters msgParams = new HwndSourceParameters("Koma_MsgSink");
            msgParams.Width = 0;
            msgParams.Height = 0;
            msgParams.PositionX = -32000;
            msgParams.PositionY = -32000;
            msgParams.WindowStyle = 0;
            _msgSource = new HwndSource(msgParams);
            _msgSource.AddHook(WndProcHook);

            if (!_isScreenshotMode)
            {
                _controller.Initialize(_msgSource.Handle);
                _controller.RegisterIgnoredHwnd(_msgSource.Handle);
            }

            // Optional simulated multi-monitor topology for screenshot QA (--demo-screens=3)
            _demoMonitors = null;
            _demoSelectedKey = null;
            if (_isScreenshotMode && demoScreenCount >= 3)
            {
                _demoMonitors = BuildDemoMonitors(demoScreenCount, _controller.Config, out _demoSelectedKey);
            }

            // System Tray Icon (ZERO WinForms ContextMenuStrip)
            if (!_isScreenshotMode)
            {
                _tray = new TrayManager();
                _tray.TogglePanelRequested += delegate { TogglePanel(); };
                _tray.RightClickRequested += delegate
                {
                    _app.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        CancelIdleReclaim();
                        EnsureTrayPopup().ShowAtCursor();
                    }));
                };
                UpdateTrayVisuals();
            }

            // Engine events -> UI
            _controller.TogglePanelRequested += delegate
            {
                _app.Dispatcher.BeginInvoke(new Action(TogglePanel));
            };
            _controller.ConfigChangedExternally += delegate(string changedKey)
            {
                _app.Dispatcher.BeginInvoke(new Action(delegate
                {
                    SyncAllUi();
                }));
            };
            _controller.StateChanged += delegate
            {
                _app.Dispatcher.BeginInvoke(new Action(delegate
                {
                    SyncAllUi();
                }));
            };
            _controller.SnapOverlayChanged += delegate(object s, SnapPreviewEventArgs e)
            {
                _app.Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (e != null && e.Visible)
                    {
                        EnsureSnapOverlay().UpdatePreview(e, IsCurrentDark());
                    }
                    else if (_snapOverlay != null)
                    {
                        _snapOverlay.UpdatePreview(e, IsCurrentDark());
                    }
                }));
            };

            // Guaranteed cleanup on exit / Windows logoff / shutdown
            _app.Exit += delegate { CleanupResources(); };
            _app.SessionEnding += delegate { CleanupResources(); };
            AppDomain.CurrentDomain.ProcessExit += delegate { CleanupResources(); };

            if (demoTrayMenu)
            {
                _app.Dispatcher.BeginInvoke(new Action(delegate
                {
                    EnsureTrayPopup().ShowCenteredDemo();
                }));
            }
            else if (demoPanel || _controller.IsFirstRun)
            {
                _app.Dispatcher.BeginInvoke(new Action(delegate
                {
                    ShowPanel(initialTab);
                }));
            }
            else if (!_isScreenshotMode)
            {
                _startupTrimTimer = new DispatcherTimer();
                _startupTrimTimer.Interval = TimeSpan.FromSeconds(3);
                _startupTrimTimer.Tick += delegate
                {
                    _startupTrimTimer.Stop();
                    _startupTrimTimer = null;
                    TrimWorkingSet();
                };
                _startupTrimTimer.Start();
            }

            _app.Run();
        }

        private static void EnsureThemeApplied()
        {
            if (_themeApplied || _app == null) return;
            string effectiveTheme = !string.IsNullOrEmpty(_activeThemeOverride)
                ? _activeThemeOverride
                : (_controller != null && _controller.Config != null ? _controller.Config.Theme : "light");
            Themes.ApplyTheme(_app, effectiveTheme);
            _themeApplied = true;
        }

        private static SnapOverlayWindow EnsureSnapOverlay()
        {
            if (_snapOverlay == null)
            {
                EnsureThemeApplied();
                SnapOverlayWindow w = new SnapOverlayWindow();
                _snapOverlay = w;
                w.HandleReady += delegate(IntPtr h)
                {
                    if (_controller != null && h != IntPtr.Zero) _controller.RegisterIgnoredHwnd(h);
                };
                w.Closed += delegate
                {
                    if (_controller != null && w.Handle != IntPtr.Zero) _controller.UnregisterIgnoredHwnd(w.Handle);
                    if (_snapOverlay == w) _snapOverlay = null;
                };
            }
            return _snapOverlay;
        }

        private static LayoutOverlayWindow EnsureLayoutOverlay()
        {
            if (_layoutOverlay == null)
            {
                EnsureThemeApplied();
                LayoutOverlayWindow w = new LayoutOverlayWindow();
                _layoutOverlay = w;
                w.HandleReady += delegate(IntPtr h)
                {
                    if (_controller != null && h != IntPtr.Zero) _controller.RegisterIgnoredHwnd(h);
                };
                w.Closed += delegate
                {
                    if (_controller != null && w.Handle != IntPtr.Zero) _controller.UnregisterIgnoredHwnd(w.Handle);
                    if (_layoutOverlay == w) _layoutOverlay = null;
                };
            }
            return _layoutOverlay;
        }

        private static TrayPopupWindow EnsureTrayPopup()
        {
            if (_trayPopup == null)
            {
                EnsureThemeApplied();
                TrayPopupWindow w = new TrayPopupWindow(_controller, IsCurrentDark());
                _trayPopup = w;
                w.Closed += delegate
                {
                    if (_controller != null && w.Handle != IntPtr.Zero) _controller.UnregisterIgnoredHwnd(w.Handle);
                    if (_trayPopup == w) _trayPopup = null;
                };
                if (_demoMonitors != null) _trayPopup.SetDemoMonitorsOverride(_demoMonitors);
                _trayPopup.HandleReady += delegate(IntPtr h)
                {
                    if (_controller != null && h != IntPtr.Zero) _controller.RegisterIgnoredHwnd(h);
                };
                _trayPopup.OpenPanelRequested += delegate { ShowPanel("layout"); };
                _trayPopup.OpenGuideRequested += delegate { ShowPanel("guide"); };
                _trayPopup.ToggleThemeRequested += delegate
                {
                    string nextTheme = IsCurrentDark() ? "light" : "dark";
                    ApplyThemeChange(_app, nextTheme, !_isScreenshotMode);
                };
                _trayPopup.RefreshMonitorsRequested += delegate
                {
                    if (!_isScreenshotMode)
                    {
                        _controller.RefreshMonitorsAndApply();
                    }
                    SyncAllUi();
                };
                _trayPopup.ScreenToggled += delegate(string screenKey, bool enabled)
                {
                    MonitorDescriptor m = _controller.GetMonitor(screenKey);
                    ScreenProfile p = _controller.Config.GetOrCreateProfile(screenKey, m != null && m.IsPrimary, m != null && m.IsPortrait);
                    p.Enabled = enabled;
                    if (!_isScreenshotMode)
                    {
                        _controller.ApplyLayoutChange(screenKey, true);
                    }
                    SyncAllUi();
                };
                _trayPopup.PopupHidden += delegate
                {
                    ScheduleIdleReclaim();
                };
                _trayPopup.ExitRequested += delegate { _app.Shutdown(0); };
            }
            return _trayPopup;
        }

        private static MainWindow EnsureMainWindow()
        {
            if (_mainWindow == null)
            {
                EnsureThemeApplied();
                MainWindow w = new MainWindow(_controller, IsCurrentDark(), _isScreenshotMode);
                _mainWindow = w;
                w.Closed += delegate
                {
                    if (_controller != null && w.Handle != IntPtr.Zero) _controller.UnregisterIgnoredHwnd(w.Handle);
                    if (_mainWindow == w) _mainWindow = null;
                };
                if (_isScreenshotMode && (_demoWidth > 0 || _demoHeight > 0))
                {
                    _mainWindow.ApplyDemoWindowSize(_demoWidth, _demoHeight);
                }
                if (_demoMonitors != null) _mainWindow.SetDemoMonitorsOverride(_demoMonitors, _demoSelectedKey);
                _mainWindow.HandleReady += delegate(IntPtr h)
                {
                    if (_controller != null && h != IntPtr.Zero) _controller.RegisterIgnoredHwnd(h);
                };
                _mainWindow.ThemeToggleRequested += delegate(string nextTheme)
                {
                    ApplyThemeChange(_app, nextTheme, !_isScreenshotMode);
                };
                _mainWindow.LayoutPreviewNeedsRefresh += delegate
                {
                    RefreshLayoutOverlay();
                };
                _mainWindow.PanelHidden += delegate
                {
                    if (_layoutOverlay != null) _layoutOverlay.HideLayout();
                    ScheduleIdleReclaim();
                };
                _mainWindow.UiStateMutated += delegate
                {
                    UpdateTrayVisuals();
                    if (_trayPopup != null && _trayPopup.IsVisible)
                    {
                        _trayPopup.RefreshContent();
                    }
                };
            }
            return _mainWindow;
        }

        private static void ScheduleIdleReclaim()
        {
            if (_isScreenshotMode || _isCleanedUp) return;
            if (_idleReclaimTimer == null)
            {
                _idleReclaimTimer = new DispatcherTimer();
                _idleReclaimTimer.Interval = TimeSpan.FromSeconds(15);
                _idleReclaimTimer.Tick += delegate { ReclaimIdleUiAndTrim(); };
            }
            _idleReclaimTimer.Stop();
            _idleReclaimTimer.Start();
        }

        private static void CancelIdleReclaim()
        {
            if (_idleReclaimTimer != null)
            {
                _idleReclaimTimer.Stop();
            }
        }

        private static void ReclaimIdleUiAndTrim()
        {
            CancelIdleReclaim();
            bool reclaimedAny = false;

            if (_mainWindow != null && !_mainWindow.IsVisible)
            {
                IntPtr h = _mainWindow.Handle;
                if (_controller != null && h != IntPtr.Zero) _controller.UnregisterIgnoredHwnd(h);
                try { _mainWindow.ForceCloseForIdle(); } catch { }
                _mainWindow = null;
                reclaimedAny = true;
            }

            if (_layoutOverlay != null && !_layoutOverlay.IsVisible)
            {
                IntPtr h = _layoutOverlay.Handle;
                if (_controller != null && h != IntPtr.Zero) _controller.UnregisterIgnoredHwnd(h);
                try { _layoutOverlay.Close(); } catch { }
                _layoutOverlay = null;
                reclaimedAny = true;
            }

            if (_trayPopup != null && !_trayPopup.IsVisible)
            {
                IntPtr h = _trayPopup.Handle;
                if (_controller != null && h != IntPtr.Zero) _controller.UnregisterIgnoredHwnd(h);
                try { _trayPopup.ForceCloseForIdle(); } catch { }
                _trayPopup = null;
                reclaimedAny = true;
            }

            if (reclaimedAny)
            {
                TrimWorkingSet();
            }
        }

        private static void TrimWorkingSet()
        {
            try
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true);
                GC.WaitForPendingFinalizers();
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true);
                SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
            }
            catch { }
        }

        private static IList<MonitorDescriptor> BuildDemoMonitors(int count, AppConfig cfg, out string selectedKey)
        {
            List<MonitorDescriptor> list = new List<MonitorDescriptor>();

            MonitorDescriptor m1 = new MonitorDescriptor();
            m1.DisplayNumber = 1;
            m1.ScreenKey = "DEMO_L";
            m1.FriendlyName = "左侧竖屏";
            m1.IsPrimary = false;
            m1.IsPortrait = true;
            m1.MonL = -1440; m1.MonT = -560; m1.MonR = 0; m1.MonB = 2000;
            m1.MonW = 1440; m1.MonH = 2560;
            m1.WorkL = -1440; m1.WorkT = -560; m1.WorkR = 0; m1.WorkB = 1960;
            m1.ResolutionLabel = "1440×2560";
            list.Add(m1);

            MonitorDescriptor m2 = new MonitorDescriptor();
            m2.DisplayNumber = 2;
            m2.ScreenKey = "DEMO_C";
            m2.FriendlyName = "中央主屏";
            m2.IsPrimary = true;
            m2.IsPortrait = false;
            m2.MonL = 0; m2.MonT = 0; m2.MonR = 2560; m2.MonB = 1440;
            m2.MonW = 2560; m2.MonH = 1440;
            m2.WorkL = 0; m2.WorkT = 0; m2.WorkR = 2560; m2.WorkB = 1400;
            m2.ResolutionLabel = "2560×1440";
            list.Add(m2);

            MonitorDescriptor m3 = new MonitorDescriptor();
            m3.DisplayNumber = 3;
            m3.ScreenKey = "DEMO_R";
            m3.FriendlyName = "右侧竖屏";
            m3.IsPrimary = false;
            m3.IsPortrait = true;
            m3.MonL = 2560; m3.MonT = -560; m3.MonR = 4000; m3.MonB = 2000;
            m3.MonW = 1440; m3.MonH = 2560;
            m3.WorkL = 2560; m3.WorkT = -560; m3.WorkR = 4000; m3.WorkB = 1960;
            m3.ResolutionLabel = "1440×2560";
            list.Add(m3);

            if (count >= 4)
            {
                MonitorDescriptor m4 = new MonitorDescriptor();
                m4.DisplayNumber = 4;
                m4.ScreenKey = "DEMO_T";
                m4.FriendlyName = "扩展横屏";
                m4.IsPrimary = false;
                m4.IsPortrait = false;
                m4.MonL = 4000; m4.MonT = 0; m4.MonR = 5920; m4.MonB = 1080;
                m4.MonW = 1920; m4.MonH = 1080;
                m4.WorkL = 4000; m4.WorkT = 0; m4.WorkR = 5920; m4.WorkB = 1040;
                m4.ResolutionLabel = "1920×1080";
                list.Add(m4);
            }

            if (cfg != null)
            {
                ScreenProfile p1 = cfg.GetOrCreateProfile(m1.ScreenKey, false, true);
                p1.Enabled = true;
                p1.Mode = LayoutMode.SplitRows;
                p1.TopPct = 20;

                ScreenProfile p2 = cfg.GetOrCreateProfile(m2.ScreenKey, true, false);
                p2.Enabled = false;
                p2.Mode = LayoutMode.SingleRow;

                ScreenProfile p3 = cfg.GetOrCreateProfile(m3.ScreenKey, false, true);
                p3.Enabled = true;
                p3.Mode = LayoutMode.SplitRows;
                p3.TopPct = 25;
                p3.MidLRPct = 62;
            }

            selectedKey = "DEMO_R";
            return list;
        }

        private static bool IsCurrentDark()
        {
            string theme = !string.IsNullOrEmpty(_activeThemeOverride)
                ? _activeThemeOverride
                : (_controller != null && _controller.Config != null ? _controller.Config.Theme : "light");
            return Themes.IsDarkName(theme);
        }

        private static void ApplyThemeChange(Application app, string nextTheme, bool persistConfig)
        {
            if (string.IsNullOrEmpty(nextTheme)) nextTheme = "light";
            if (_isScreenshotMode)
            {
                _activeThemeOverride = nextTheme;
            }
            else
            {
                _activeThemeOverride = null;
                if (_controller != null && _controller.Config != null)
                {
                    _controller.Config.Theme = nextTheme;
                    if (persistConfig) _controller.SaveConfig();
                }
            }

            bool dark = Themes.IsDarkName(nextTheme);
            if (_themeApplied && app != null)
            {
                Themes.ApplyTheme(app, nextTheme);
            }
            if (_mainWindow != null) _mainWindow.SetThemeState(dark);
            if (_trayPopup != null) _trayPopup.SetThemeState(dark);
            UpdateTrayVisuals();
            RefreshLayoutOverlay();
        }

        private static void TogglePanel()
        {
            if (_mainWindow != null && _mainWindow.IsVisible)
            {
                _mainWindow.HidePanel();
            }
            else
            {
                ShowPanel("layout");
            }
        }

        private static void ShowPanel(string tabName)
        {
            CancelIdleReclaim();
            MainWindow mw = EnsureMainWindow();
            mw.SelectTab(tabName);
            mw.ShowAndActivate();
            RefreshLayoutOverlay();
        }

        private static void RefreshLayoutOverlay()
        {
            if (_controller == null) return;
            if (_isScreenshotMode)
            {
                if (_layoutOverlay != null) _layoutOverlay.HideLayout();
                return;
            }
            if (_mainWindow != null && _mainWindow.IsVisible)
            {
                string selKey = _controller.SelectedScreenKey;
                MonitorDescriptor mon = _controller.GetMonitor(selKey);
                ScreenProfile prof = _controller.GetProfile(selKey);
                if (mon != null && prof != null && prof.Enabled)
                {
                    EnsureLayoutOverlay().ShowLayout(_controller.GetZoneRects(selKey), prof, mon, IsCurrentDark());
                    return;
                }
            }
            if (_layoutOverlay != null) _layoutOverlay.HideLayout();
        }

        private static void SyncAllUi()
        {
            if (_mainWindow != null)
            {
                _mainWindow.SyncFromController();
            }
            if (_trayPopup != null && _trayPopup.IsVisible)
            {
                _trayPopup.RefreshContent();
            }
            UpdateTrayVisuals();
            RefreshLayoutOverlay();
        }

        private static void UpdateTrayVisuals()
        {
            if (_tray == null || _controller == null) return;
            _tray.UpdateState(
                _controller.HasAnyEnabledScreen,
                _controller.GetGlobalStatusSummary(),
                IsCurrentDark());
        }

        private static IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (_wmShowPanel != 0 && msg == _wmShowPanel)
            {
                ShowPanel("layout");
                handled = true;
                return IntPtr.Zero;
            }

            if (_controller != null && !_isScreenshotMode)
            {
                if (_controller.ProcessWindowMessage(msg, wParam, lParam))
                {
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        private static void CleanupResources()
        {
            if (_isCleanedUp) return;
            _isCleanedUp = true;

            if (_idleReclaimTimer != null)
            {
                try { _idleReclaimTimer.Stop(); } catch { }
                _idleReclaimTimer = null;
            }
            if (_startupTrimTimer != null)
            {
                try { _startupTrimTimer.Stop(); } catch { }
                _startupTrimTimer = null;
            }
            try { if (_mainWindow != null) _mainWindow.ForceCloseForIdle(); } catch { }
            try { if (_layoutOverlay != null) _layoutOverlay.Close(); } catch { }
            try { if (_snapOverlay != null) _snapOverlay.Close(); } catch { }
            try { if (_trayPopup != null) _trayPopup.ForceCloseForIdle(); } catch { }
            try { if (_tray != null) _tray.Dispose(); } catch { }
            try { if (_controller != null) _controller.Dispose(); } catch { }
            try { if (_msgSource != null) _msgSource.Dispose(); } catch { }
        }
    }
}
