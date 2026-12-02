using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// WPHelper - Lightweight local-only companion bridge for Wallpaper Engine Web wallpapers.
// Binds strictly to 127.0.0.1:47821 (never reachable from outside this PC).
// Built to be easily extended with additional endpoints for future wallpapers.
public static class WPHelper {
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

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

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll")]
    private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

    private const uint WM_COMMAND = 0x0111;
    private static readonly IntPtr TOGGLE_DESKTOP_ICONS = new IntPtr(0x7402);
    private const int PORT = 47821;

    private static string GetClass(IntPtr hWnd) {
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
                    string path = parts.Length > 1 ? parts[1].Split('?')[0] : "/";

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
                        if (vis.HasValue) {
                            SendJson(stream, 200, "OK", "{\"ok\":true,\"app\":\"WPHelper\",\"visible\":" + (vis.Value ? "true" : "false") + "}");
                        } else {
                            SendJson(stream, 200, "OK", "{\"ok\":false,\"app\":\"WPHelper\",\"visible\":null}");
                        }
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

            var listener = new TcpListener(IPAddress.Loopback, PORT);
            try {
                listener.Start();
            } catch {
                return;
            }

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
