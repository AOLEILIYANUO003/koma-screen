using System;
using System.Drawing;
using System.Windows.Forms;

namespace Koma
{
    /// <summary>
    /// Minimal tray host using WinForms NotifyIcon ONLY for the taskbar icon,
    /// tooltip, left-click panel toggle, and right-click launching our custom WPF TrayPopupWindow.
    /// ZERO WinForms ContextMenuStrip!
    /// </summary>
    public class TrayManager : IDisposable
    {
        private NotifyIcon _notifyIcon;
        private Icon _currentIcon;
        private bool _disposed;
        private DateTime _lastLeftClickUtc = DateTime.MinValue;

        public event Action TogglePanelRequested;
        public event Action RightClickRequested;

        public TrayManager()
        {
            _notifyIcon = new NotifyIcon();
            _notifyIcon.Visible = true;
            _notifyIcon.MouseUp += OnNotifyIconMouseUp;
        }

        private void OnNotifyIconMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                DateTime now = DateTime.UtcNow;
                if ((now - _lastLeftClickUtc).TotalMilliseconds < 240)
                {
                    return;
                }
                _lastLeftClickUtc = now;
                if (TogglePanelRequested != null)
                {
                    TogglePanelRequested();
                }
            }
            else if (e.Button == MouseButtons.Right)
            {
                if (RightClickRequested != null)
                {
                    RightClickRequested();
                }
            }
        }

        public void UpdateState(bool hasAnyEnabled, string globalSummary, bool isDark)
        {
            if (_disposed || _notifyIcon == null) return;

            string tip = string.IsNullOrEmpty(globalSummary)
                ? (hasAnyEnabled ? "Koma 屏幕分镜 · 运行中 | Win+Alt+S" : "Koma 屏幕分镜 · 暂未启用屏幕")
                : string.Format("Koma · {0} | Win+Alt+S", globalSummary);

            if (tip.Length > 63)
            {
                tip = tip.Substring(0, 63);
            }
            _notifyIcon.Text = tip;

            Icon nextIcon = IconFactory.CreateTrayIcon(isDark, !hasAnyEnabled);
            Icon oldIcon = _currentIcon;
            _currentIcon = nextIcon;
            _notifyIcon.Icon = _currentIcon;
            if (oldIcon != null)
            {
                oldIcon.Dispose();
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            try
            {
                if (_notifyIcon != null)
                {
                    _notifyIcon.MouseUp -= OnNotifyIconMouseUp;
                    _notifyIcon.Visible = false;
                    _notifyIcon.Dispose();
                    _notifyIcon = null;
                }
            }
            catch { }

            try
            {
                if (_currentIcon != null)
                {
                    _currentIcon.Dispose();
                    _currentIcon = null;
                }
            }
            catch { }
        }
    }
}
