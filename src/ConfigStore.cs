using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace Koma
{
    internal class ConfigStore
    {
        private const string SectionGlobal = "Global";
        private const string ScreenSectionPrefix = "Screen:";

        private readonly string _configPath;
        private readonly string _startupLnkPath;
        private readonly bool _isFirstRun;

        public ConfigStore()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            _configPath = Path.Combine(baseDir, "config.ini");
            string startupDir = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            _startupLnkPath = Path.Combine(startupDir, "Koma.lnk");
            _isFirstRun = !File.Exists(_configPath);
        }

        public string ConfigPath
        {
            get { return _configPath; }
        }

        public bool IsFirstRun
        {
            get { return _isFirstRun; }
        }

        public AppConfig Load(IList<MonitorDescriptor> monitors)
        {
            AppConfig cfg = new AppConfig();

            if (File.Exists(_configPath))
            {
                LoadFromKomaIni(cfg, _configPath);
            }

            return cfg;
        }

        private void LoadFromKomaIni(AppConfig cfg, string path)
        {
            cfg.DragSnapMode = ReadInt(path, SectionGlobal, "DragSnapMode", 1, 0, 2);
            cfg.SmartAutoFit = ReadInt(path, SectionGlobal, "SmartAutoFit", 1, 0, 1) != 0;
            cfg.HotkeysEnabled = ReadInt(path, SectionGlobal, "HotkeysEnabled", 1, 0, 1) != 0;
            cfg.Theme = ReadString(path, SectionGlobal, "Theme", "light");
            cfg.LastSelectedScreenKey = ReadString(path, SectionGlobal, "LastSelectedScreenKey", string.Empty);
            cfg.WindowWidth = ReadInt(path, SectionGlobal, "WindowWidth", 0, 0, 3840);
            cfg.WindowHeight = ReadInt(path, SectionGlobal, "WindowHeight", 0, 0, 2160);

            List<string> sections = ReadSectionNames(path);
            for (int i = 0; i < sections.Count; i++)
            {
                string sec = sections[i];
                if (!sec.StartsWith(ScreenSectionPrefix, StringComparison.OrdinalIgnoreCase))
                    continue;

                string rawKey = sec.Substring(ScreenSectionPrefix.Length);
                if (string.IsNullOrEmpty(rawKey))
                    continue;

                string screenKey = AppConfig.NormalizeKey(rawKey);
                ScreenProfile profile = new ScreenProfile();
                profile.ScreenKey = screenKey;
                profile.Enabled = ReadInt(path, sec, "Enabled", 0, 0, 1) != 0;
                profile.Mode = ParseLayoutMode(ReadString(path, sec, "Mode", "SplitRows"));
                profile.TopPct = ReadInt(path, sec, "TopPercent", 25, 0, 50);
                profile.SplitPct = ReadInt(path, sec, "SplitPercent", 50, 30, 70);
                profile.TopLRPct = ReadInt(path, sec, "TopLRPercent", 50, 15, 85);
                profile.MidLRPct = ReadInt(path, sec, "MidLRPercent", 50, 15, 85);
                profile.BotLRPct = ReadInt(path, sec, "BotLRPercent", 50, 15, 85);
                profile.GapPx = ReadInt(path, sec, "GapPx", 0, 0, 24);
                profile.LockTop = ReadInt(path, sec, "LockTopWorkArea", 1, 0, 1) != 0;

                cfg.Screens[screenKey] = profile;
            }
        }

        public void Save(AppConfig cfg)
        {
            if (cfg == null)
                return;

            WriteValue(_configPath, SectionGlobal, "DragSnapMode", cfg.DragSnapMode.ToString(CultureInfo.InvariantCulture));
            WriteValue(_configPath, SectionGlobal, "SmartAutoFit", cfg.SmartAutoFit ? "1" : "0");
            WriteValue(_configPath, SectionGlobal, "HotkeysEnabled", cfg.HotkeysEnabled ? "1" : "0");
            WriteValue(_configPath, SectionGlobal, "Theme", string.Equals(cfg.Theme, "dark", StringComparison.OrdinalIgnoreCase) ? "dark" : "light");
            WriteValue(_configPath, SectionGlobal, "LastSelectedScreenKey", cfg.LastSelectedScreenKey ?? string.Empty);
            WriteValue(_configPath, SectionGlobal, "WindowWidth", cfg.WindowWidth.ToString(CultureInfo.InvariantCulture));
            WriteValue(_configPath, SectionGlobal, "WindowHeight", cfg.WindowHeight.ToString(CultureInfo.InvariantCulture));

            if (cfg.Screens != null)
            {
                foreach (KeyValuePair<string, ScreenProfile> kvp in cfg.Screens)
                {
                    ScreenProfile p = kvp.Value;
                    if (p == null)
                        continue;

                    string key = AppConfig.NormalizeKey(string.IsNullOrEmpty(p.ScreenKey) ? kvp.Key : p.ScreenKey);
                    string sec = ScreenSectionPrefix + key;
                    WriteValue(_configPath, sec, "Enabled", p.Enabled ? "1" : "0");
                    WriteValue(_configPath, sec, "Mode", p.Mode == LayoutMode.SingleRow ? "SingleRow" : "SplitRows");
                    WriteValue(_configPath, sec, "TopPercent", p.TopPct.ToString(CultureInfo.InvariantCulture));
                    WriteValue(_configPath, sec, "SplitPercent", p.SplitPct.ToString(CultureInfo.InvariantCulture));
                    WriteValue(_configPath, sec, "TopLRPercent", p.TopLRPct.ToString(CultureInfo.InvariantCulture));
                    WriteValue(_configPath, sec, "MidLRPercent", p.MidLRPct.ToString(CultureInfo.InvariantCulture));
                    WriteValue(_configPath, sec, "BotLRPercent", p.BotLRPct.ToString(CultureInfo.InvariantCulture));
                    WriteValue(_configPath, sec, "GapPx", p.GapPx.ToString(CultureInfo.InvariantCulture));
                    WriteValue(_configPath, sec, "LockTopWorkArea", p.LockTop ? "1" : "0");
                }
            }
        }

        public bool IsStartupEnabled()
        {
            return File.Exists(_startupLnkPath);
        }

        public void SetStartupEnabled(bool enabled)
        {
            if (!enabled)
            {
                TryDeleteFile(_startupLnkPath);
                return;
            }

            string exePath = GetCurrentExePath();
            string workDir = Path.GetDirectoryName(exePath);
            if (string.IsNullOrEmpty(workDir))
                workDir = AppDomain.CurrentDomain.BaseDirectory;

            object shell = null;
            object shortcut = null;
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null)
                    throw new InvalidOperationException("WScript.Shell COM object is unavailable.");

                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember(
                    "CreateShortcut",
                    BindingFlags.InvokeMethod,
                    null,
                    shell,
                    new object[] { _startupLnkPath });

                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { exePath });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workDir });
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { exePath + ",0" });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "Koma 屏幕分镜工具" });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            finally
            {
                if (shortcut != null && Marshal.IsComObject(shortcut))
                    Marshal.FinalReleaseComObject(shortcut);
                if (shell != null && Marshal.IsComObject(shell))
                    Marshal.FinalReleaseComObject(shell);
            }
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    File.Delete(path);
            }
            catch
            {
            }
        }

        private static string GetCurrentExePath()
        {
            try
            {
                Assembly entry = Assembly.GetEntryAssembly();
                if (entry != null && !string.IsNullOrEmpty(entry.Location))
                    return entry.Location;
            }
            catch
            {
            }

            try
            {
                using (Process proc = Process.GetCurrentProcess())
                {
                    if (proc.MainModule != null && !string.IsNullOrEmpty(proc.MainModule.FileName))
                        return proc.MainModule.FileName;
                }
            }
            catch
            {
            }

            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Koma.exe");
        }

        private static LayoutMode ParseLayoutMode(string raw)
        {
            if (string.Equals(raw, "SingleRow", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(raw, "1", StringComparison.Ordinal))
            {
                return LayoutMode.SingleRow;
            }
            return LayoutMode.SplitRows;
        }

        private static List<string> ReadSectionNames(string filePath)
        {
            List<string> result = new List<string>();
            char[] buffer = new char[8192];
            uint len = NativeMethods.GetPrivateProfileSectionNames(buffer, (uint)buffer.Length, filePath);
            if (len == 0)
                return result;

            int start = 0;
            for (int i = 0; i < (int)len; i++)
            {
                if (buffer[i] == '\0')
                {
                    if (i > start)
                    {
                        string name = new string(buffer, start, i - start).Trim();
                        if (!string.IsNullOrEmpty(name))
                            result.Add(name);
                    }
                    start = i + 1;
                }
            }

            if (start < (int)len)
            {
                string tail = new string(buffer, start, (int)len - start).Trim();
                if (!string.IsNullOrEmpty(tail))
                    result.Add(tail);
            }

            return result;
        }

        private static string ReadString(string filePath, string section, string key, string defaultValue)
        {
            StringBuilder sb = new StringBuilder(256);
            NativeMethods.GetPrivateProfileString(section, key, defaultValue, sb, (uint)sb.Capacity, filePath);
            string val = sb.ToString().Trim();
            return string.IsNullOrEmpty(val) ? defaultValue : val;
        }

        private static int ReadInt(string filePath, string section, string key, int defaultValue, int min, int max)
        {
            string raw = ReadString(filePath, section, key, defaultValue.ToString(CultureInfo.InvariantCulture));
            int parsed;
            if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                parsed = defaultValue;
            return AppConfig.Clamp(parsed, min, max);
        }

        private static void WriteValue(string filePath, string section, string key, string value)
        {
            NativeMethods.WritePrivateProfileString(section, key, value, filePath);
        }
    }
}
