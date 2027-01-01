using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;

// Called on a worker. Only read structural metadata, never names, values or text.
internal sealed class ShellLayout
{
    internal bool Home;
    internal double Sidebar = .25, Top = .11, Bottom = .73;

    internal static ShellLayout Probe(IntPtr target)
    {
        if (target == IntPtr.Zero) return new ShellLayout();
        try
        {
            var root = AutomationElement.FromHandle(target);
            var bounds = root.Current.BoundingRectangle;
            if (bounds.IsEmpty || bounds.Width < 320 || bounds.Height < 220)
                return new ShellLayout();
            var scan = new Scan(bounds);
            scan.Visit(root, bounds, -1, 0);
            scan.Result.Home = scan.HomePanel && scan.CenteredEdit && !scan.Thread && !scan.Limited;
            return scan.Result;
        }
        catch (Exception) { return new ShellLayout(); } // Window closed or UIA unavailable.
    }

    sealed class Scan
    {
        internal readonly ShellLayout Result = new ShellLayout();
        internal bool HomePanel, CenteredEdit, Thread, Limited;
        readonly Rect frame;
        readonly CacheRequest cache = new CacheRequest();
        readonly Stopwatch timer = Stopwatch.StartNew();
        int remaining = 80;
        bool sidebarFound;

        internal Scan(Rect bounds)
        {
            frame = bounds;
            cache.Add(AutomationElement.BoundingRectangleProperty);
            cache.Add(AutomationElement.ControlTypeProperty);
            cache.Add(AutomationElement.IsOffscreenProperty);
            cache.Add(AutomationElement.ClassNameProperty);
        }

        static bool HomeClass(string css)
        {
            return css.Contains(" [container-name:home-main-content] ") ||
                css.Contains(" home-composer-anchor ") || css.Contains(":home-composer-centered ");
        }

        // Chromium can flatten the home layout wrappers out of the control view.
        void CheckAncestors(AutomationElement el)
        {
            for (int i = 0; i < 12 && remaining-- > 0 && timer.ElapsedMilliseconds < 800; i++)
            {
                el = TreeWalker.RawViewWalker.GetParent(el, cache);
                if (el == null || el.Cached.ControlType == ControlType.Document) return;
                if (!el.Cached.IsOffscreen && HomeClass(" " + el.Cached.ClassName + " "))
                { HomePanel = true; return; }
            }
        }

        // Chromium nests its document under several full-window native panes.
        // Below the document stay in the shell, skipping lists and the sidebar.
        internal void Visit(AutomationElement parent, Rect area, int depth, int nativeDepth, bool footer = false)
        {
            if (depth >= 9 || nativeDepth > 8 || Limited) return;
            var walker = TreeWalker.ControlViewWalker;
            int footerSteps = 4;
            // The thread footer follows the messages. Look only at its last few children.
            for (var el = footer ? walker.GetLastChild(parent, cache) : walker.GetFirstChild(parent, cache);
                 el != null && (!footer || footerSteps-- > 0);
                 el = footer ? walker.GetPreviousSibling(el, cache) : walker.GetNextSibling(el, cache))
            {
                if (--remaining < 0 || timer.ElapsedMilliseconds > 800) { Limited = true; return; }
                var ui = el.Cached;
                var type = ui.ControlType;
                if (ui.IsOffscreen) continue;
                var r = ui.BoundingRectangle;
                if (r.IsEmpty || r.Width < 40 || r.Height < 10 || !r.IntersectsWith(frame)) continue;
                if (depth < 0)
                {
                    if (r.Width < frame.Width * .65 || r.Height < frame.Height * .60) continue;
                    if (type == ControlType.Document) { Visit(el, r, 0, 0); return; }
                    if (type == ControlType.Pane) Visit(el, r, -1, nativeDepth + 1);
                    if (Thread || Limited) return;
                    continue;
                }
                if (type != ControlType.Group && type != ControlType.Edit) continue;
                var css = " " + ui.ClassName + " ";
                if (css.Contains(" app-shell-left-panel "))
                {
                    double edge = (r.Right - frame.Left) / frame.Width;
                    if (edge > 0 && edge < .75) { Result.Sidebar = edge; sidebarFound = true; }
                    continue;
                }
                if (css.Contains(" shell-header-controls "))
                {
                    double top = (r.Bottom - frame.Top) / frame.Height;
                    double left = (r.Left - frame.Left) / frame.Width;
                    if (top > 0 && top < .4) Result.Top = top;
                    if (!sidebarFound && left >= 0 && left < .75) Result.Sidebar = left;
                    continue;
                }
                if (r.Width < frame.Width * .2) continue;
                if (type == ControlType.Edit)
                {
                    if (!css.Contains(" ProseMirror ")) continue;
                    var outer = area.Contains(r) && area.Height < frame.Height * .38 ? area : r;
                    double y = (outer.Top - frame.Top) / frame.Height;
                    if (y > Result.Top && y < .98) Result.Bottom = y;
                    if (Thread) return;
                    double center = (r.Left + r.Width / 2 - frame.Left) / frame.Width;
                    CenteredEdit |= y > .18 && y < .68 && Math.Abs(center - (1 + Result.Sidebar) / 2) < .14;
                    if (CenteredEdit && !HomePanel) CheckAncestors(el);
                    continue;
                }
                bool threadPanel = css.Contains(" thread-scroll-container ");
                Thread |= threadPanel;
                HomePanel |= HomeClass(css);
                Visit(el, r, depth + 1, 0, threadPanel);
                if (Limited || Thread) return;
            }
        }
    }
}
