// Build with build.ps1. The companion overlays the Codex frame only.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

internal static class AstraLauncher
{
    const string AppPath = @"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App";
    static readonly string Folder = AppDomain.CurrentDomain.BaseDirectory;
    static bool launch, attempted, verify, simulateWait, liveTest;
    const double IntroSeconds = 4.8;
    static int exitCode;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int SHParseDisplayName(string path, IntPtr context, out IntPtr id, uint attrs, out uint found);

    static bool IsInstalled()
    {
        IntPtr id;
        uint ignored;
        int result = SHParseDisplayName(AppPath, IntPtr.Zero, out id, 0, out ignored);
        if (id == IntPtr.Zero) return false;
        Marshal.FreeCoTaskMem(id);
        return result >= 0;
    }

    // Only one shell request, even if the user skips during opening or decoding fails.
    static void StartOnce()
    {
        if (!launch || attempted) return;
        attempted = true;
        try
        {
            if (!IsInstalled()) { exitCode = 5; return; }
            var start = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.Windows), "explorer.exe"), AppPath);
            start.UseShellExecute = false;
            using (Process.Start(start)) {}
        }
        catch { exitCode = 5; }
    }

    // The browser renderer may respond long after the Store process starts.
    // Probe it off the media dispatcher. Never queue overlapping UIA calls.
    sealed class ReadyWatch
    {
        int busy;
        readonly object sync=new object();
        IntPtr candidate;
        long first,seen;
        public void Poll(IntPtr target)
        {
            if(System.Threading.Interlocked.CompareExchange(ref busy,1,0)!=0)return;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate {
                try {
                    IntPtr next=CodexReady.FindReadyWindow(target);
                    lock(sync){
                        long now=Stopwatch.GetTimestamp();
                        if(next!=candidate || now-seen>Stopwatch.Frequency*2) first=now;
                        seen=now;candidate=next;
                    }
                } catch { lock(sync) candidate=IntPtr.Zero; }
                finally {System.Threading.Interlocked.Exchange(ref busy,0);}
            });
        }
        public bool ReadyFor(IntPtr target) {
            lock(sync){
                return target!=IntPtr.Zero && candidate==target && seen-first>=Stopwatch.Frequency/4
                  && Stopwatch.GetTimestamp()-seen<Stopwatch.Frequency*2;
            }
        }
    }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr Style(IntPtr hwnd,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] static extern IntPtr SetStyle(IntPtr hwnd,int index,IntPtr style);
    static bool YieldInput(Window w, IntPtr target) {
        // Only the launcher's own layered surface is modified. Nothing is attached to Electron.
        var mine=new System.Windows.Interop.WindowInteropHelper(w).Handle;
        const long layered=0x80000, pass=0x20|0x08000000|0x80;
        long before=Style(mine,-20).ToInt64();
        if((before&layered)==0)return false;
        SetStyle(mine,-20,new IntPtr(before|pass));
        if((Style(mine,-20).ToInt64()&pass)!=pass)return false;
        w.IsHitTestVisible=false;
        if(!verify && target!=IntPtr.Zero && GetForegroundWindow()==mine && IsWindow(target))
            SetForegroundWindow(target);
        return true;
    }

    sealed class Settings {
        public double volume=.8;
        public bool fade=false;
        public double seconds=IntroSeconds;
        public Settings() {}
        public static Settings Read() {
            try {
                string file=Path.Combine(Folder,"settings.json");
                if(new FileInfo(file).Length>8192)return new Settings();
                var opt=new System.Web.Script.Serialization.JavaScriptSerializer()
                    .Deserialize<Settings>(File.ReadAllText(file));
                if(opt!=null && opt.volume>=0 && opt.volume<=1 && opt.seconds>=3 && opt.seconds<=20)
                    return opt;
            }catch(Exception){}
            return new Settings();
        }
    }

    internal static bool Skip(Key key,ModifierKeys modifiers,bool repeat) {
        return !repeat && modifiers==ModifierKeys.None &&
            (key==Key.Space || key==Key.Return || key==Key.Escape);
    }

    static void Run() {
        var app=new Application();
        var opt=Settings.Read();
        string media=Path.Combine(Folder,"media");
        string movie=Path.Combine(media,"intro.mp4");
        var stage=new Stage(Path.Combine(media,"portrait.png"),opt.fade);
        var video=stage.Video;
        video.Volume=opt.volume;video.IsMuted=verify;
        var window=new Window {
            Title="Astra · Codex",Width=800,Height=500,
            WindowStartupLocation=WindowStartupLocation.Manual,
            Background=Brushes.Transparent,WindowStyle=WindowStyle.None,
            AllowsTransparency=true,ResizeMode=ResizeMode.NoResize,
            ShowInTaskbar=false,Topmost=launch,ShowActivated=!verify,Opacity=0,Content=stage
        };
        bool probe=launch||liveTest;
        var placement=new SplashPlacement(window,probe,verify);
        var watch=new ReadyWatch();
        var clock=new Stopwatch();
        var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(16)};
        bool done=false,started=false,passed=false;
        bool playing=File.Exists(movie);
        double introEnd=playing?-1:opt.seconds,releaseAt=-1,nextPoll=0,nextFit=0,nextFocus=0;
        double lastMove=0,maxPosition=0,videoStart=-1;
        int heldFrames=0, frames=0;
        IntPtr revealed=IntPtr.Zero;
        Action finish=delegate{
            if(done)return;
            done=true; timer.Stop();
            if(launch && placement.Target!=IntPtr.Zero){
                placement.Save();
                var mine=new System.Windows.Interop.WindowInteropHelper(window).Handle;
                if(GetForegroundWindow()==mine && IsWindow(placement.Target))
                    SetForegroundWindow(placement.Target);
            }
            window.Close();
        };
        Action stopMovie=delegate{
            if(!playing)return;
            playing=false;
            video.Opacity=0; video.Close();
            introEnd=clock.Elapsed.TotalSeconds+.52;
        };
        video.MediaFailed+=delegate{
            if(playing && !done){if(verify)exitCode=7;stopMovie();}
        };
        video.MediaEnded+=delegate{if(!done)stopMovie();};
        window.PreviewMouseDown+=(s,e)=>{if(!passed)e.Handled=true;};
        window.PreviewKeyDown+=(s,e)=>{
            if(!passed && Skip(e.Key,Keyboard.Modifiers,e.IsRepeat)){e.Handled=true;finish();}
        };
        window.Closed+=delegate{done=true;timer.Stop();video.Close();StartOnce();};
        timer.Tick+=delegate{
            if(done)return;
            double now=clock.Elapsed.TotalSeconds;
            if(now>=nextFit){
                nextFit=now+.05;
                if(!placement.Update(now)){if(verify)exitCode=12;finish();return;}
                if(launch && !passed && !window.IsActive && now>=nextFocus &&
                    placement.Target!=IntPtr.Zero && GetForegroundWindow()==placement.Target){
                    nextFocus=now+.45;
                    window.Activate();
                }
            }
            if(probe && !passed && now>=nextPoll){
                nextPoll=now+.42;
                watch.Poll(placement.Target);
            }
            if(playing) {
                var duration=video.NaturalDuration;
                double p=video.Position.TotalSeconds;
                if(p>maxPosition+.001){maxPosition=p;lastMove=now;}
                if(video.HasVideo && p>.001 && duration.HasTimeSpan){
                    if(videoStart<0)videoStart=now;
                    double len=duration.TimeSpan.TotalSeconds;
                    video.Opacity=Orbit.Ease((now-videoStart)/.16)*Orbit.Ease((len-p)/.46);
                    if(p>=len || (len-p<.1 && now-lastMove>.19))stopMovie();
                }
                if(playing && (now-lastMove>4 || now>124)){
                    if(verify)exitCode=7;
                    stopMovie();
                }
            }
            double waited=playing?-1:now-introEnd;
            if(waited>=0 && releaseAt<0) {
                bool ready=probe?watch.ReadyFor(placement.Target):(!simulateWait || waited>=3);
                if(ready){releaseAt=now;revealed=placement.Target;}
                else heldFrames++;
                // Give control back if the system cannot expose a usable app window.
                if(waited>(verify?19:25)){if(verify)exitCode=10;finish();return;}
            }
            double release=releaseAt<0?-1:now-releaseAt;
            if(release>=0 && !passed){
                if(!YieldInput(window,revealed)){if(verify)exitCode=11;finish();return;}
                passed=true;
            }
            if(passed && launch && (placement.Target!=revealed || GetForegroundWindow()!=revealed)){
                finish();return;
            }
            stage.Draw(now,waited,release);
            frames++;
            if(release>=Stage.End) {
                if(verify && exitCode!=7){
                    bool ok=frames>=8 && passed;
                    if(liveTest)ok=ok && placement.LiveMatches>3 && revealed!=IntPtr.Zero;
                    if(simulateWait)ok=ok && heldFrames>8 && releaseAt-introEnd>=2.99;
                    if(File.Exists(movie))ok=ok && videoStart>=0;
                    exitCode=ok?0:9;
                }
                finish();
            }
        };
        window.ContentRendered+=delegate{
            if(started || done)return;
            started=true;clock.Restart();placement.Update(0);
            stage.Draw(0,-1,-1);
            if(!verify)window.Opacity=1;
            StartOnce();
            if(exitCode==5){finish();return;}
            if(playing){
                try{video.Source=new Uri(movie);video.Play();}
                catch{if(verify)exitCode=7;stopMovie();}
            }
            timer.Start();
        };
        app.Run(window);
    }

    [STAThread]
    static int Main(string[] args) {
        AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
        if(args.Length>1)return 1;
        string mode=args.Length==0?"":args[0];
        if(mode=="--check")return IsInstalled()?0:5;
        launch=mode=="";
        simulateWait=mode=="--verify-wait" || mode=="--preview-wait";
        liveTest=mode=="--verify-live";
        verify=mode=="--verify" || liveTest || mode=="--verify-wait";
        if(!launch && !verify && mode!="--preview" && mode!="--preview-wait")return 1;
        if(verify)exitCode=4;
        bool first;
        using(var single=new System.Threading.Mutex(false,launch?@"Local\AstraOpenLauncher":null,out first)){
            if(launch && !first)return 0;
            try {Run();}
            catch(Exception){if(!launch)return 3;}
            StartOnce();
            if(exitCode==5)MessageBox.Show("请从开始菜单打开官方客户端，并检查是否已安装商店版 Codex。","Astra");
            return exitCode;
        }
    }
}
