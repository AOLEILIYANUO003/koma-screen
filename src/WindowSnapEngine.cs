using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Threading;

namespace Koma
{
    internal class PartnerWindowInfo
    {
        public IntPtr Hwnd;
        public int EdgeX;
        public int L;
        public int T;
        public int R;
        public int B;
    }

    public class KomaController : IDisposable
    {
        private const int HotkeyMid = 101;
        private const int HotkeyBot = 102;
        private const int HotkeyMain = 103;
        private const int HotkeyTop = 104;
        private const int HotkeyHalfLeft = 105;
        private const int HotkeyHalfRight = 106;
        private const int HotkeyTogglePanel = 107;
        private const int HotkeyCrossScreen = 108;

        private readonly ConfigStore _configStore;
        private readonly AppConfig _config;
        private readonly MonitorEngine _monitor;
        private readonly HashSet<IntPtr> _ignoredHwnds;
        private readonly HashSet<string> _fallbackGuardScreens;

        private Dispatcher _dispatcher;
        private IntPtr _msgHwnd;
        private bool _toggleHotkeyRegistered;
        private bool _snapHotkeysRegistered;
        private bool _initialized;
        private bool _disposed;

        private string _selectedScreenKey;
        private string _lastMonSig;
        private string _pendingDebounceScreenKey;
        private bool _pendingDebounceAllScreens;

        // Timers
        private DispatcherTimer _topologyTimer;
        private DispatcherTimer _displayChangeTimer;
        private DispatcherTimer _settingChangeTimer;
        private DispatcherTimer _workAreaDebounceTimer;
        private DispatcherTimer _fallbackGuardTimer;
        private DispatcherTimer _dragTrackTimer;

        // WinEventHook & temporary WH_MOUSE_LL hook
        private IntPtr _winEventHook;
        private NativeMethods.WinEventDelegate _winEventDelegate;
        private IntPtr _mouseHook;
        private NativeMethods.LowLevelMouseProc _mouseHookDelegate;
        private bool _swallowNextRButtonUp;

        // Drag / linked-resize tracking state
        private bool _isDraggingWin;
        private IntPtr _dragHwnd;
        private int _dragStartL;
        private int _dragStartT;
        private int _dragStartR;
        private int _dragStartB;
        private int _dragStartW;
        private int _dragStartH;
        private bool _dragIsResizing;
        private bool _dragRBtnToggled;
        private string _pendingSnapScreenKey;
        private string _pendingSnapZone;
        private string _lastShownKey;
        private bool _overlayCurrentlyShown;

        public event Action TogglePanelRequested;
        public event Action<string> ConfigChangedExternally;
        public event Action StateChanged;
        public event EventHandler<SnapPreviewEventArgs> SnapOverlayChanged;

        public KomaController()
        {
            _ignoredHwnds = new HashSet<IntPtr>();
            _fallbackGuardScreens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _monitor = new MonitorEngine();
            _monitor.RefreshMonitors();

            _configStore = new ConfigStore();
            _config = _configStore.Load(_monitor.Monitors);

            EnsureMonitorProfiles();
            _selectedScreenKey = ResolveInitialSelectedScreenKey();
            _lastMonSig = _monitor.GetMonitorSignature();

            _pendingSnapScreenKey = string.Empty;
            _pendingSnapZone = string.Empty;
            _lastShownKey = string.Empty;
            _pendingDebounceScreenKey = string.Empty;
        }

        public AppConfig Config
        {
            get { return _config; }
        }

        public IList<MonitorDescriptor> Monitors
        {
            get { return _monitor.Monitors; }
        }

        public string SelectedScreenKey
        {
            get { return _selectedScreenKey; }
            set
            {
                if (string.IsNullOrEmpty(value))
                    return;

                string normalized = AppConfig.NormalizeKey(value);
                MonitorDescriptor mon = _monitor.GetMonitor(normalized);
                if (mon == null)
                    return;

                if (string.Equals(_selectedScreenKey, mon.ScreenKey, StringComparison.OrdinalIgnoreCase))
                    return;

                _selectedScreenKey = mon.ScreenKey;
                _config.LastSelectedScreenKey = mon.ScreenKey;
                if (_initialized)
                    SaveConfig();
                RaiseStateChanged();
            }
        }

        public bool HasAnyEnabledScreen
        {
            get
            {
                IList<MonitorDescriptor> mons = _monitor.Monitors;
                for (int i = 0; i < mons.Count; i++)
                {
                    ScreenProfile profile = GetProfile(mons[i].ScreenKey);
                    if (profile != null && profile.Enabled)
                        return true;
                }
                return false;
            }
        }

        public bool IsFirstRun
        {
            get { return _configStore.IsFirstRun; }
        }

        public string ConfigPath
        {
            get { return _configStore.ConfigPath; }
        }

        public void Initialize(IntPtr messageWindowHandle)
        {
            if (_disposed)
                throw new ObjectDisposedException("KomaController");
            if (_initialized)
                return;

            _initialized = true;
            _msgHwnd = messageWindowHandle;
            _dispatcher = Dispatcher.CurrentDispatcher;

            _topologyTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher);
            _topologyTimer.Interval = TimeSpan.FromMilliseconds(2000);
            _topologyTimer.Tick += OnTopologyTimerTick;

            _displayChangeTimer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher);
            _displayChangeTimer.Interval = TimeSpan.FromMilliseconds(600);
            _displayChangeTimer.Tick += OnDisplayChangeTimerTick;

