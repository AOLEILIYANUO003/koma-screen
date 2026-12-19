using System;
using System.Collections.Generic;

namespace Koma
{
    public enum LayoutMode
    {
        SplitRows = 0,
        SingleRow = 1
    }

    public class ScreenProfile
    {
        private string _screenKey;
        private bool _enabled;
        private LayoutMode _mode;
        private int _topPct;
        private int _splitPct;
        private int _topLRPct;
        private int _midLRPct;
        private int _botLRPct;
        private int _gapPx;
        private bool _lockTop;

        public ScreenProfile()
        {
            _screenKey = string.Empty;
            _enabled = false;
            ResetToOrientationDefaults(true);
        }

        public string ScreenKey
        {
            get { return _screenKey; }
            set { _screenKey = value ?? string.Empty; }
        }

        public bool Enabled
        {
            get { return _enabled; }
            set { _enabled = value; }
        }

        public LayoutMode Mode
        {
            get { return _mode; }
            set
            {
                if (value == LayoutMode.SingleRow)
                    _mode = LayoutMode.SingleRow;
                else
                    _mode = LayoutMode.SplitRows;
            }
        }

        public int TopPct
        {
            get { return _topPct; }
            set { _topPct = AppConfig.Clamp(value, 0, 50); }
        }

        public int SplitPct
        {
            get { return _splitPct; }
            set { _splitPct = AppConfig.Clamp(value, 30, 70); }
        }

        public int TopLRPct
        {
            get { return _topLRPct; }
            set { _topLRPct = AppConfig.Clamp(value, 15, 85); }
        }

        public int MidLRPct
        {
            get { return _midLRPct; }
            set { _midLRPct = AppConfig.Clamp(value, 15, 85); }
        }

        public int BotLRPct
        {
            get { return _botLRPct; }
            set { _botLRPct = AppConfig.Clamp(value, 15, 85); }
        }

        public int GapPx
        {
            get { return _gapPx; }
            set { _gapPx = AppConfig.Clamp(value, 0, 24); }
        }

        public bool LockTop
        {
            get { return _lockTop; }
            set { _lockTop = value; }
        }

        public void ResetToOrientationDefaults(bool isPortrait)
        {
            if (isPortrait)
            {
                _mode = LayoutMode.SplitRows;
                _topPct = 25;
                _splitPct = 50;
                _topLRPct = 50;
                _midLRPct = 50;
                _botLRPct = 50;
                _gapPx = 0;
                _lockTop = true;
            }
            else
            {
                _mode = LayoutMode.SingleRow;
                _topPct = 0;
                _splitPct = 50;
                _topLRPct = 50;
                _midLRPct = 50;
                _botLRPct = 50;
                _gapPx = 0;
                _lockTop = false;
            }
        }
    }

    public class AppConfig
    {
        private int _dragSnapMode;
        private bool _smartAutoFit;
        private bool _hotkeysEnabled;
        private string _theme;
        private string _lastSelectedScreenKey;
        private int _windowWidth;
        private int _windowHeight;
        private Dictionary<string, ScreenProfile> _screens;

        public AppConfig()
        {
            _dragSnapMode = 1;
            _smartAutoFit = true;
            _hotkeysEnabled = true;
            _theme = "light";
            _lastSelectedScreenKey = string.Empty;
            _windowWidth = 0;
            _windowHeight = 0;
            _screens = new Dictionary<string, ScreenProfile>(StringComparer.OrdinalIgnoreCase);
        }

        public int DragSnapMode
        {
            get { return _dragSnapMode; }
            set { _dragSnapMode = Clamp(value, 0, 2); }
        }

        public bool SmartAutoFit
        {
            get { return _smartAutoFit; }
            set { _smartAutoFit = value; }
        }

        public bool HotkeysEnabled
        {
            get { return _hotkeysEnabled; }
            set { _hotkeysEnabled = value; }
        }

        public string Theme
        {
            get { return _theme; }
            set
            {
                if (string.Equals(value, "dark", StringComparison.OrdinalIgnoreCase))
                    _theme = "dark";
                else
                    _theme = "light";
            }
        }

        public string LastSelectedScreenKey
        {
            get { return _lastSelectedScreenKey; }
            set { _lastSelectedScreenKey = value ?? string.Empty; }
        }

