// Poll from a worker thread only. No title, document text, focus or keyboard access.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;

internal static class CodexReady
{
    const string AppId = "OpenAI.Codex_2p2nqsd0c76g0!App";
    const int ToolOrNoActivate = 0x00000080 | 0x08000000;
    const int ResizeOrMaximize = 0x00040000 | 0x00010000;
    const int ProcessQueryLimitedInformation = 0x1000;
    static readonly object PollLock = new object();
    static IntPtr waiting;
    static uint waitingPid;
    static readonly Stopwatch unavailable = new Stopwatch();

    [StructLayout(LayoutKind.Sequential)]
    struct Rect { public int left, top, right, bottom; }
    delegate bool Visit(IntPtr hwnd, IntPtr state);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visit fn, IntPtr arg);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd, uint type);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd, out Rect r);
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr hwnd, int index);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder name, int size);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inheritable, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern int GetApplicationUserModelId(IntPtr h, ref int length, StringBuilder id);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);

    static bool IsCodex(uint pid)
    {
        IntPtr handle = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (handle == IntPtr.Zero) return false;
        try
        {
            var b = new StringBuilder(256);
            int n = b.Capacity;
            return GetApplicationUserModelId(handle, ref n, b) == 0 &&
                String.Equals(b.ToString(), AppId, StringComparison.OrdinalIgnoreCase);
        }
        finally { CloseHandle(handle); }
    }

    static bool Eligible(IntPtr hwnd, out uint pid, bool forLayout=false)
    {
        pid = 0;
        if (!IsWindowVisible(hwnd) || IsIconic(hwnd) || !IsWindowEnabled(hwnd) ||
            GetWindow(hwnd, 4) != IntPtr.Zero || (GetWindowLongW(hwnd, -20) & ToolOrNoActivate) != 0 ||
            (GetWindowLongW(hwnd, -16) & ResizeOrMaximize) == 0) return false;
        var name = new StringBuilder(64);
        if (GetClassName(hwnd, name, name.Capacity) == 0 || name.ToString() != "Chrome_WidgetWin_1") return false;
        Rect client;
        int cloaked;
        if (!GetClientRect(hwnd, out client) || client.right < 480 || client.bottom < 300 ||
            (DwmGetWindowAttribute(hwnd, 14, out cloaked, 4) == 0 && cloaked != 0)) return false;
        return GetWindowThreadProcessId(hwnd, out pid) != 0 && IsCodex(pid) &&
               (forLayout || !IsHungAppWindow(hwnd));
    }

    // A real window is available before Chromium exposes its document. Layout
    // must not wait on a UI Automation call, nor treat this as readiness.
    internal static IntPtr FindFrameWindow()
    {
        IntPtr found=IntPtr.Zero;
        EnumWindows(delegate(IntPtr h,IntPtr ignored){
            uint pid;
            if(!Eligible(h,out pid,true))return true;
            found=h;
            return false;
        },IntPtr.Zero);
        return found;
    }

    static bool RendererVisible(IntPtr hwnd)
    {
        IntPtr child = IntPtr.Zero;
        while ((child = FindWindowEx(hwnd, child, "Chrome_RenderWidgetHostHWND", null)) != IntPtr.Zero)
        {
            Rect rect;
            if (IsWindowVisible(child) && GetClientRect(child, out rect) &&
                rect.right >= 400 && rect.bottom >= 240) return true;
        }
        return false;
    }

    // false = a document exists but has no usable UI yet.
    // null = the app's Chromium accessibility provider has not exposed the document.
    static bool? Interactive(IntPtr hwnd)
    {
        try
        {
            var root = AutomationElement.FromHandle(hwnd);
            if (root == null) return null;
            var visible = new PropertyCondition(AutomationElement.IsOffscreenProperty, false);
            var doc = root.FindFirst(TreeScope.Descendants, new AndCondition(visible,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document)));
            if (doc == null) return null;
            var button = doc.FindFirst(TreeScope.Descendants, new AndCondition(visible,
                new PropertyCondition(AutomationElement.IsEnabledProperty, true),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)));
            if (button == null) return false;
            var bounds = button.Current.BoundingRectangle;
            if (bounds.IsEmpty || bounds.Width < 8 || bounds.Height < 8) return false;
            string css = button.Current.ClassName ?? "";
            if (css.IndexOf("sidebar", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            // Alternate layouts or a sign-in screen may not have a sidebar.
            return doc.FindFirst(TreeScope.Descendants, new AndCondition(visible, new OrCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuBar),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Hyperlink)))) != null;
        }
        catch (ElementNotAvailableException) { return null; }
        catch (InvalidOperationException) { return null; }
        catch (COMException) { return null; }
        catch (ArgumentException) { return null; }
    }

    // A hung provider should neither block the splash UI nor queue up more calls.
    public static IntPtr FindReadyWindow(IntPtr expected)
    {
        if (expected == IntPtr.Zero) return IntPtr.Zero;
        if (!System.Threading.Monitor.TryEnter(PollLock)) return IntPtr.Zero;
        try
        {
            uint pid, after;
            if (!Eligible(expected, out pid))return IntPtr.Zero;
            bool? ready=Interactive(expected);
            if (!Eligible(expected, out after) || pid!=after)return IntPtr.Zero;
            if (ready.HasValue || !RendererVisible(expected))
            {
                waiting = IntPtr.Zero;
                unavailable.Reset();
                return ready==true ? expected : IntPtr.Zero;
            }
            // Fallback only if UIA keeps returning no document for the same live renderer.
            // Never apply this shortcut to an observable, blank document.
            if (waiting != expected || waitingPid != pid)
            {
                waiting = expected;
                waitingPid = pid;
                unavailable.Restart();
            }
            return unavailable.Elapsed.TotalSeconds >= 15 ? expected : IntPtr.Zero;
        }
        finally { System.Threading.Monitor.Exit(PollLock); }
    }
}