            _settingChangeTimer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher);
            _settingChangeTimer.Interval = TimeSpan.FromMilliseconds(800);
            _settingChangeTimer.Tick += OnSettingChangeTimerTick;

            _workAreaDebounceTimer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher);
            _workAreaDebounceTimer.Interval = TimeSpan.FromMilliseconds(220);
            _workAreaDebounceTimer.Tick += OnWorkAreaDebounceTimerTick;

            _fallbackGuardTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher);
            _fallbackGuardTimer.Interval = TimeSpan.FromMilliseconds(220);
            _fallbackGuardTimer.Tick += OnFallbackGuardTimerTick;

            _dragTrackTimer = new DispatcherTimer(DispatcherPriority.Send, _dispatcher);
            _dragTrackTimer.Interval = TimeSpan.FromMilliseconds(20);
            _dragTrackTimer.Tick += OnDragTrackTimerTick;

            RegisterToggleHotkey();
            if (_config.HotkeysEnabled)
                RegisterSnapHotkeys();

            _monitor.RefreshMonitors();
            EnsureMonitorProfiles();
            _selectedScreenKey = ResolveInitialSelectedScreenKey();
            SyncActiveMode();
            _lastMonSig = _monitor.GetMonitorSignature();
            _topologyTimer.Start();
        }

        public void RegisterIgnoredHwnd(IntPtr hwnd)
        {
            if (hwnd != IntPtr.Zero)
                _ignoredHwnds.Add(hwnd);
        }

        public void UnregisterIgnoredHwnd(IntPtr hwnd)
        {
            if (hwnd != IntPtr.Zero)
                _ignoredHwnds.Remove(hwnd);
        }

        public bool ProcessWindowMessage(int msg, IntPtr wParam, IntPtr lParam)
        {
            if (_disposed)
                return false;

            if (msg == NativeMethods.WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (id == HotkeyTogglePanel)
                {
                    RaiseTogglePanelRequested();
                    return true;
                }

                if (!_config.HotkeysEnabled)
                    return true;

                switch (id)
                {
                    case HotkeyMid:
                        SnapActiveWindow("mid");
                        return true;
                    case HotkeyBot:
                        SnapActiveWindow("bot");
                        return true;
                    case HotkeyMain:
                        SnapActiveWindow("main");
                        return true;
                    case HotkeyTop:
                        SnapActiveWindow("top");
                        return true;
                    case HotkeyHalfLeft:
                        SnapActiveHalf("left");
                        return true;
                    case HotkeyHalfRight:
                        SnapActiveHalf("right");
                        return true;
                    case HotkeyCrossScreen:
                        ThrowActiveWindowToNextScreen();
                        return true;
                }
                return false;
            }

            if (msg == NativeMethods.WM_DISPLAYCHANGE)
            {
                if (_displayChangeTimer != null)
                {
                    _displayChangeTimer.Stop();
                    _displayChangeTimer.Start();
                }
                return false;
            }

            if (msg == NativeMethods.WM_SETTINGCHANGE)
            {
                if (_settingChangeTimer != null)
                {
                    _settingChangeTimer.Stop();
                    _settingChangeTimer.Start();
                }
                return false;
            }

            return false;
        }

        public MonitorDescriptor GetMonitor(string screenKey)
        {
            string key = string.IsNullOrEmpty(screenKey) ? _selectedScreenKey : screenKey;
            MonitorDescriptor mon = _monitor.GetMonitor(key);
            if (mon == null && _monitor.Monitors.Count > 0 && string.IsNullOrEmpty(screenKey))
                mon = _monitor.Monitors[0];
            return mon;
        }

        public ScreenProfile GetProfile(string screenKey)
        {
            MonitorDescriptor mon = GetMonitor(screenKey);
            if (mon != null)
                return _config.GetOrCreateProfile(mon.ScreenKey, mon.IsPrimary, mon.IsPortrait);

            if (!string.IsNullOrEmpty(screenKey))
            {
                string norm = AppConfig.NormalizeKey(screenKey);
                ScreenProfile existing;
                if (_config.Screens.TryGetValue(norm, out existing))
                    return existing;
            }

            return null;
        }

        public ZoneRects GetZoneRects(string screenKey)
        {
            MonitorDescriptor mon = GetMonitor(screenKey);
            if (mon == null)
                return null;
            ScreenProfile profile = _config.GetOrCreateProfile(mon.ScreenKey, mon.IsPrimary, mon.IsPortrait);
            return _monitor.GetZoneRects(mon, profile);
        }

        public bool IsAppBarActive(string screenKey)
        {
            string key = string.IsNullOrEmpty(screenKey) ? _selectedScreenKey : screenKey;
            return _monitor.IsAppBarActive(key);
        }

        public bool IsFallbackGuardActive(string screenKey)
        {
            string key = string.IsNullOrEmpty(screenKey) ? _selectedScreenKey : screenKey;
            if (string.IsNullOrEmpty(key))
                return false;
            return _fallbackGuardScreens.Contains(AppConfig.NormalizeKey(key));
        }

        public bool IsStartupEnabled()
        {
            return _configStore.IsStartupEnabled();
        }

        public void SetStartupEnabled(bool enabled)
        {
            _configStore.SetStartupEnabled(enabled);
        }

        public string GetScreenStatusSummary(string screenKey)
        {
            MonitorDescriptor mon = GetMonitor(screenKey);
            if (mon == null)
                return "未检测到显示器";

            ScreenProfile profile = GetProfile(mon.ScreenKey);
            if (profile == null || !profile.Enabled)
                return "未启用 · 开启开关以激活此屏分镜";

            string modeTxt = (profile.Mode == LayoutMode.SingleRow) ? "单层分栏" : "上下分镜";

            string lockTxt;
            if (!profile.LockTop || profile.TopPct <= 0)
                lockTxt = "顶部未锁定";
            else if (IsAppBarActive(mon.ScreenKey))
                lockTxt = "原生锁定顶部";
            else if (IsFallbackGuardActive(mon.ScreenKey))
                lockTxt = "护顶模式";
            else
                lockTxt = "就绪";

            return string.Format("{0} · {1}", modeTxt, lockTxt);
        }

        public string GetGlobalStatusSummary()
        {
            IList<MonitorDescriptor> mons = _monitor.Monitors;
            int totalCount = mons.Count;
            int enabledCount = 0;
            for (int i = 0; i < totalCount; i++)
            {
                ScreenProfile p = GetProfile(mons[i].ScreenKey);
                if (p != null && p.Enabled)
                    enabledCount++;
            }

            if (totalCount == 0)
                return "未检测到显示器";

            if (enabledCount == 0)
                return "全部屏幕已暂停 · 开启任意屏幕分镜生效";

            string dragTxt;
            if (_config.DragSnapMode == 1)
                dragTxt = "直拖吸附";
            else if (_config.DragSnapMode == 2)
                dragTxt = "Shift吸附";
            else
                dragTxt = "仅快捷键";

            string fitTxt = _config.SmartAutoFit ? "无极智能贴合" : "固定比例";

            return string.Format("{0}/{1} 屏启用 · {2} · {3}", enabledCount, totalCount, dragTxt, fitTxt);
        }

        public void SaveConfig()
        {
            _configStore.Save(_config);
        }

        public void ApplyLayoutChange(string screenKey, bool commitWorkAreaNow)
        {
            SaveConfig();
            SyncDragSnapHook();

            if (commitWorkAreaNow)
            {
                if (_workAreaDebounceTimer != null)
                    _workAreaDebounceTimer.Stop();
                _pendingDebounceScreenKey = string.Empty;
                _pendingDebounceAllScreens = false;

                if (string.IsNullOrEmpty(screenKey))
                    ApplyTopLockForAllScreens();
                else
                    ApplyTopLockForScreen(screenKey);
            }
            else
            {
                if (string.IsNullOrEmpty(screenKey))
                {
                    _pendingDebounceAllScreens = true;
                    _pendingDebounceScreenKey = string.Empty;
                }
                else if (!_pendingDebounceAllScreens)
                {
                    string norm = AppConfig.NormalizeKey(screenKey);
                    if (string.IsNullOrEmpty(_pendingDebounceScreenKey) ||
                        string.Equals(_pendingDebounceScreenKey, norm, StringComparison.OrdinalIgnoreCase))
                    {
                        _pendingDebounceScreenKey = norm;
                    }
                    else
                    {
                        _pendingDebounceAllScreens = true;
                        _pendingDebounceScreenKey = string.Empty;
                    }
                }

                if (_workAreaDebounceTimer != null)
                {
                    _workAreaDebounceTimer.Stop();
                    _workAreaDebounceTimer.Start();
                }
                RaiseStateChanged();
            }
        }

        public void SetHotkeysEnabled(bool enabled)
        {
            _config.HotkeysEnabled = enabled;
            if (_initialized)
                SaveConfig();

            if (_initialized && _msgHwnd != IntPtr.Zero)
            {
                if (enabled)
                    RegisterSnapHotkeys();
                else
                    UnregisterSnapHotkeys();
            }

            RaiseStateChanged();
        }

        public void RefreshMonitorsAndApply()
        {
            _monitor.RemoveAllAppBars();
            StopAllFallbackGuards();

            _monitor.RefreshMonitors();
            EnsureMonitorProfiles();
            _selectedScreenKey = ResolveInitialSelectedScreenKey();
            SyncActiveMode();
            _lastMonSig = _monitor.GetMonitorSignature();
        }

        public void ResetScreenDefaults(string screenKey)
        {
            if (_workAreaDebounceTimer != null)
                _workAreaDebounceTimer.Stop();
            _pendingDebounceScreenKey = string.Empty;
            _pendingDebounceAllScreens = false;

            MonitorDescriptor mon = GetMonitor(screenKey);
            if (mon == null)
                return;

            ScreenProfile profile = _config.GetOrCreateProfile(mon.ScreenKey, mon.IsPrimary, mon.IsPortrait);
            profile.ResetToOrientationDefaults(mon.IsPortrait);
            SaveConfig();
            ApplyTopLockForScreen(mon.ScreenKey);
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;

            StopTimer(_topologyTimer);
            StopTimer(_displayChangeTimer);
            StopTimer(_settingChangeTimer);
            StopTimer(_workAreaDebounceTimer);
            StopTimer(_fallbackGuardTimer);
            StopTimer(_dragTrackTimer);

            _fallbackGuardScreens.Clear();

            RemoveDragSnapHook();
            UnregisterAllHotkeys();
            _monitor.Dispose();
        }

        private void EnsureMonitorProfiles()
        {
            IList<MonitorDescriptor> mons = _monitor.Monitors;
            for (int i = 0; i < mons.Count; i++)
            {
                MonitorDescriptor mon = mons[i];
                _config.GetOrCreateProfile(mon.ScreenKey, mon.IsPrimary, mon.IsPortrait);
            }
        }

        private string ResolveInitialSelectedScreenKey()
        {
            IList<MonitorDescriptor> mons = _monitor.Monitors;
            if (mons.Count == 0)
                return string.Empty;

            if (!string.IsNullOrEmpty(_selectedScreenKey) && _monitor.GetMonitor(_selectedScreenKey) != null)
                return AppConfig.NormalizeKey(_selectedScreenKey);

            if (!string.IsNullOrEmpty(_config.LastSelectedScreenKey) && _monitor.GetMonitor(_config.LastSelectedScreenKey) != null)
                return AppConfig.NormalizeKey(_config.LastSelectedScreenKey);

            // Prefer first enabled portrait secondary monitor, then first enabled monitor
            MonitorDescriptor firstEnabled = null;
            for (int i = 0; i < mons.Count; i++)
            {
                MonitorDescriptor mon = mons[i];
                ScreenProfile p = GetProfile(mon.ScreenKey);
                if (p != null && p.Enabled)
                {
                    if (!mon.IsPrimary && mon.IsPortrait)
                        return mon.ScreenKey;
                    if (firstEnabled == null)
                        firstEnabled = mon;
                }
            }

            if (firstEnabled != null)
                return firstEnabled.ScreenKey;

            return mons[0].ScreenKey;
        }

        private static void StopTimer(DispatcherTimer timer)
        {
            if (timer != null)
                timer.Stop();
        }

        private void RegisterToggleHotkey()
        {
            if (_msgHwnd == IntPtr.Zero || _toggleHotkeyRegistered)
                return;

            uint mods = NativeMethods.MOD_WIN | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT;
            NativeMethods.RegisterHotKey(_msgHwnd, HotkeyTogglePanel, mods, NativeMethods.VK_S);
            _toggleHotkeyRegistered = true;
        }

        private void RegisterSnapHotkeys()
        {
            if (_msgHwnd == IntPtr.Zero || _snapHotkeysRegistered)
                return;

            uint mods = NativeMethods.MOD_WIN | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT;
            NativeMethods.RegisterHotKey(_msgHwnd, HotkeyMid, mods, NativeMethods.VK_1);
            NativeMethods.RegisterHotKey(_msgHwnd, HotkeyBot, mods, NativeMethods.VK_2);
            NativeMethods.RegisterHotKey(_msgHwnd, HotkeyMain, mods, NativeMethods.VK_3);
            NativeMethods.RegisterHotKey(_msgHwnd, HotkeyTop, mods, NativeMethods.VK_0);
            NativeMethods.RegisterHotKey(_msgHwnd, HotkeyHalfLeft, mods, NativeMethods.VK_LEFT);
            NativeMethods.RegisterHotKey(_msgHwnd, HotkeyHalfRight, mods, NativeMethods.VK_RIGHT);
            NativeMethods.RegisterHotKey(_msgHwnd, HotkeyCrossScreen, mods, NativeMethods.VK_OEM_3);
            _snapHotkeysRegistered = true;
        }

        private void UnregisterSnapHotkeys()
        {
            if (_msgHwnd == IntPtr.Zero || !_snapHotkeysRegistered)
                return;

            NativeMethods.UnregisterHotKey(_msgHwnd, HotkeyMid);
            NativeMethods.UnregisterHotKey(_msgHwnd, HotkeyBot);
            NativeMethods.UnregisterHotKey(_msgHwnd, HotkeyMain);
            NativeMethods.UnregisterHotKey(_msgHwnd, HotkeyTop);
            NativeMethods.UnregisterHotKey(_msgHwnd, HotkeyHalfLeft);
            NativeMethods.UnregisterHotKey(_msgHwnd, HotkeyHalfRight);
            NativeMethods.UnregisterHotKey(_msgHwnd, HotkeyCrossScreen);
            _snapHotkeysRegistered = false;
        }

        private void UnregisterAllHotkeys()
        {
            UnregisterSnapHotkeys();
            if (_msgHwnd != IntPtr.Zero && _toggleHotkeyRegistered)
            {
                NativeMethods.UnregisterHotKey(_msgHwnd, HotkeyTogglePanel);
                _toggleHotkeyRegistered = false;
            }
        }

        private void SyncDragSnapHook()
        {
            if (!_initialized || _disposed)
                return;

            if (HasAnyEnabledScreen)
            {
                InstallDragSnapHook();
            }
            else
            {
                ResetDragState();
                RemoveDragSnapHook();
            }
        }

        private void SyncActiveMode()
        {
            if (HasAnyEnabledScreen)
            {
                InstallDragSnapHook();
                ApplyTopLockForAllScreens();
            }
            else
            {
                ResetDragState();
                RemoveDragSnapHook();
                _monitor.RemoveAllAppBars();
                StopAllFallbackGuards();
                RaiseStateChanged();
            }
        }

        private void ApplyTopLockForScreen(string screenKey)
        {
            MonitorDescriptor mon = GetMonitor(screenKey);
            if (mon == null)
                return;

            ScreenProfile profile = _config.GetOrCreateProfile(mon.ScreenKey, mon.IsPrimary, mon.IsPortrait);
            _fallbackGuardScreens.Remove(mon.ScreenKey);

            AppBarApplyResult result = _monitor.ApplyAppBarForScreen(mon, profile);
            if (result == AppBarApplyResult.NeedsFallbackGuard)
            {
                _fallbackGuardScreens.Add(mon.ScreenKey);
            }

            UpdateFallbackGuardTimerState();
            RaiseStateChanged();
        }

        private void ApplyTopLockForAllScreens()
        {
            StopAllFallbackGuards();
            _monitor.RemoveAllAppBars();

            IList<MonitorDescriptor> mons = _monitor.Monitors;
            for (int i = 0; i < mons.Count; i++)
            {
                MonitorDescriptor mon = mons[i];
                ScreenProfile profile = _config.GetOrCreateProfile(mon.ScreenKey, mon.IsPrimary, mon.IsPortrait);
                AppBarApplyResult result = _monitor.ApplyAppBarForScreen(mon, profile);
                if (result == AppBarApplyResult.NeedsFallbackGuard)
                {
                    _fallbackGuardScreens.Add(mon.ScreenKey);
                }
            }

            UpdateFallbackGuardTimerState();
            RaiseStateChanged();
        }

        private void StopAllFallbackGuards()
        {
            _fallbackGuardScreens.Clear();
            StopTimer(_fallbackGuardTimer);
        }

        private void UpdateFallbackGuardTimerState()
        {
            if (_fallbackGuardTimer == null)
                return;

            if (_fallbackGuardScreens.Count > 0)
            {
                if (!_fallbackGuardTimer.IsEnabled)
                    _fallbackGuardTimer.Start();
            }
            else
            {
                _fallbackGuardTimer.Stop();
            }
        }

        private void WatchMonitorTopology()
        {
            if (_disposed)
                return;

            string curSig = _monitor.GetMonitorSignature();
            if (!string.Equals(curSig, _lastMonSig, StringComparison.Ordinal))
            {
                _lastMonSig = curSig;
                RefreshMonitorsAndApply();
            }
        }

        // Timer callbacks
        private void OnTopologyTimerTick(object sender, EventArgs e)
        {
            WatchMonitorTopology();
        }

        private void OnDisplayChangeTimerTick(object sender, EventArgs e)
        {
            if (_displayChangeTimer != null)
                _displayChangeTimer.Stop();
            RefreshMonitorsAndApply();
        }

        private void OnSettingChangeTimerTick(object sender, EventArgs e)
        {
            if (_settingChangeTimer != null)
                _settingChangeTimer.Stop();
            WatchMonitorTopology();
        }

        private void OnWorkAreaDebounceTimerTick(object sender, EventArgs e)
        {
            if (_workAreaDebounceTimer != null)
                _workAreaDebounceTimer.Stop();

            string targetKey = _pendingDebounceScreenKey;
            bool applyAll = _pendingDebounceAllScreens || string.IsNullOrEmpty(targetKey);
            _pendingDebounceScreenKey = string.Empty;
            _pendingDebounceAllScreens = false;

            SaveConfig();
            if (applyAll)
                ApplyTopLockForAllScreens();
            else
                ApplyTopLockForScreen(targetKey);
        }

        private void OnFallbackGuardTimerTick(object sender, EventArgs e)
        {
            FallbackMaximizeGuard();
        }

        private void OnDragTrackTimerTick(object sender, EventArgs e)
        {
            TrackWindowDrag();
        }

        private void RunDelayed(int delayMs, Action action)
        {
            if (_disposed || _dispatcher == null || action == null)
                return;

            DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher);
            timer.Interval = TimeSpan.FromMilliseconds(delayMs);
            timer.Tick += delegate(object s, EventArgs args)
            {
                timer.Stop();
                if (!_disposed)
                    action();
            };
            timer.Start();
        }

        // ====================================================================
        // Drag-Snap & Linked-Resize Engine (SetWinEventHook + temporary WH_MOUSE_LL)
        // ====================================================================
        private void InstallDragSnapHook()
        {
            if (_winEventHook != IntPtr.Zero)
                return;

            _winEventDelegate = new NativeMethods.WinEventDelegate(OnWinMoveSizeEvent);
            _winEventHook = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_MOVESIZESTART,
                NativeMethods.EVENT_SYSTEM_MOVESIZEEND,
                IntPtr.Zero,
                _winEventDelegate,
                0,
                0,
                NativeMethods.WINEVENT_OUTOFCONTEXT);
        }

        private void RemoveDragSnapHook()
        {
            StopTimer(_dragTrackTimer);
            RemoveTempMouseHook();
            HideSnapOverlay();

            if (_winEventHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_winEventHook);
                _winEventHook = IntPtr.Zero;
            }
            _winEventDelegate = null;
        }

        private void InstallTempMouseHook()
        {
            if (_mouseHook != IntPtr.Zero)
                return;

            _swallowNextRButtonUp = false;
            _mouseHookDelegate = new NativeMethods.LowLevelMouseProc(OnLowLevelMouseEvent);
            IntPtr hMod = NativeMethods.GetModuleHandle(null);
            _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseHookDelegate, hMod, 0);
        }

        private void RemoveTempMouseHook()
        {
            _swallowNextRButtonUp = false;
            if (_mouseHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
            _mouseHookDelegate = null;
        }

        private IntPtr OnLowLevelMouseEvent(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && _isDraggingWin && !_dragIsResizing && _config.DragSnapMode != 0)
            {
                int msg = wParam.ToInt32();
                if (msg == NativeMethods.WM_RBUTTONDOWN)
                {
                    _swallowNextRButtonUp = true;
                    _dragRBtnToggled = !_dragRBtnToggled;
                    if (_dispatcher != null)
                    {
                        _dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(TrackWindowDrag));
                    }
                    return new IntPtr(1);
                }
                if (msg == NativeMethods.WM_RBUTTONUP && _swallowNextRButtonUp)
                {
                    _swallowNextRButtonUp = false;
                    return new IntPtr(1);
                }
            }

            return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private void ResetDragState()
        {
            _isDraggingWin = false;
            _dragHwnd = IntPtr.Zero;
            _dragIsResizing = false;
            _dragRBtnToggled = false;
            _pendingSnapScreenKey = string.Empty;
            _pendingSnapZone = string.Empty;
            _lastShownKey = string.Empty;
            StopTimer(_dragTrackTimer);
            RemoveTempMouseHook();
            HideSnapOverlay();
        }

        private void OnWinMoveSizeEvent(
            IntPtr hHook,
            uint eventType,
            IntPtr hwnd,
            int idObject,
            int idChild,
            uint dwThread,
            uint dwTime)
        {
            if (_disposed || !HasAnyEnabledScreen || idObject != 0 || idChild != 0 || hwnd == IntPtr.Zero)
                return;

            if (eventType == NativeMethods.EVENT_SYSTEM_MOVESIZESTART)
            {
                if (_config.DragSnapMode == 0 && !_config.SmartAutoFit)
                    return;
                if (!NativeMethods.IsKeyDown(NativeMethods.VK_LBUTTON))
                    return;
                if (IsIgnoredWindow(hwnd))
                    return;

                int sL, sT, sR, sB;
                if (!NativeMethods.GetVisibleWindowRect(hwnd, out sL, out sT, out sR, out sB))
                    return;

                _isDraggingWin = true;
                _dragHwnd = hwnd;
                _dragStartL = sL;
                _dragStartT = sT;
                _dragStartR = sR;
                _dragStartB = sB;
                _dragStartW = sR - sL;
                _dragStartH = sB - sT;
                _dragIsResizing = false;
                _dragRBtnToggled = false;
                _pendingSnapScreenKey = string.Empty;
                _pendingSnapZone = string.Empty;
                _lastShownKey = string.Empty;

                if (_config.DragSnapMode != 0)
                    InstallTempMouseHook();

                if (_dragTrackTimer != null)
                    _dragTrackTimer.Start();
            }
            else if (eventType == NativeMethods.EVENT_SYSTEM_MOVESIZEEND)
            {
                if (!_isDraggingWin)
                    return;

                CompleteWindowDrag();
            }
        }

        private void CompleteWindowDrag()
        {
            IntPtr targetHwnd = _dragHwnd;
            string targetScreenKey = _pendingSnapScreenKey;
            string targetZone = _pendingSnapZone;
            bool wasResizing = _dragIsResizing;
            int sL = _dragStartL;
            int sT = _dragStartT;
            int sR = _dragStartR;
            int sB = _dragStartB;

            ResetDragState();

            if (wasResizing)
            {
                if (_config.SmartAutoFit && targetHwnd != IntPtr.Zero)
                {
                    RunDelayed(25, delegate
                    {
                        HandleLinkedResize(targetHwnd, sL, sT, sR, sB);
                    });
                }
            }
            else if (!string.IsNullOrEmpty(targetZone) && !string.IsNullOrEmpty(targetScreenKey) && targetHwnd != IntPtr.Zero)
            {
                RunDelayed(20, delegate
                {
                    SnapWindowToZone(targetHwnd, targetScreenKey, targetZone, 0);
                });
            }
        }

        private void TrackWindowDrag()
        {
            if (!_isDraggingWin || _dragHwnd == IntPtr.Zero)
            {
                ResetDragState();
                return;
            }

            // Defensive check: left mouse button released
            if (!NativeMethods.IsKeyDown(NativeMethods.VK_LBUTTON))
            {
                CompleteWindowDrag();
                return;
            }

            // Detect edge resize (width or height changed)
            int cL, cT, cR, cB;
            if (NativeMethods.GetVisibleWindowRect(_dragHwnd, out cL, out cT, out cR, out cB))
            {
                if (Math.Abs((cR - cL) - _dragStartW) > 4 || Math.Abs((cB - cT) - _dragStartH) > 4)
                {
                    _dragIsResizing = true;
                    _pendingSnapScreenKey = string.Empty;
                    _pendingSnapZone = string.Empty;
                    RemoveTempMouseHook();
                    HideSnapOverlay();
                    return;
                }
            }

            if (_dragIsResizing || _config.DragSnapMode == 0)
                return;

            bool snapEnabled = false;
            if (_config.DragSnapMode == 1)
                snapEnabled = !NativeMethods.IsKeyDown(NativeMethods.VK_CONTROL) && !_dragRBtnToggled;
            else if (_config.DragSnapMode == 2)
                snapEnabled = NativeMethods.IsKeyDown(NativeMethods.VK_SHIFT) || _dragRBtnToggled;

            if (!snapEnabled)
            {
                _pendingSnapScreenKey = string.Empty;
                _pendingSnapZone = string.Empty;
                HideSnapOverlay();
                return;
            }

            NativeMethods.POINT pt;
            if (!NativeMethods.GetCursorPos(out pt))
                return;

            MonitorDescriptor mon = _monitor.GetMonitorAtPoint(pt.X, pt.Y);
            if (mon == null)
            {
                _pendingSnapScreenKey = string.Empty;
                _pendingSnapZone = string.Empty;
                HideSnapOverlay();
                return;
            }

            ScreenProfile profile = _config.GetOrCreateProfile(mon.ScreenKey, mon.IsPrimary, mon.IsPortrait);
            if (profile == null || !profile.Enabled)
            {
                _pendingSnapScreenKey = string.Empty;
                _pendingSnapZone = string.Empty;
                HideSnapOverlay();
                return;
            }

            ZoneRects zones = _monitor.GetZoneRects(mon, profile);
            if (zones == null || zones.MonW <= 0)
                return;

            string vBand;
            if (profile.Mode == LayoutMode.SingleRow)
            {
                if (profile.TopPct > 0 && pt.Y < zones.Main.Y)
                    vBand = "top";
                else
                    vBand = "main";
            }
            else
            {
                if (profile.TopPct > 0 && pt.Y < zones.Main.Y)
                    vBand = "top";
                else if (Math.Abs(pt.Y - zones.SplitY) <= 45)
                    vBand = "main";
                else if (pt.Y < zones.SplitY)
                    vBand = "mid";
                else
                    vBand = "bot";
            }

            double relX = (pt.X - mon.MonL) / (double)zones.MonW;
            string zone;
            if (relX < 0.35)
                zone = vBand + "_left";
            else if (relX > 0.65)
                zone = vBand + "_right";
            else
                zone = vBand;

            TargetBox box = GetTargetBox(mon, profile, zone, _dragHwnd, 0);
            string key = string.Format("{0}|{1}|{2}|{3}|{4}", mon.ScreenKey, zone, box.X, box.W, box.AutoFitted ? 1 : 0);

            _pendingSnapScreenKey = mon.ScreenKey;
            _pendingSnapZone = zone;
            if (!string.Equals(key, _lastShownKey, StringComparison.Ordinal))
            {
                ShowSnapOverlay(mon, profile, zone, box);
                _lastShownKey = key;
            }
        }

        private void ShowSnapOverlay(MonitorDescriptor mon, ScreenProfile profile, string zoneName, TargetBox box)
        {
            string[] parts = zoneName.Split('_');
            string vBand = parts[0];
            string hSide = (parts.Length >= 2) ? parts[1] : "full";

            string vTxt;
            switch (vBand)
            {
                case "top": vTxt = "顶部区"; break;
                case "mid": vTxt = "中区"; break;
                case "bot": vTxt = "下区"; break;
                default:
                    vTxt = (profile != null && profile.Mode == LayoutMode.SingleRow) ? "全高主区" : "中下整块";
                    break;
            }

            string badgeIcon;
            string title;
            if (hSide == "left")
            {
                badgeIcon = "◧";
                title = box.AutoFitted
                    ? string.Format("松手吸附：{0} · 自动填满左空位", vTxt)
                    : string.Format("松手吸附：{0} · 左半", vTxt);
            }
            else if (hSide == "right")
            {
                badgeIcon = "◨";
                title = box.AutoFitted
                    ? string.Format("松手吸附：{0} · 自动填满右空位", vTxt)
                    : string.Format("松手吸附：{0} · 右半", vTxt);
            }
            else
            {
                badgeIcon = "■";
                title = string.Format("松手吸附：{0}（整行）", vTxt);
            }

            _overlayCurrentlyShown = true;
            EventHandler<SnapPreviewEventArgs> handler = SnapOverlayChanged;
            if (handler != null)
            {
                SnapPreviewEventArgs args = new SnapPreviewEventArgs();
                args.Visible = true;
                args.ScreenKey = (mon != null) ? mon.ScreenKey : string.Empty;
                args.ZoneName = zoneName;
                args.Box = box;
                args.Title = title;
                args.BadgeIcon = badgeIcon;
                handler(this, args);
            }
        }

        private void HideSnapOverlay()
        {
            _lastShownKey = string.Empty;
            if (!_overlayCurrentlyShown)
                return;

            _overlayCurrentlyShown = false;
            EventHandler<SnapPreviewEventArgs> handler = SnapOverlayChanged;
            if (handler != null)
            {
                SnapPreviewEventArgs args = new SnapPreviewEventArgs();
                args.Visible = false;
                args.ScreenKey = string.Empty;
                args.ZoneName = string.Empty;
                args.Box = null;
                args.Title = string.Empty;
                args.BadgeIcon = string.Empty;
                handler(this, args);
            }
        }

        // ====================================================================
        // Linked Resize & Partner Detection (Per-Monitor)
        // ====================================================================
        private void HandleLinkedResize(IntPtr hwnd, int sL, int sT, int sR, int sB)
        {
            int nL, nT, nR, nB;
            if (!NativeMethods.GetVisibleWindowRect(hwnd, out nL, out nT, out nR, out nB))
                return;

            // Respond only to noticeable horizontal width adjustment
            if (Math.Abs((nR - nL) - (sR - sL)) < 12)
                return;

            int cx = MonitorEngine.RoundInt((nL + nR) / 2.0);
            int cy = MonitorEngine.RoundInt((nT + nB) / 2.0);
            MonitorDescriptor mon = _monitor.GetMonitorAtPoint(cx, cy);
            if (mon == null)
                return;

            ScreenProfile profile = _config.GetOrCreateProfile(mon.ScreenKey, mon.IsPrimary, mon.IsPortrait);
            if (profile == null || !profile.Enabled)
                return;

            ZoneRects zones = _monitor.GetZoneRects(mon, profile);
            if (zones == null || zones.MonW <= 0)
                return;

            string vBand = DetectWindowBand(nT, nB, zones, profile);

            bool draggedRightWinLeftEdge =
                Math.Abs(nR - sR) <= 20 &&
                Math.Abs(nL - sL) >= 12 &&
                nR >= mon.MonR - 90 &&
                nL >= mon.MonL + 180 &&
                nL <= mon.MonR - 180;

            bool draggedLeftWinRightEdge =
                Math.Abs(nL - sL) <= 20 &&
                Math.Abs(nR - sR) >= 12 &&
                nL <= mon.MonL + 90 &&
                nR >= mon.MonL + 180 &&
                nR <= mon.MonR - 180;

            if (!draggedRightWinLeftEdge && !draggedLeftWinRightEdge)
                return;

            int newSplitX = draggedRightWinLeftEdge ? nL : nR;
            int newPct = AppConfig.Clamp(
                MonitorEngine.RoundInt((newSplitX - mon.MonL) * 100.0 / zones.MonW),
                15,
                85);

            if (vBand == "top")
            {
                profile.TopLRPct = newPct;
            }
            else if (profile.Mode == LayoutMode.SingleRow)
            {
                profile.MidLRPct = newPct;
            }
            else if (vBand == "bot")
            {
                profile.BotLRPct = newPct;
            }
            else
            {
                profile.MidLRPct = newPct;
            }

            SaveConfig();
            RaiseConfigChangedExternally(mon.ScreenKey);

            string oppSide = draggedRightWinLeftEdge ? "left" : "right";
            PartnerWindowInfo partner = FindPartnerInBand(mon.ScreenKey, vBand, oppSide, hwnd);
            if (partner != null)
            {
                int partnerEdge = draggedRightWinLeftEdge ? partner.R : partner.L;
                int oldDraggedEdge = draggedRightWinLeftEdge ? sL : sR;
                if (Math.Abs(partnerEdge - oldDraggedEdge) <= 260)
                {
                    string partnerBand = DetectWindowBand(partner.T, partner.B, zones, profile);
                    SnapWindowToZone(partner.Hwnd, mon.ScreenKey, partnerBand + "_" + oppSide, newSplitX);
                }
            }
        }

        private PartnerWindowInfo FindPartnerInBand(string screenKey, string vBand, string oppSide, IntPtr excludeHwnd)
        {
            MonitorDescriptor mon = _monitor.GetMonitor(screenKey);
            if (mon == null)
                return null;

            ScreenProfile profile = _config.GetOrCreateProfile(mon.ScreenKey, mon.IsPrimary, mon.IsPortrait);
            ZoneRects zones = _monitor.GetZoneRects(mon, profile);
            if (zones == null)
                return null;

            int bTop, bBot;
            GetBandSpan(zones, vBand, out bTop, out bBot);
            int bandH = bBot - bTop;
            if (bandH <= 0)
                return null;

            PartnerWindowInfo found = null;
            NativeMethods.EnumWindowsProc callback = delegate(IntPtr hwnd, IntPtr lParam)
            {
                if (hwnd == excludeHwnd || !NativeMethods.IsWindowVisible(hwnd) || IsIgnoredWindow(hwnd))
                    return true;

                if (NativeMethods.GetWindowMinMax(hwnd) != 0)
                    return true;

                long exStyle = NativeMethods.GetWindowLongPtrSafe(hwnd, NativeMethods.GWL_EXSTYLE);
                if ((exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0)
                    return true;

                uint cloaked = 0;
                if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0)
                    return true;

                int L, T, R, B;
                if (!NativeMethods.GetVisibleWindowRect(hwnd, out L, out T, out R, out B))
                    return true;

                int w = R - L;
                int h = B - T;
                if (w < 180 || h < 120)
                    return true;

                if (w >= zones.MonW * 0.85)
                    return true;

                double cx = (L + R) / 2.0;
                if (cx < mon.MonL || cx > mon.MonR)
                    return true;

                int ovH = Math.Min(B, bBot) - Math.Max(T, bTop);
                if (ovH < bandH * 0.55)
                    return true;

                if (oppSide == "right")
                {
                    if (R >= mon.MonR - 90 && L >= mon.MonL + 200)
                    {
                        found = new PartnerWindowInfo();
                        found.Hwnd = hwnd;
                        found.EdgeX = L;
                        found.L = L;
                        found.T = T;
                        found.R = R;
                        found.B = B;
                        return false;
                    }
                }
                else
                {
                    if (L <= mon.MonL + 90 && R <= mon.MonR - 200)
                    {
                        found = new PartnerWindowInfo();
                        found.Hwnd = hwnd;
                        found.EdgeX = R;
                        found.L = L;
                        found.T = T;
                        found.R = R;
                        found.B = B;
                        return false;
                    }
                }

                return true;
            };

            NativeMethods.EnumWindows(callback, IntPtr.Zero);
            return found;
        }

        private static void GetBandSpan(ZoneRects zones, string vBand, out int bTop, out int bBot)
        {
            switch (vBand)
            {
                case "top":
                    bTop = zones.Top.Y;
                    bBot = zones.Top.Bottom;
                    break;
                case "mid":
                    bTop = zones.Mid.Y;
                    bBot = zones.Mid.Bottom;
                    break;
                case "bot":
                    bTop = zones.Bot.Y;
                    bBot = zones.Bot.Bottom;
                    break;
                default:
                    bTop = zones.Main.Y;
                    bBot = zones.Main.Bottom;
                    break;
            }
        }

        private static string DetectWindowBand(int wT, int wB, ZoneRects zones, ScreenProfile profile)
        {
            double cy = (wT + wB) / 2.0;
            int wh = wB - wT;
            if (profile.TopPct > 0 && cy < zones.Main.Y)
                return "top";
            if (profile.Mode == LayoutMode.SingleRow)
                return "main";
            if (wh >= zones.Main.H * 0.78)
                return "main";
            if (cy < zones.SplitY)
                return "mid";
            return "bot";
        }

        private TargetBox GetTargetBox(MonitorDescriptor mon, ScreenProfile profile, string zoneName, IntPtr excludeHwnd, int forceSplitX)
        {
            ZoneRects zones = _monitor.GetZoneRects(mon, profile);
            int g = profile.GapPx;

            string[] parts = zoneName.Split('_');
            string vBand = parts[0];
            string hSide = (parts.Length >= 2) ? parts[1] : "full";

            if (profile.Mode == LayoutMode.SingleRow && (vBand == "mid" || vBand == "bot"))
                vBand = "main";
            if (vBand == "top" && profile.TopPct <= 0)
                vBand = "main";

            int by;
            int bh;
            switch (vBand)
            {
                case "top":
                    by = zones.Top.Y + g;
                    bh = zones.Top.H - MonitorEngine.RoundInt(g * 1.5);
                    break;
                case "mid":
                    by = zones.Mid.Y + MonitorEngine.RoundInt(g * 0.5);
                    bh = zones.Mid.H - g;
                    break;
                case "bot":
                    by = zones.Bot.Y + MonitorEngine.RoundInt(g * 0.5);
                    bh = zones.Bot.H - MonitorEngine.RoundInt(g * 1.5);
                    break;
                default:
                    by = zones.Main.Y + g;
                    bh = zones.Main.H - g * 2;
                    break;
            }

            if (hSide == "full")
            {
                int fullX = mon.MonL + g;
                int fullW = zones.MonW - g * 2;
                return new TargetBox(fullX, by, fullW, bh, false, mon.ScreenKey);
            }

            if (forceSplitX > mon.MonL + 150 && forceSplitX < mon.MonR - 150)
            {
                int fx;
                int fw;
                if (hSide == "left")
                {
                    fx = mon.MonL + g;
                    fw = (forceSplitX - g) - fx;
                }
                else
                {
                    fx = forceSplitX + g;
                    fw = (mon.MonR - g) - fx;
                }
                return new TargetBox(fx, by, Math.Max(180, fw), bh, true, mon.ScreenKey);
            }

            if (_config.SmartAutoFit)
            {
                string oppSide = (hSide == "left") ? "right" : "left";
                PartnerWindowInfo partner = FindPartnerInBand(mon.ScreenKey, vBand, oppSide, excludeHwnd);
                if (partner != null)
                {
                    int ax;
                    int aw;
                    if (hSide == "left")
                    {
                        ax = mon.MonL + g;
                        aw = (partner.EdgeX - g) - ax;
                    }
                    else
                    {
                        ax = partner.EdgeX + g;
                        aw = (mon.MonR - g) - ax;
                    }
                    if (aw >= 180)
                        return new TargetBox(ax, by, aw, bh, true, mon.ScreenKey);
                }
            }

            int lrPct;
            if (vBand == "top")
                lrPct = profile.TopLRPct;
            else if (profile.Mode == LayoutMode.SingleRow)
                lrPct = profile.MidLRPct;
            else if (vBand == "bot")
                lrPct = profile.BotLRPct;
            else
                lrPct = profile.MidLRPct;

            int leftW = MonitorEngine.RoundInt(zones.MonW * (lrPct / 100.0));
            int rightW = zones.MonW - leftW;

            int bx;
            int bw;
            if (hSide == "left")
            {
                bx = mon.MonL + g;
                bw = leftW - MonitorEngine.RoundInt(g * 1.5);
            }
            else
            {
                bx = mon.MonL + leftW + MonitorEngine.RoundInt(g * 0.5);
                bw = rightW - MonitorEngine.RoundInt(g * 1.5);
            }

            return new TargetBox(bx, by, bw, bh, false, mon.ScreenKey);
        }

        // ====================================================================
        // Window Snapping, Cross-Screen Throw & Fallback Maximize Guard
        // ====================================================================
        private void FallbackMaximizeGuard()
        {
            if (_fallbackGuardScreens.Count == 0)
                return;

            try
            {
                IntPtr hwnd = NativeMethods.GetForegroundWindow();
                if (hwnd == IntPtr.Zero || IsIgnoredWindow(hwnd))
                    return;
                if (NativeMethods.GetWindowMinMax(hwnd) != 1)
                    return;

                NativeMethods.RECT rect;
                if (!NativeMethods.GetWindowRect(hwnd, out rect))
                    return;

                int cx = MonitorEngine.RoundInt((rect.Left + rect.Right) / 2.0);
                int cy = MonitorEngine.RoundInt((rect.Top + rect.Bottom) / 2.0);
                MonitorDescriptor mon = _monitor.GetMonitorAtPoint(cx, cy);
                if (mon == null || !_fallbackGuardScreens.Contains(mon.ScreenKey))
                    return;

                ScreenProfile profile = _config.GetOrCreateProfile(mon.ScreenKey, mon.IsPrimary, mon.IsPortrait);
                if (profile != null && profile.Enabled && profile.LockTop && profile.TopPct > 0)
                {
                    NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);
                    SnapWindowToZone(hwnd, mon.ScreenKey, "main", 0);
                }
            }
            catch
            {
            }
        }

        private MonitorDescriptor ResolveHotkeyTargetMonitor(IntPtr activeHwnd)
        {
            // 1. Active window's monitor if enabled
            if (activeHwnd != IntPtr.Zero)
            {
                MonitorDescriptor winMon = _monitor.GetMonitorForWindow(activeHwnd);
                if (winMon != null)
                {
                    ScreenProfile p = GetProfile(winMon.ScreenKey);
                    if (p != null && p.Enabled)
                        return winMon;
                }
            }

            // 2. Cursor's monitor if enabled
            NativeMethods.POINT pt;
            if (NativeMethods.GetCursorPos(out pt))
            {
                MonitorDescriptor curMon = _monitor.GetMonitorAtPoint(pt.X, pt.Y);
                if (curMon != null)
                {
                    ScreenProfile p = GetProfile(curMon.ScreenKey);
                    if (p != null && p.Enabled)
                        return curMon;
                }
            }

            // 3. SelectedScreenKey if enabled
            if (!string.IsNullOrEmpty(_selectedScreenKey))
            {
                MonitorDescriptor selMon = _monitor.GetMonitor(_selectedScreenKey);
                if (selMon != null)
                {
                    ScreenProfile p = GetProfile(selMon.ScreenKey);
                    if (p != null && p.Enabled)
                        return selMon;
                }
            }

            // 4. First enabled monitor
            IList<MonitorDescriptor> mons = _monitor.Monitors;
            for (int i = 0; i < mons.Count; i++)
            {
                ScreenProfile p = GetProfile(mons[i].ScreenKey);
                if (p != null && p.Enabled)
                    return mons[i];
            }

            return null;
        }

        private void SnapActiveWindow(string zoneName)
        {
            try
            {
                IntPtr hwnd = NativeMethods.GetForegroundWindow();
                if (hwnd == IntPtr.Zero || IsIgnoredWindow(hwnd))
                    return;

                MonitorDescriptor targetMon = ResolveHotkeyTargetMonitor(hwnd);
                if (targetMon == null)
                    return;

                ScreenProfile profile = _config.GetOrCreateProfile(targetMon.ScreenKey, targetMon.IsPrimary, targetMon.IsPortrait);
                string resolvedZone = zoneName;
                if (profile.Mode == LayoutMode.SingleRow && (resolvedZone == "mid" || resolvedZone == "bot"))
                    resolvedZone = "main";
                if (resolvedZone == "top" && profile.TopPct <= 0)
                    resolvedZone = "main";

                SnapWindowToZone(hwnd, targetMon.ScreenKey, resolvedZone, 0);
            }
            catch
            {
            }
        }

        private void SnapActiveHalf(string side)
        {
            try
            {
                IntPtr hwnd = NativeMethods.GetForegroundWindow();
                if (hwnd == IntPtr.Zero || IsIgnoredWindow(hwnd))
                    return;

                MonitorDescriptor targetMon = ResolveHotkeyTargetMonitor(hwnd);
                if (targetMon == null)
                    return;

                ScreenProfile profile = _config.GetOrCreateProfile(targetMon.ScreenKey, targetMon.IsPrimary, targetMon.IsPortrait);
                ZoneRects zones = _monitor.GetZoneRects(targetMon, profile);
                string vBand = (profile.Mode == LayoutMode.SingleRow) ? "main" : "mid";

                int wL, wT, wR, wB;
                if (zones != null && NativeMethods.GetVisibleWindowRect(hwnd, out wL, out wT, out wR, out wB))
                {
                    double cx = (wL + wR) / 2.0;
                    double cy = (wT + wB) / 2.0;
                    if (cx >= targetMon.MonL && cx <= targetMon.MonR && cy >= targetMon.MonT && cy <= targetMon.MonB)
                        vBand = DetectWindowBand(wT, wB, zones, profile);
                }

                SnapWindowToZone(hwnd, targetMon.ScreenKey, vBand + "_" + side, 0);
            }
            catch
            {
            }
        }

        private void ThrowActiveWindowToNextScreen()
        {
            try
            {
                IntPtr hwnd = NativeMethods.GetForegroundWindow();
                if (hwnd == IntPtr.Zero || IsIgnoredWindow(hwnd))
                    return;

                // Collect enabled monitors in spatial DisplayNumber order (1 -> 2 -> 3 -> 1)
                List<MonitorDescriptor> enabledMons = new List<MonitorDescriptor>();
                IList<MonitorDescriptor> allMons = _monitor.Monitors;
                for (int i = 0; i < allMons.Count; i++)
                {
                    ScreenProfile p = GetProfile(allMons[i].ScreenKey);
                    if (p != null && p.Enabled)
                        enabledMons.Add(allMons[i]);
                }

                if (enabledMons.Count == 0)
                    return;

                MonitorDescriptor curMon = _monitor.GetMonitorForWindow(hwnd);
                int curIdx = -1;
                if (curMon != null)
                {
                    for (int i = 0; i < enabledMons.Count; i++)
                    {
                        if (string.Equals(enabledMons[i].ScreenKey, curMon.ScreenKey, StringComparison.OrdinalIgnoreCase))
                        {
                            curIdx = i;
                            break;
                        }
                    }
                }

                int nextIdx = (curIdx >= 0) ? ((curIdx + 1) % enabledMons.Count) : 0;
                MonitorDescriptor nextMon = enabledMons[nextIdx];
                ScreenProfile nextProfile = _config.GetOrCreateProfile(nextMon.ScreenKey, nextMon.IsPrimary, nextMon.IsPortrait);
                string landingZone = (nextProfile.Mode == LayoutMode.SingleRow) ? "main" : "mid";

                SnapWindowToZone(hwnd, nextMon.ScreenKey, landingZone, 0);
            }
            catch
            {
            }
        }

        private void SnapWindowToZone(IntPtr hwnd, string screenKey, string zoneName, int forceSplitX)
        {
            if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd))
                return;

            MonitorDescriptor mon = _monitor.GetMonitor(screenKey);
            if (mon == null)
                return;

            ScreenProfile profile = _config.GetOrCreateProfile(mon.ScreenKey, mon.IsPrimary, mon.IsPortrait);
            if (profile == null || !profile.Enabled)
                return;

            TargetBox box = GetTargetBox(mon, profile, zoneName, hwnd, forceSplitX);

            try
            {
                if (NativeMethods.GetWindowMinMax(hwnd) != 0)
                    NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);

                NativeMethods.MoveWindow(hwnd, box.X, box.Y, box.W, box.H, true);
                Thread.Sleep(25);

                int padL, padT, padR, padB;
                if (NativeMethods.GetWindowFramePadding(hwnd, out padL, out padT, out padR, out padB))
                {
                    NativeMethods.MoveWindow(
                        hwnd,
                        box.X - padL,
                        box.Y - padT,
                        box.W + padL + padR,
                        box.H + padT + padB,
                        true);
                }
                else
                {
                    NativeMethods.MoveWindow(hwnd, box.X, box.Y, box.W, box.H, true);
                }

                // Bottom-overflow taskbar clamp
                Thread.Sleep(15);
                ZoneRects zones = _monitor.GetZoneRects(mon, profile);
                int maxBottom = zones.BottomLimit - profile.GapPx;
                int aL, aT, aR, aB;
                if (NativeMethods.GetVisibleWindowRect(hwnd, out aL, out aT, out aR, out aB) && aB > maxBottom + 1)
                {
                    int overflow = aB - maxBottom;
                    int shift = Math.Min(overflow, Math.Max(0, aT - mon.MonT));
                    if (shift > 0)
                    {
                        NativeMethods.RECT curRect;
                        if (NativeMethods.GetWindowRect(hwnd, out curRect))
                        {
                            NativeMethods.MoveWindow(
                                hwnd,
                                curRect.Left,
                                curRect.Top - shift,
                                curRect.Right - curRect.Left,
                                curRect.Bottom - curRect.Top,
                                true);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private bool IsIgnoredWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
                return true;
            if (hwnd == _msgHwnd)
                return true;
            if (_monitor.IsAppBarHwnd(hwnd))
                return true;
            if (_ignoredHwnds.Contains(hwnd))
                return true;

            string cls = NativeMethods.GetWindowClassName(hwnd);
            if (string.IsNullOrEmpty(cls))
                return true;

            if (cls == "Progman" ||
                cls == "WorkerW" ||
                cls == "Shell_TrayWnd" ||
                cls == "Shell_SecondaryTrayWnd" ||
                cls == "XamlExplorerHostIslandWindow")
                return true;

            return false;
        }

        private void RaiseTogglePanelRequested()
        {
            Action handler = TogglePanelRequested;
            if (handler != null)
                handler();
        }

        private void RaiseConfigChangedExternally(string screenKey)
        {
            Action<string> handler = ConfigChangedExternally;
            if (handler != null)
                handler(screenKey);
        }

        private void RaiseStateChanged()
        {
            Action handler = StateChanged;
            if (handler != null)
                handler();
        }
    }
}