        public int WindowWidth
        {
            get { return _windowWidth; }
            set { _windowWidth = (value <= 0) ? 0 : Clamp(value, 520, 3840); }
        }

        public int WindowHeight
        {
            get { return _windowHeight; }
            set { _windowHeight = (value <= 0) ? 0 : Clamp(value, 480, 2160); }
        }

        public Dictionary<string, ScreenProfile> Screens
        {
            get { return _screens; }
            set
            {
                if (value == null)
                    _screens = new Dictionary<string, ScreenProfile>(StringComparer.OrdinalIgnoreCase);
                else
                    _screens = value;
            }
        }

        public ScreenProfile GetOrCreateProfile(string screenKey, bool isPrimary, bool isPortrait)
        {
            string key = NormalizeKey(screenKey);
            ScreenProfile profile;
            if (_screens.TryGetValue(key, out profile) && profile != null)
            {
                profile.ScreenKey = key;
                return profile;
            }

            profile = new ScreenProfile();
            profile.ScreenKey = key;
            profile.Enabled = !isPrimary;
            profile.ResetToOrientationDefaults(isPortrait);
            _screens[key] = profile;
            return profile;
        }

        internal static string NormalizeKey(string screenKey)
        {
            if (string.IsNullOrEmpty(screenKey))
                return "DISPLAY1";

            string cleaned = screenKey.Trim().TrimEnd('\0');
            int lastSlash = cleaned.LastIndexOf('\\');
            if (lastSlash >= 0 && lastSlash + 1 < cleaned.Length)
                cleaned = cleaned.Substring(lastSlash + 1);

            cleaned = cleaned.Trim();
            if (string.IsNullOrEmpty(cleaned))
                return "DISPLAY1";

            return cleaned.ToUpperInvariant();
        }

        internal static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }

    public class MonitorDescriptor
    {
        public int DisplayNumber { get; set; }
        public string ScreenKey { get; set; }
        public string FriendlyName { get; set; }
        public IntPtr HMonitor { get; set; }
        public bool IsPrimary { get; set; }
        public bool IsPortrait { get; set; }
        public int MonL { get; set; }
        public int MonT { get; set; }
        public int MonR { get; set; }
        public int MonB { get; set; }
        public int MonW { get; set; }
        public int MonH { get; set; }
        public int WorkL { get; set; }
        public int WorkT { get; set; }
        public int WorkR { get; set; }
        public int WorkB { get; set; }
        public string ResolutionLabel { get; set; }

        public MonitorDescriptor()
        {
            ScreenKey = string.Empty;
            FriendlyName = string.Empty;
            ResolutionLabel = string.Empty;
        }
    }

    public struct PixelRect
    {
        public int X;
        public int Y;
        public int W;
        public int H;

        public int Right
        {
            get { return X + W; }
        }

        public int Bottom
        {
            get { return Y + H; }
        }

        public PixelRect(int x, int y, int w, int h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }
    }

    public class TargetBox
    {
        public int X;
        public int Y;
        public int W;
        public int H;
        public bool AutoFitted;
        public string ScreenKey;

        public int Right
        {
            get { return X + W; }
        }

        public int Bottom
        {
            get { return Y + H; }
        }

        public TargetBox()
        {
            ScreenKey = string.Empty;
        }

        public TargetBox(int x, int y, int w, int h, bool autoFitted)
            : this(x, y, w, h, autoFitted, string.Empty)
        {
        }

        public TargetBox(int x, int y, int w, int h, bool autoFitted, string screenKey)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
            AutoFitted = autoFitted;
            ScreenKey = screenKey ?? string.Empty;
        }
    }

    public class ZoneRects
    {
        public string ScreenKey;
        public LayoutMode Mode;
        public int MonL;
        public int MonT;
        public int MonR;
        public int MonB;
        public int MonW;
        public int MonH;
        public int TopPx;
        public int BottomLimit;
        public int SplitY;
        public PixelRect Top;
        public PixelRect Main;
        public PixelRect Mid;
        public PixelRect Bot;

        public ZoneRects()
        {
            ScreenKey = string.Empty;
        }
    }

    public class SnapPreviewEventArgs : EventArgs
    {
        public bool Visible;
        public string ScreenKey;
        public string ZoneName;
        public TargetBox Box;
        public string Title;
        public string BadgeIcon;
    }
}
