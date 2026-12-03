using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// WPHelper - Lightweight local-only companion bridge for Wallpaper Engine Web wallpapers.
// Binds strictly to 127.0.0.1:47821 (never reachable from outside this PC).
// Features:
//   1. Desktop Icons toggle (/status, /toggle)
//   2. Optional Idle Cursor Auto-Hide (/cursor/status, /cursor/config, /cursor/restore) — OFF by default
public static class WPHelper {
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO {
        public uint cbSize;
        public uint dwTime;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct WNDCLASSEX {
        public uint cbSize;
        public uint style;
        public WndProcDelegate lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public POINT pt;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CreateCursor(IntPtr hInst, int xHotSpot, int yHotSpot, int nWidth, int nHeight, byte[] pvANDPlane, byte[] pvXORPlane);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CopyIcon(IntPtr hIcon);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetSystemCursor(IntPtr hcur, uint id);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyCursor(IntPtr hCursor);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr OpenInputDesktop(uint dwFlags, bool fInherit, uint dwDesiredAccess);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseDesktop(IntPtr hDesktop);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(
        uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight, IntPtr hWndParent, IntPtr hMenu,
        IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern sbyte GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("wtsapi32.dll", SetLastError = true)]
    private static extern bool WTSRegisterSessionNotification(IntPtr hWnd, uint dwFlags);

    [DllImport("wtsapi32.dll", SetLastError = true)]
    private static extern bool WTSUnRegisterSessionNotification(IntPtr hWnd);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr GetModuleHandle(string lpModuleName);

    [DllImport("kernel32.dll")]
    private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

    private const uint WM_COMMAND = 0x0111;
    private const uint WM_DESTROY = 0x0002;
    private const uint WM_QUERYENDSESSION = 0x0011;
    private const uint WM_ENDSESSION = 0x0016;
    private const uint WM_POWERBROADCAST = 0x0218;
    private const uint WM_WTSSESSION_CHANGE = 0x02B1;

    private const int PBT_APMSUSPEND = 0x0004;
    private const int PBT_APMRESUMESUSPEND = 0x0007;
    private const int PBT_APMRESUMEAUTOMATIC = 0x0012;
    private const int WTS_SESSION_LOCK = 0x7;
    private const int WTS_SESSION_UNLOCK = 0x8;
    private const uint NOTIFY_FOR_THIS_SESSION = 0;

    private const uint SPI_SETCURSORS = 0x0057;
    private const uint DESKTOP_READOBJECTS = 0x0001;
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    private const int VK_LBUTTON = 0x01;
    private const int VK_RBUTTON = 0x02;
    private const int VK_MBUTTON = 0x04;

    private static readonly uint[] SYSTEM_CURSOR_IDS = new uint[] {
        32512, // OCR_NORMAL
        32513, // OCR_IBEAM
        32514, // OCR_WAIT
        32515, // OCR_CROSS
        32516, // OCR_UP
        32642, // OCR_SIZENWSE
        32643, // OCR_SIZENESW
        32644, // OCR_SIZEWE
        32645, // OCR_SIZENS
        32646, // OCR_SIZEALL
        32648, // OCR_NO
        32649, // OCR_HAND
        32650  // OCR_APPSTARTING
    };

    private static readonly IntPtr TOGGLE_DESKTOP_ICONS = new IntPtr(0x7402);
    private const int PORT = 47821;

    // Cursor auto-hide configuration & state (default: OFF)
    private static readonly object cursorLock = new object();
    private static readonly AutoResetEvent configSignal = new AutoResetEvent(false);
    private static bool cursorEnabled = false;
    private static int cursorTimeoutSec = 5;
    private static string cursorScope = "nonfullscreen"; // "desktop" | "nonfullscreen" | "everywhere"
    private static bool cursorIgnoreKeyboard = true;
    private static bool cursorHidden = false;
    private static volatile bool sessionLocked = false;
    private static long lastActivityTick = Environment.TickCount;
    private static IntPtr blankCursorTemplate = IntPtr.Zero;
    private static WndProcDelegate keptWndProc;

    private static string ConfigFilePath {
        get {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WPHelper"
            );
            return Path.Combine(dir, "config.ini");
        }
    }

    private static string GetClass(IntPtr hWnd) {
        if (hWnd == IntPtr.Zero) return string.Empty;
        var sb = new StringBuilder(128);
        GetClassName(hWnd, sb, sb.Capacity);
        return sb.ToString();
    }

    private static IntPtr FindDescendantDefView(IntPtr parent) {
        IntPtr direct = FindWindowEx(parent, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (direct != IntPtr.Zero) return direct;
        IntPtr found = IntPtr.Zero;
        EnumChildWindows(parent, (child, lParam) => {
            if (GetClass(child) == "SHELLDLL_DefView") {
                found = child;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private static IntPtr FindShellDefView() {
        IntPtr progman = FindWindow("Progman", null);
        if (progman != IntPtr.Zero) {
            IntPtr dv = FindDescendantDefView(progman);
            if (dv != IntPtr.Zero) return dv;
        }
        IntPtr found = IntPtr.Zero;
        EnumWindows((topHandle, lParam) => {
            string cls = GetClass(topHandle);
            if (cls == "WorkerW" || cls == "Progman") {
                IntPtr dv = FindDescendantDefView(topHandle);
                if (dv != IntPtr.Zero) {
                    found = dv;
                    return false;
                }
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private static bool? GetIconsVisible() {
        IntPtr defView = FindShellDefView();
        if (defView == IntPtr.Zero) return null;
        IntPtr listView = FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
        if (listView == IntPtr.Zero) return null;
        return IsWindowVisible(listView);
    }

    private static bool? ToggleIcons() {
        IntPtr defView = FindShellDefView();
        if (defView == IntPtr.Zero) return null;
        PostMessage(defView, WM_COMMAND, TOGGLE_DESKTOP_ICONS, IntPtr.Zero);
        Thread.Sleep(40);
        return GetIconsVisible();
    }

    // =========================================================================
    // IDLE CURSOR AUTO-HIDE ENGINE
    // =========================================================================
    private static string NormalizeScope(string scope) {
        if (string.IsNullOrEmpty(scope)) return "nonfullscreen";
        string s = scope.Trim().ToLowerInvariant();
        if (s == "desktop" || s == "nonfullscreen" || s == "everywhere") return s;
        return "nonfullscreen";
    }

    private static bool ParseBool(string val, bool fallback) {
        if (string.IsNullOrEmpty(val)) return fallback;
        string v = val.Trim().ToLowerInvariant();
        if (v == "1" || v == "true" || v == "yes" || v == "on") return true;
        if (v == "0" || v == "false" || v == "no" || v == "off") return false;
        return fallback;
    }

    private static void LoadConfig() {
        string path = ConfigFilePath;
        lock (cursorLock) {
            cursorEnabled = false;
            cursorTimeoutSec = 5;
            cursorScope = "nonfullscreen";
            cursorIgnoreKeyboard = true;

            try {
                if (!File.Exists(path)) {
                    SaveConfigLocked();
                    return;
                }
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                foreach (string raw in lines) {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string line = raw.Trim();
                    if (line.StartsWith("#") || line.StartsWith(";")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim();
                    if (key == "cursor.enabled") {
                        cursorEnabled = ParseBool(val, false);
                    } else if (key == "cursor.timeout") {
                        int t;
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out t)) {
                            cursorTimeoutSec = Math.Max(1, Math.Min(60, t));
                        }
                    } else if (key == "cursor.scope") {
                        cursorScope = NormalizeScope(val);
                    } else if (key == "cursor.ignorekeyboard") {
                        cursorIgnoreKeyboard = ParseBool(val, true);
                    }
                }
            } catch {
                // Keep safe defaults (cursor auto-hide OFF)
            }
        }
    }

    private static void SaveConfigLocked() {
        try {
            string path = ConfigFilePath;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) {
                Directory.CreateDirectory(dir);
            }
            string content =
                "# WPHelper configuration\r\n" +
                "cursor.enabled=" + (cursorEnabled ? "true" : "false") + "\r\n" +
                "cursor.timeout=" + cursorTimeoutSec.ToString(CultureInfo.InvariantCulture) + "\r\n" +
                "cursor.scope=" + cursorScope + "\r\n" +
                "cursor.ignoreKeyboard=" + (cursorIgnoreKeyboard ? "true" : "false") + "\r\n";
            File.WriteAllText(path, content, Encoding.UTF8);
        } catch {
            // Non-fatal if filesystem is temporarily unavailable
        }
    }

    private static IntPtr EnsureBlankCursorLocked() {
        if (blankCursorTemplate == IntPtr.Zero) {
            byte[] andMask = new byte[128];
            byte[] xorMask = new byte[128];
            for (int i = 0; i < andMask.Length; i++) andMask[i] = 0xFF;
            blankCursorTemplate = CreateCursor(IntPtr.Zero, 0, 0, 32, 32, andMask, xorMask);
        }
        return blankCursorTemplate;
    }

    private static bool IsUserDesktopAccessible() {
        IntPtr desk = OpenInputDesktop(0, false, DESKTOP_READOBJECTS);
        if (desk == IntPtr.Zero) return false;
        CloseDesktop(desk);
        return true;
    }

    private static void HideCursors() {
        lock (cursorLock) {
            if (cursorHidden || sessionLocked) return;
            if (!IsUserDesktopAccessible()) return;
            IntPtr blank = EnsureBlankCursorLocked();
            if (blank == IntPtr.Zero) return;

            bool anyChanged = false;
            for (int i = 0; i < SYSTEM_CURSOR_IDS.Length; i++) {
                IntPtr copy = CopyIcon(blank);
                if (copy != IntPtr.Zero) {
                    if (SetSystemCursor(copy, SYSTEM_CURSOR_IDS[i])) {
                        anyChanged = true;
                    } else {
                        DestroyCursor(copy);
                    }
                }
            }
            if (anyChanged) {
                cursorHidden = true;
            }
        }
    }

    private static void RestoreCursors(bool force) {
        lock (cursorLock) {
            if (!force && !cursorHidden) return;
            SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, 0);
            cursorHidden = false;
        }
    }

    private static void ResetIdleTimer() {
        Interlocked.Exchange(ref lastActivityTick, unchecked((uint)Environment.TickCount));
    }

    private static bool IsDesktopForeground() {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return true;
        string cls = GetClass(fg);
        return cls == "Progman" || cls == "WorkerW";
    }

    private static bool IsForegroundFullscreen() {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        string cls = GetClass(fg);
        if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") {
            return false;
        }
        RECT wr;
        if (!GetWindowRect(fg, out wr)) return false;
        IntPtr mon = MonitorFromWindow(fg, MONITOR_DEFAULTTONEAREST);
        if (mon == IntPtr.Zero) return false;
        MONITORINFO mi = new MONITORINFO();
        mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
        if (!GetMonitorInfo(mon, ref mi)) return false;

        return wr.Left <= mi.rcMonitor.Left &&
               wr.Top <= mi.rcMonitor.Top &&
               wr.Right >= mi.rcMonitor.Right &&
               wr.Bottom >= mi.rcMonitor.Bottom;
    }

    private static bool ScopeAllowsHide(string scope) {
        if (scope == "everywhere") return true;
        if (scope == "desktop") return IsDesktopForeground();
        return !IsForegroundFullscreen();
    }

    private static void CursorMonitorLoop() {
        POINT lastPt;
        GetCursorPos(out lastPt);
        ResetIdleTimer();
        uint lastInputTime = 0;

        while (true) {
            bool enabled;
            int timeoutMs;
            string scope;
            bool ignoreKb;
            lock (cursorLock) {
                enabled = cursorEnabled;
                timeoutMs = cursorTimeoutSec * 1000;
                scope = cursorScope;
                ignoreKb = cursorIgnoreKeyboard;
            }

            if (!enabled) {
                RestoreCursors(false);
                // Block completely with 0% CPU while feature is OFF
                configSignal.WaitOne();
                GetCursorPos(out lastPt);
                ResetIdleTimer();
                continue;
            }

            if (sessionLocked || !IsUserDesktopAccessible()) {
                RestoreCursors(false);
                configSignal.WaitOne(250);
                continue;
            }

            POINT pt;
            bool gotPt = GetCursorPos(out pt);
            bool mouseButtonDown =
                (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0 ||
                (GetAsyncKeyState(VK_RBUTTON) & 0x8000) != 0 ||
                (GetAsyncKeyState(VK_MBUTTON) & 0x8000) != 0;

            bool moved = gotPt && (pt.X != lastPt.X || pt.Y != lastPt.Y);
            if (moved || mouseButtonDown) {
                lastPt = pt;
                ResetIdleTimer();
                RestoreCursors(false);
            } else if (!ignoreKb) {
                LASTINPUTINFO lii = new LASTINPUTINFO();
                lii.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
                if (GetLastInputInfo(ref lii) && lii.dwTime != lastInputTime) {
                    lastInputTime = lii.dwTime;
                    ResetIdleTimer();
                    RestoreCursors(false);
                }
            }

            bool allowed = ScopeAllowsHide(scope);
            if (!allowed) {
                RestoreCursors(false);
            } else {
                uint nowTick = unchecked((uint)Environment.TickCount);
                uint prevTick = unchecked((uint)Interlocked.Read(ref lastActivityTick));
                uint elapsedMs = unchecked(nowTick - prevTick);
                if (elapsedMs >= (uint)timeoutMs) {
                    HideCursors();
                }
            }

            configSignal.WaitOne(75);
        }
    }

    private static IntPtr HiddenWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam) {
        if (msg == WM_WTSSESSION_CHANGE) {
            int ev = wParam.ToInt32();
            if (ev == WTS_SESSION_LOCK) {
                sessionLocked = true;
                RestoreCursors(true);
            } else if (ev == WTS_SESSION_UNLOCK) {
                sessionLocked = false;
                RestoreCursors(true);
                ResetIdleTimer();
                configSignal.Set();
            }
        } else if (msg == WM_POWERBROADCAST) {
            int ev = wParam.ToInt32();
            if (ev == PBT_APMSUSPEND) {
                RestoreCursors(true);
            } else if (ev == PBT_APMRESUMEAUTOMATIC || ev == PBT_APMRESUMESUSPEND) {
                sessionLocked = false;
                RestoreCursors(true);
                ResetIdleTimer();
                configSignal.Set();
            }
        } else if (msg == WM_QUERYENDSESSION || msg == WM_ENDSESSION || msg == WM_DESTROY) {
            RestoreCursors(true);
        }
        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private static void SessionEventLoop() {
        try {
            IntPtr hInst = GetModuleHandle(null);
            string clsName = "WPHelperSessionWnd";
            keptWndProc = new WndProcDelegate(HiddenWndProc);

            WNDCLASSEX wc = new WNDCLASSEX();
            wc.cbSize = (uint)Marshal.SizeOf(typeof(WNDCLASSEX));
            wc.lpfnWndProc = keptWndProc;
            wc.hInstance = hInst;
            wc.lpszClassName = clsName;
            RegisterClassEx(ref wc);

            // Top-level hidden window (never shown) receives WM_POWERBROADCAST and WM_WTSSESSION_CHANGE
            IntPtr hWnd = CreateWindowEx(0, clsName, "", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
            if (hWnd == IntPtr.Zero) return;

            WTSRegisterSessionNotification(hWnd, NOTIFY_FOR_THIS_SESSION);
            try {
                MSG msg;
                while (GetMessage(out msg, IntPtr.Zero, 0, 0) > 0) {
                    TranslateMessage(ref msg);
                    DispatchMessage(ref msg);
                }
            } finally {
                WTSUnRegisterSessionNotification(hWnd);
            }
        } catch {
            // Non-fatal if window creation fails
        }
    }

    private static string BuildCursorJson() {
        lock (cursorLock) {
            return "{\"enabled\":" + (cursorEnabled ? "true" : "false") +
                   ",\"timeout\":" + cursorTimeoutSec.ToString(CultureInfo.InvariantCulture) +
                   ",\"scope\":\"" + cursorScope + "\"" +
                   ",\"ignoreKeyboard\":" + (cursorIgnoreKeyboard ? "true" : "false") +
                   ",\"hidden\":" + (cursorHidden ? "true" : "false") + "}";
        }
    }

    private static Dictionary<string, string> ParseQuery(string query) {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(query)) return map;
        string[] pairs = query.Split('&');
        foreach (string pair in pairs) {
            if (string.IsNullOrEmpty(pair)) continue;
            int eq = pair.IndexOf('=');
            if (eq > 0) {
                string k = Uri.UnescapeDataString(pair.Substring(0, eq));
                string v = Uri.UnescapeDataString(pair.Substring(eq + 1));
                map[k] = v;
            }
        }
        return map;
    }

    private static void ApplyCursorConfig(Dictionary<string, string> q) {
        bool shouldRestore = false;
        lock (cursorLock) {
            string val;
            if (q.TryGetValue("enabled", out val)) {
                cursorEnabled = ParseBool(val, cursorEnabled);
                if (!cursorEnabled) shouldRestore = true;
            }
            if (q.TryGetValue("timeout", out val)) {
                int t;
                if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out t)) {
                    cursorTimeoutSec = Math.Max(1, Math.Min(60, t));
                }
            }
            if (q.TryGetValue("scope", out val)) {
                cursorScope = NormalizeScope(val);
            }
            if (q.TryGetValue("ignoreKeyboard", out val)) {
                cursorIgnoreKeyboard = ParseBool(val, cursorIgnoreKeyboard);
            }
            SaveConfigLocked();
        }
        if (shouldRestore) {
            RestoreCursors(true);
        } else {
            ResetIdleTimer();
        }
        configSignal.Set();
    }

    private static void SendJson(NetworkStream stream, int statusCode, string statusText, string body) {
        byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
        string header =
            "HTTP/1.1 " + statusCode + " " + statusText + "\r\n" +
            "Content-Type: application/json; charset=utf-8\r\n" +
            "Access-Control-Allow-Origin: *\r\n" +
            "Access-Control-Allow-Private-Network: true\r\n" +
            "Access-Control-Allow-Methods: GET, POST, OPTIONS\r\n" +
            "Access-Control-Allow-Headers: Content-Type\r\n" +
            "Cache-Control: no-store\r\n" +
            "Content-Length: " + bodyBytes.Length + "\r\n" +
            "Connection: close\r\n\r\n";
        byte[] headerBytes = Encoding.ASCII.GetBytes(header);
        stream.Write(headerBytes, 0, headerBytes.Length);
        stream.Write(bodyBytes, 0, bodyBytes.Length);
        stream.Flush();
    }

    private static void HandleClient(TcpClient client) {
        using (client) {
            try {
                client.ReceiveTimeout = 1500;
                client.SendTimeout = 1500;
                using (NetworkStream stream = client.GetStream())
                using (var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true)) {
                    string reqLine = reader.ReadLine();
                    if (string.IsNullOrEmpty(reqLine)) return;

                    string line;
                    while (!string.IsNullOrEmpty(line = reader.ReadLine())) { }

                    string[] parts = reqLine.Split(' ');
                    string method = parts.Length > 0 ? parts[0].ToUpperInvariant() : "GET";
                    string rawTarget = parts.Length > 1 ? parts[1] : "/";
                    int qIdx = rawTarget.IndexOf('?');
                    string path = qIdx >= 0 ? rawTarget.Substring(0, qIdx) : rawTarget;
                    string query = qIdx >= 0 ? rawTarget.Substring(qIdx + 1) : string.Empty;

                    if (method == "OPTIONS") {
                        SendJson(stream, 200, "OK", "{}");
                        return;
                    }

                    if (path == "/toggle" || path == "/icons/toggle") {
                        bool? vis = ToggleIcons();
                        if (vis.HasValue) {
                            SendJson(stream, 200, "OK", "{\"ok\":true,\"visible\":" + (vis.Value ? "true" : "false") + "}");
                        } else {
                            SendJson(stream, 200, "OK", "{\"ok\":false,\"visible\":null}");
                        }
                        return;
                    }

                    if (path == "/status" || path == "/icons/status") {
                        bool? vis = GetIconsVisible();
                        string cursorJson = BuildCursorJson();
                        if (vis.HasValue) {
                            SendJson(stream, 200, "OK", "{\"ok\":true,\"app\":\"WPHelper\",\"visible\":" + (vis.Value ? "true" : "false") + ",\"cursor\":" + cursorJson + "}");
                        } else {
                            SendJson(stream, 200, "OK", "{\"ok\":false,\"app\":\"WPHelper\",\"visible\":null,\"cursor\":" + cursorJson + "}");
                        }
                        return;
                    }

                    if (path == "/cursor/status") {
                        SendJson(stream, 200, "OK", "{\"ok\":true,\"cursor\":" + BuildCursorJson() + "}");
                        return;
                    }

                    if (path == "/cursor/config") {
                        ApplyCursorConfig(ParseQuery(query));
                        SendJson(stream, 200, "OK", "{\"ok\":true,\"cursor\":" + BuildCursorJson() + "}");
                        return;
                    }

                    if (path == "/cursor/restore") {
                        RestoreCursors(true);
                        ResetIdleTimer();
                        SendJson(stream, 200, "OK", "{\"ok\":true,\"cursor\":" + BuildCursorJson() + "}");
                        return;
                    }

                    SendJson(stream, 404, "Not Found", "{\"ok\":false}");
                }
            } catch {
                // Ignore aborted or malformed local connections
            }
        }
    }

    [STAThread]
    public static void Main() {
        bool createdNew;
        using (var mutex = new Mutex(true, "Local\\WPHelper_v1", out createdNew)) {
            if (!createdNew) return;

            // Safety: restore system cursors on startup (recovers from any prior force-kill) and on exit/crash
            RestoreCursors(true);
            AppDomain.CurrentDomain.ProcessExit += (s, e) => RestoreCursors(true);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => RestoreCursors(true);

            LoadConfig();

            var listener = new TcpListener(IPAddress.Loopback, PORT);
            try {
                listener.Start();
            } catch {
                return;
            }

            Thread sessionThread = new Thread(SessionEventLoop);
            sessionThread.IsBackground = true;
            sessionThread.Start();

            Thread cursorThread = new Thread(CursorMonitorLoop);
            cursorThread.IsBackground = true;
            cursorThread.Start();

            try {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
            } catch { }

            while (true) {
                try {
                    TcpClient client = listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(_ => HandleClient(client));
                } catch {
                    Thread.Sleep(200);
                }
            }
        }
    }
}
