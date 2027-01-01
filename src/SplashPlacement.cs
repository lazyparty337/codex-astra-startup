using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

// Positions and cached bounds use physical screen pixels.
// Changes apply only to our splash HWND. Never move or resize the user's app.
internal sealed class SplashPlacement
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Frame {
        public int L,T,R,B;
        public int Width {get{return R-L;}}
        public int Height {get{return B-T;}}
        public bool Valid {get{return Width>=100 && Height>=80;}}
        public override string ToString(){return String.Format("{0},{1} {2}x{3}",L,T,Width,Height);}
        public bool Matches(Frame other) {
            return L==other.L && T==other.T && R==other.R && B==other.B;
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    struct MonitorInfo { public int Size; public Frame Screen, Work; public int Flags; }
    [StructLayout(LayoutKind.Sequential)]
    struct Pair { public int X,Y; }

    [DllImport("user32.dll")] static extern bool GetMonitorInfoW(IntPtr m, ref MonitorInfo info);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Pair point,int flags);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr w);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w,out Frame rect);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int cx,int cy,uint flags);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr w,int key,out Frame rect,int cb);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr w,int key,ref int value,int cb);

    // Only our own cache. Never open the client's database or logs.
    static readonly string Cache = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "window.txt");
    static Frame Initial(out bool maximized) {
        maximized=false;
        var f=new Frame();
        try {
            var file=new FileInfo(Cache);
            if(file.Exists && file.Length<160 && (file.Attributes & FileAttributes.ReparsePoint)==0) {
                var v=File.ReadAllText(Cache).Split(',');
                if(v.Length==5) {
                    f=new Frame{L=int.Parse(v[0]), T=int.Parse(v[1]), R=int.Parse(v[2]), B=int.Parse(v[3])};
                    maximized=v[4]=="1";
                }
            }
        }catch(Exception){ }
        bool usable=f.Valid && f.Width<=32000 && f.Height<=32000 &&
            Math.Abs((long)f.L)<100000 && Math.Abs((long)f.T)<100000;
        if(!usable)maximized=false;
        var p=usable?new Pair{X=f.L+f.Width/2,Y=f.T+f.Height/2}:new Pair();
        var info=new MonitorInfo{Size=Marshal.SizeOf(typeof(MonitorInfo))};
        if(!GetMonitorInfoW(MonitorFromPoint(p,2),ref info))return new Frame{L=80,T=80,R=1040,B=620};
        var work=info.Work;
        if(maximized)return work;
        int w=usable?Math.Min(f.Width,work.Width):(int)(work.Width*.70);
        int h=usable?Math.Min(f.Height,work.Height):(int)(work.Height*.76);
        int x=usable?Math.Min(Math.Max(f.L,work.L),work.R-w):work.L+(work.Width-w)/2;
        int y=usable?Math.Min(Math.Max(f.T,work.T),work.B-h):work.T+(work.Height-h)/2;
        return new Frame{L=x,T=y,R=x+w,B=y+h};
    }
    internal void Save() {
        Frame f;
        if(!Bounds(target,out f))return;
        string temp=Cache+"."+Guid.NewGuid().ToString("N");
        try {
            File.WriteAllText(temp,String.Join(",",f.L,f.T,f.R,f.B,IsZoomed(target)?1:0));
            if(File.Exists(Cache)) {
                if((File.GetAttributes(Cache)&FileAttributes.ReparsePoint)==0)
                    File.Replace(temp,Cache,null);
            }else File.Move(temp,Cache);
        }catch(Exception){ }
        finally {try{File.Delete(temp);}catch{}}
    }
    internal static bool Bounds(IntPtr hwnd,out Frame f) {
        f=new Frame();
        if(hwnd==IntPtr.Zero || IsIconic(hwnd) || !IsWindowVisible(hwnd))return false;
        // Extended frame bounds exclude the invisible resize border and shadow.
        if(DwmGetWindowAttribute(hwnd,9,out f,16)==0 && f.Valid)return true;
        return GetWindowRect(hwnd,out f) && f.Valid;
    }
    readonly Window overlay;
    readonly Frame initial;
    readonly bool follow,verify,initialZoom;
    IntPtr target, hwnd, lastForeground;
    double nextLookup=-1, lostAt=-1;
    int corners;
    internal IntPtr Target {get { return target; }}
    internal int LiveMatches {get;private set;}
    internal SplashPlacement(Window window,bool followApp,bool testing) {
        overlay=window;follow=followApp;verify=testing;
        if(follow)target=CodexReady.FindFrameWindow();
        Frame f;
        if(!Bounds(target,out f)){
            f=Initial(out initialZoom);
        }else initialZoom=IsZoomed(target);
        initial=f;
        overlay.SourceInitialized+=delegate{
            hwnd=new WindowInteropHelper(overlay).Handle;
            Fit(initial,initialZoom);
        };
    }
    bool Fit(Frame wanted,bool maximized) {
        int preference=maximized?1:2; // square when maximized, rounded otherwise
        if(preference!=corners){
            DwmSetWindowAttribute(hwnd,33,ref preference,4);
            var scene=overlay.Content as AstraScene;
            if(scene!=null)scene.Corners(maximized);
            corners=preference;
        }
        Frame actual;
        if(!GetWindowRect(hwnd,out actual) || !actual.Matches(wanted)){
            const uint NoZOrder=4,NoActivate=16,NoOwnerZOrder=512;
            if(!SetWindowPos(hwnd,IntPtr.Zero,wanted.L,wanted.T,wanted.Width,wanted.Height,
                 NoZOrder|NoActivate|NoOwnerZOrder))return false;
        }
        return GetWindowRect(hwnd,out actual) && actual.Matches(wanted);
    }
    // Yield immediately on minimize. Allow a brief interval for Electron to
    // replace its main window without leaving a floating overlay after close.
    internal bool Update(double seconds) {
        if(hwnd==IntPtr.Zero)return true;
        if(!follow){Fit(initial,initialZoom);return true;}
        if(target!=IntPtr.Zero && IsIconic(target))return false;
        IntPtr fg=GetForegroundWindow();
        if(seconds>=nextLookup || lastForeground!=fg){
            lastForeground=fg;
            nextLookup=seconds+(target==IntPtr.Zero ? .08 : .40);
            var found=CodexReady.FindFrameWindow();
            if(found!=IntPtr.Zero)target=found;
        }
        if(!verify){
            bool active=fg==hwnd || (target!=IntPtr.Zero && fg==target);
            if(overlay.Topmost!=active)overlay.Topmost=active;
        }
        Frame live;
        if(!Bounds(target,out live)){
            if(target!=IntPtr.Zero){
                lostAt=seconds;
                target=IntPtr.Zero;
                nextLookup=seconds;
            }
            if(lostAt>=0)return seconds-lostAt<1.5;
            Fit(initial,initialZoom);
            return true;
        }
        lostAt=-1;
        if(Fit(live,IsZoomed(target)))LiveMatches++;
        return true;
    }
}
