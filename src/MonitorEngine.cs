using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Koma
{
    internal enum AppBarApplyResult
    {
        Disabled,
        AppBarActive,
        NeedsFallbackGuard
    }

    internal sealed class AppBarNativeWindow : NativeWindow
    {
        public AppBarNativeWindow(string screenKey, int x, int y, int width, int height)
        {
            CreateParams cp = new CreateParams();
            cp.Caption = "Koma_AppBar_" + (screenKey ?? string.Empty);
            cp.X = x;
            cp.Y = y;
            cp.Width = width;
            cp.Height = height;
            cp.Style = unchecked((int)NativeMethods.WS_POPUP);
            cp.ExStyle =
                NativeMethods.WS_EX_TOOLWINDOW |
                NativeMethods.WS_EX_TRANSPARENT |
                NativeMethods.WS_EX_NOACTIVATE |
                NativeMethods.WS_EX_LAYERED;
            CreateHandle(cp);

            if (Handle != IntPtr.Zero)
            {
                NativeMethods.SetLayeredWindowAttributes(Handle, 0, 1, NativeMethods.LWA_ALPHA);
                NativeMethods.ShowWindow(Handle, NativeMethods.SW_SHOWNA);
                NativeMethods.MoveWindow(Handle, x, y, width, height, false);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == (int)NativeMethods.WM_APPBAR)
            {
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }
    }

    internal class MonitorEngine : IDisposable
    {
        private readonly List<MonitorDescriptor> _monitors;
        private readonly Dictionary<string, NativeMethods.RECT> _origWorkAreas;
        private readonly Dictionary<string, AppBarNativeWindow> _appBars;
        private readonly HashSet<string> _activeAppBarScreens;

        public MonitorEngine()
        {
            _monitors = new List<MonitorDescriptor>();
            _origWorkAreas = new Dictionary<string, NativeMethods.RECT>(StringComparer.OrdinalIgnoreCase);
            _appBars = new Dictionary<string, AppBarNativeWindow>(StringComparer.OrdinalIgnoreCase);
            _activeAppBarScreens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        public IList<MonitorDescriptor> Monitors
        {
            get { return _monitors.AsReadOnly(); }
        }

        public List<MonitorDescriptor> EnumerateMonitors()
        {
            List<MonitorDescriptor> list = new List<MonitorDescriptor>();
            HashSet<string> seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            NativeMethods.MonitorEnumProc callback = delegate(IntPtr hMon, IntPtr hdc, ref NativeMethods.RECT rc, IntPtr data)
            {
                NativeMethods.MONITORINFOEX mi = new NativeMethods.MONITORINFOEX();
                mi.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.MONITORINFOEX));
                if (NativeMethods.GetMonitorInfo(hMon, ref mi))
                {
                    string baseKey = AppConfig.NormalizeKey(mi.szDevice);
                    string key = baseKey;
                    int suffix = 2;
                    while (seenKeys.Contains(key))
                    {
                        key = string.Format("{0}_{1}", baseKey, suffix);
                        suffix++;
                    }
                    seenKeys.Add(key);

                    int monW = mi.rcMonitor.Right - mi.rcMonitor.Left;
                    int monH = mi.rcMonitor.Bottom - mi.rcMonitor.Top;
                    bool isPrimary = (mi.dwFlags & NativeMethods.MONITORINFOF_PRIMARY) != 0;
                    bool isPortrait = monH > monW;

                    MonitorDescriptor desc = new MonitorDescriptor();
                    desc.ScreenKey = key;
                    desc.HMonitor = hMon;
                    desc.IsPrimary = isPrimary;
                    desc.IsPortrait = isPortrait;
                    desc.MonL = mi.rcMonitor.Left;
                    desc.MonT = mi.rcMonitor.Top;
                    desc.MonR = mi.rcMonitor.Right;
                    desc.MonB = mi.rcMonitor.Bottom;
                    desc.MonW = monW;
                    desc.MonH = monH;
                    desc.WorkL = mi.rcWork.Left;
                    desc.WorkT = mi.rcWork.Top;
                    desc.WorkR = mi.rcWork.Right;
                    desc.WorkB = mi.rcWork.Bottom;
                    desc.ResolutionLabel = string.Format("{0}×{1}", monW, monH);
                    desc.FriendlyName = isPrimary ? "主屏" : (isPortrait ? "竖屏" : "横屏");
                    list.Add(desc);
                }
                return true;
            };

            NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);

            // Sort spatially: left-to-right (MonL), then top-to-bottom (MonT)
            list.Sort(delegate(MonitorDescriptor a, MonitorDescriptor b)
            {
                int cmp = a.MonL.CompareTo(b.MonL);
                if (cmp != 0) return cmp;
                cmp = a.MonT.CompareTo(b.MonT);
                if (cmp != 0) return cmp;
                return StringComparer.OrdinalIgnoreCase.Compare(a.ScreenKey, b.ScreenKey);
            });

            for (int i = 0; i < list.Count; i++)
            {
                list[i].DisplayNumber = i + 1;
            }

            return list;
        }

        public void RefreshMonitors()
        {
            List<MonitorDescriptor> latest = EnumerateMonitors();
            _monitors.Clear();
            _monitors.AddRange(latest);

            for (int i = 0; i < _monitors.Count; i++)
            {
                MonitorDescriptor mon = _monitors[i];
                if (!_activeAppBarScreens.Contains(mon.ScreenKey))
                {
                    NativeMethods.RECT work = new NativeMethods.RECT();
                    work.Left = mon.WorkL;
                    work.Top = mon.WorkT;
                    work.Right = mon.WorkR;
                    work.Bottom = mon.WorkB;
                    _origWorkAreas[mon.ScreenKey] = work;
                }
            }
        }

        public string GetMonitorSignature()
        {
            List<MonitorDescriptor> monitors = EnumerateMonitors();
            string priKey = string.Empty;
            for (int i = 0; i < monitors.Count; i++)
            {
                if (monitors[i].IsPrimary)
                {
                    priKey = monitors[i].ScreenKey;
                    break;
                }
            }

            // Deliberately exclude WorkT from signature so our own AppBar top locks do not retrigger topology reloads
            StringBuilder sb = new StringBuilder();
            sb.Append(monitors.Count).Append('|').Append(priKey);
            for (int i = 0; i < monitors.Count; i++)
            {
                MonitorDescriptor m = monitors[i];
                sb.Append('|')
                  .Append(m.ScreenKey).Append(':')
                  .Append(m.MonL).Append(',')
                  .Append(m.MonT).Append(',')
                  .Append(m.MonR).Append(',')
                  .Append(m.MonB).Append(';')
                  .Append(m.WorkL).Append(',')
                  .Append(m.WorkR).Append(',')
                  .Append(m.WorkB);
            }
            return sb.ToString();
        }

        public MonitorDescriptor GetMonitor(string screenKey)
        {
            if (string.IsNullOrEmpty(screenKey))
                return null;

            string key = AppConfig.NormalizeKey(screenKey);
            for (int i = 0; i < _monitors.Count; i++)
            {
                if (string.Equals(_monitors[i].ScreenKey, key, StringComparison.OrdinalIgnoreCase))
                    return _monitors[i];
            }
            return null;
        }

        public MonitorDescriptor GetMonitorByHandle(IntPtr hMonitor)
        {
            if (hMonitor == IntPtr.Zero)
                return null;

            for (int i = 0; i < _monitors.Count; i++)
            {
                if (_monitors[i].HMonitor == hMonitor)
                    return _monitors[i];
            }
            return null;
        }

        public MonitorDescriptor GetMonitorAtPoint(int x, int y)
        {
            for (int i = 0; i < _monitors.Count; i++)
            {
                MonitorDescriptor m = _monitors[i];
                if (x >= m.MonL && x < m.MonR && y >= m.MonT && y < m.MonB)
                    return m;
            }

            // Inclusive edge fallback
            for (int i = 0; i < _monitors.Count; i++)
            {
                MonitorDescriptor m = _monitors[i];
                if (x >= m.MonL && x <= m.MonR && y >= m.MonT && y <= m.MonB)
                    return m;
            }

            NativeMethods.POINT pt = new NativeMethods.POINT();
            pt.X = x;
            pt.Y = y;
            IntPtr hMon = NativeMethods.MonitorFromPoint(pt, NativeMethods.MONITOR_DEFAULTTONULL);
            return GetMonitorByHandle(hMon);
        }

        public MonitorDescriptor GetMonitorForWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
                return null;

            int l, t, r, b;
            if (NativeMethods.GetVisibleWindowRect(hwnd, out l, out t, out r, out b))
            {
                int cx = RoundInt((l + r) / 2.0);
                int cy = RoundInt((t + b) / 2.0);
                MonitorDescriptor byCenter = GetMonitorAtPoint(cx, cy);
                if (byCenter != null)
                    return byCenter;
            }

            IntPtr hMon = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
            return GetMonitorByHandle(hMon);
        }

        public bool IsAppBarActive(string screenKey)
        {
            if (string.IsNullOrEmpty(screenKey))
                return false;
            return _activeAppBarScreens.Contains(AppConfig.NormalizeKey(screenKey));
        }

        public bool IsAppBarHwnd(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
                return false;

            foreach (KeyValuePair<string, AppBarNativeWindow> kvp in _appBars)
            {
                if (kvp.Value != null && kvp.Value.Handle == hwnd)
                    return true;
            }
            return false;
        }

        public void GetLiveWorkBounds(MonitorDescriptor mon, out int wL, out int wT, out int wR, out int wB)
        {
            if (mon == null)
            {
                wL = 0;
                wT = 0;
                wR = 0;
                wB = 0;
                return;
            }

            wL = mon.MonL;
            wT = mon.MonT;
            wR = mon.MonR;
            wB = mon.MonB;

            bool appBarActive = IsAppBarActive(mon.ScreenKey);
            NativeMethods.RECT origWork;
            bool hasOrig = _origWorkAreas.TryGetValue(mon.ScreenKey, out origWork);
            if (!hasOrig)
            {
                origWork = new NativeMethods.RECT();
                origWork.Left = mon.WorkL;
                origWork.Top = mon.WorkT;
                origWork.Right = mon.WorkR;
                origWork.Bottom = mon.WorkB;
            }

            if (mon.HMonitor != IntPtr.Zero)
            {
                NativeMethods.MONITORINFO mi = new NativeMethods.MONITORINFO();
                mi.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.MONITORINFO));
                if (NativeMethods.GetMonitorInfo(mon.HMonitor, ref mi))
                {
                    int curWL = mi.rcWork.Left;
                    int curWT = mi.rcWork.Top;
                    int curWR = mi.rcWork.Right;
                    int curWB = mi.rcWork.Bottom;

                    if (curWL >= mon.MonL && curWR <= mon.MonR && curWR > curWL)
                    {
                        wL = curWL;
                        wR = curWR;
                        origWork.Left = curWL;
                        origWork.Right = curWR;
                    }

                    if (curWT >= mon.MonT && curWB <= mon.MonB && curWB > curWT)
                    {
                        wB = curWB;
                        origWork.Bottom = curWB;
                        if (!appBarActive)
                        {
                            wT = curWT;
                            origWork.Top = curWT;
                        }
                        else
                        {
                            wT = (origWork.Top >= mon.MonT && origWork.Top < wB) ? origWork.Top : mon.MonT;
                        }
                    }

                    _origWorkAreas[mon.ScreenKey] = origWork;
                }
            }

            // Defensive taskbar avoidance when rcWork.Bottom is still flush with physical bottom
            if (wB >= mon.MonB - 2)
            {
                try
                {
                    NativeMethods.APPBARDATA abd = new NativeMethods.APPBARDATA();
                    abd.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.APPBARDATA));
                    ulong tbState = NativeMethods.SHAppBarMessage(NativeMethods.ABM_GETSTATE, ref abd).ToUInt64();
                    if ((tbState & NativeMethods.ABS_AUTOHIDE) == 0)
                    {
                        string[] classes = new string[] { "Shell_SecondaryTrayWnd", "Shell_TrayWnd" };
                        for (int c = 0; c < classes.Length; c++)
                        {
                            IntPtr tbHwnd = IntPtr.Zero;
                            while (true)
                            {
                                tbHwnd = NativeMethods.FindWindowEx(IntPtr.Zero, tbHwnd, classes[c], null);
                                if (tbHwnd == IntPtr.Zero)
                                    break;
                                if (!NativeMethods.IsWindowVisible(tbHwnd))
                                    continue;

                                NativeMethods.RECT rect;
                                if (!NativeMethods.GetWindowRect(tbHwnd, out rect))
                                    continue;

                                double tcx = (rect.Left + rect.Right) / 2.0;
                                int tbW = rect.Right - rect.Left;
                                int tbH = rect.Bottom - rect.Top;

                                if (tcx >= mon.MonL && tcx <= mon.MonR &&
                                    tbW >= mon.MonW * 0.5 &&
                                    tbH >= 20 && tbH <= 180 &&
                                    rect.Bottom >= mon.MonB - 6 &&
                                    rect.Top > mon.MonT + 200 &&
                                    rect.Top < mon.MonB)
                                {
                                    wB = Math.Min(wB, rect.Top);
                                    origWork.Bottom = wB;
                                    _origWorkAreas[mon.ScreenKey] = origWork;
                                }
                            }
                        }
                    }
                }
                catch
                {
                }
            }
        }

        public ZoneRects GetZoneRects(MonitorDescriptor mon, ScreenProfile profile)
        {
            if (mon == null || profile == null)
                return null;

            int monW = mon.MonR - mon.MonL;
            int monH = mon.MonB - mon.MonT;

            int wL, wT, wR, wB;
            GetLiveWorkBounds(mon, out wL, out wT, out wR, out wB);

            int bottomLimit = (wB > mon.MonT && wB <= mon.MonB) ? wB : mon.MonB;
            int topPx = RoundInt(monH * (profile.TopPct / 100.0));

            int availTop = Math.Max(wT, mon.MonT + topPx);
            int availH = Math.Max(200, bottomLimit - availTop);

            ZoneRects zones = new ZoneRects();
            zones.ScreenKey = mon.ScreenKey;
            zones.Mode = profile.Mode;
            zones.MonL = mon.MonL;
            zones.MonT = mon.MonT;
            zones.MonR = mon.MonR;
            zones.MonB = mon.MonB;
            zones.MonW = monW;
            zones.MonH = monH;
            zones.TopPx = topPx;
            zones.BottomLimit = bottomLimit;
            zones.Top = new PixelRect(mon.MonL, mon.MonT, monW, (profile.TopPct > 0) ? Math.Max(80, topPx) : 0);
            zones.Main = new PixelRect(mon.MonL, availTop, monW, availH);

            if (profile.Mode == LayoutMode.SingleRow)
            {
                zones.SplitY = bottomLimit;
                zones.Mid = zones.Main;
                zones.Bot = zones.Main;
            }
            else
            {
                int midH = RoundInt(availH * (profile.SplitPct / 100.0));
                int botH = availH - midH;
                zones.SplitY = availTop + midH;
                zones.Mid = new PixelRect(mon.MonL, availTop, monW, midH);
                zones.Bot = new PixelRect(mon.MonL, availTop + midH, monW, botH);
            }

            return zones;
        }

        public AppBarApplyResult ApplyAppBarForScreen(MonitorDescriptor mon, ScreenProfile profile)
        {
            if (mon == null)
                return AppBarApplyResult.Disabled;

            RemoveAppBarForScreen(mon.ScreenKey);

            if (profile == null || !profile.Enabled || !profile.LockTop || profile.TopPct <= 0)
                return AppBarApplyResult.Disabled;

            ZoneRects zones = GetZoneRects(mon, profile);
            if (zones == null || zones.TopPx < 20)
                return AppBarApplyResult.Disabled;

            // Snapshot work areas of all OTHER connected monitors to guarantee we never corrupt them
            Dictionary<string, NativeMethods.RECT> otherWorkBefore = new Dictionary<string, NativeMethods.RECT>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _monitors.Count; i++)
            {
                MonitorDescriptor other = _monitors[i];
                if (string.Equals(other.ScreenKey, mon.ScreenKey, StringComparison.OrdinalIgnoreCase))
                    continue;
                NativeMethods.RECT r;
                if (TryGetMonitorWorkArea(other.HMonitor, out r))
                    otherWorkBefore[other.ScreenKey] = r;
            }

            if (RegisterAppBar(mon.ScreenKey, mon.MonL, mon.MonT, mon.MonR, mon.MonT + zones.TopPx))
            {
                Thread.Sleep(80);

                bool otherTouched = false;
                for (int i = 0; i < _monitors.Count; i++)
                {
                    MonitorDescriptor other = _monitors[i];
                    if (string.Equals(other.ScreenKey, mon.ScreenKey, StringComparison.OrdinalIgnoreCase))
                        continue;

                    NativeMethods.RECT before;
                    NativeMethods.RECT after;
                    if (otherWorkBefore.TryGetValue(other.ScreenKey, out before) &&
                        TryGetMonitorWorkArea(other.HMonitor, out after))
                    {
                        if (after.Top != before.Top ||
                            after.Left != before.Left ||
                            after.Right != before.Right ||
                            after.Bottom != before.Bottom)
                        {
                            otherTouched = true;
                            break;
                        }
                    }
                }

                NativeMethods.RECT targetWorkAfter;
                bool hasTargetAfter = TryGetMonitorWorkArea(mon.HMonitor, out targetWorkAfter);
                bool targetWorked = hasTargetAfter && (targetWorkAfter.Top >= mon.MonT + zones.TopPx - 10);

                if (!otherTouched && targetWorked)
                {
                    _activeAppBarScreens.Add(mon.ScreenKey);
                    return AppBarApplyResult.AppBarActive;
                }

                RemoveAppBarForScreen(mon.ScreenKey);
            }

            return AppBarApplyResult.NeedsFallbackGuard;
        }

        private bool RegisterAppBar(string screenKey, int x1, int y1, int x2, int y2)
        {
            int w = x2 - x1;
            int h = y2 - y1;
            if (w <= 0 || h <= 0)
                return false;

            AppBarNativeWindow win = null;
            try
            {
                win = new AppBarNativeWindow(screenKey, x1, y1, w, h);
                if (win.Handle == IntPtr.Zero)
                    return false;

                NativeMethods.APPBARDATA abd = new NativeMethods.APPBARDATA();
                abd.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.APPBARDATA));
                abd.hWnd = win.Handle;
                abd.uCallbackMessage = NativeMethods.WM_APPBAR;
                abd.uEdge = NativeMethods.ABE_TOP;
                abd.rc.Left = x1;
                abd.rc.Top = y1;
                abd.rc.Right = x2;
                abd.rc.Bottom = y2;

                if (NativeMethods.SHAppBarMessage(NativeMethods.ABM_NEW, ref abd) == UIntPtr.Zero)
                {
                    DestroyWindowSafely(win);
                    return false;
                }

                NativeMethods.SHAppBarMessage(NativeMethods.ABM_QUERYPOS, ref abd);

                abd.rc.Left = x1;
                abd.rc.Top = y1;
                abd.rc.Right = x2;
                abd.rc.Bottom = y2;

                NativeMethods.SHAppBarMessage(NativeMethods.ABM_SETPOS, ref abd);
                NativeMethods.MoveWindow(win.Handle, x1, y1, w, h, false);

                _appBars[screenKey] = win;
                return true;
            }
            catch
            {
                DestroyWindowSafely(win);
                return false;
            }
        }

        public void RemoveAppBarForScreen(string screenKey)
        {
            if (string.IsNullOrEmpty(screenKey))
                return;

            string key = AppConfig.NormalizeKey(screenKey);
            AppBarNativeWindow win;
            if (_appBars.TryGetValue(key, out win))
            {
                _appBars.Remove(key);
                UnregisterAndDestroyAppBar(win);
            }
            _activeAppBarScreens.Remove(key);
        }

        public void RemoveAllAppBars()
        {
            List<AppBarNativeWindow> windows = new List<AppBarNativeWindow>(_appBars.Values);
            _appBars.Clear();
            _activeAppBarScreens.Clear();

            for (int i = 0; i < windows.Count; i++)
            {
                UnregisterAndDestroyAppBar(windows[i]);
            }
        }

        private static void UnregisterAndDestroyAppBar(AppBarNativeWindow win)
        {
            if (win == null)
                return;

            IntPtr hwnd = win.Handle;
            if (hwnd != IntPtr.Zero)
            {
                try
                {
                    NativeMethods.APPBARDATA abd = new NativeMethods.APPBARDATA();
                    abd.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.APPBARDATA));
                    abd.hWnd = hwnd;
                    NativeMethods.SHAppBarMessage(NativeMethods.ABM_REMOVE, ref abd);
                }
                catch
                {
                }
            }

            DestroyWindowSafely(win);
        }

        private static void DestroyWindowSafely(AppBarNativeWindow win)
        {
            if (win == null)
                return;

            try
            {
                if (win.Handle != IntPtr.Zero)
                    win.DestroyHandle();
            }
            catch
            {
            }
        }

        private static bool TryGetMonitorWorkArea(IntPtr hMonitor, out NativeMethods.RECT workArea)
        {
            workArea = new NativeMethods.RECT();
            if (hMonitor == IntPtr.Zero)
                return false;

            NativeMethods.MONITORINFO mi = new NativeMethods.MONITORINFO();
            mi.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.MONITORINFO));
            if (!NativeMethods.GetMonitorInfo(hMonitor, ref mi))
                return false;

            workArea = mi.rcWork;
            return true;
        }

        internal static int RoundInt(double value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }

        public void Dispose()
        {
            RemoveAllAppBars();
        }
    }
}
