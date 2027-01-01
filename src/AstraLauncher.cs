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
        public double volume=.86;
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

    // The layout probe is optional. A stalled provider never blocks playback or input.
    sealed class LayoutWatch {
        int busy;
        readonly object sync=new object();
        ShellLayout last;
        IntPtr window;
        long seen;
        internal void Poll(IntPtr target) {
            if(target==IntPtr.Zero || System.Threading.Interlocked.CompareExchange(ref busy,1,0)!=0)return;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate {
                try{
                    var view=ShellLayout.Probe(target);
                    lock(sync){last=view;window=target;seen=Stopwatch.GetTimestamp();}
                }finally{System.Threading.Interlocked.Exchange(ref busy,0);}
            });
        }
        internal ShellLayout Read(IntPtr target) {
            lock(sync){
                return window==target && Stopwatch.GetTimestamp()-seen<2*Stopwatch.Frequency?last:null;
            }
        }
    }
    static void Run()
    {
        var opt=Settings.Read();
        string videoFile=Path.Combine(Folder,"media","intro.mp4");
        string picture=Path.Combine(Folder,"media","portrait.png");
        bool customMovie=File.Exists(videoFile);
        bool still=!customMovie && File.Exists(picture);
        bool custom=still || customMovie;
        string path=customMovie ? videoFile : Path.Combine(Folder,"Codex.mp4");
        var app = new Application();
        var player = new MediaElement {
            LoadedBehavior=MediaState.Manual, UnloadedBehavior=MediaState.Close,
            Stretch=Stretch.Uniform, Volume=opt.volume, IsMuted=verify, ScrubbingEnabled=true
        };
        var panel=new AstraScene(Folder,player,opt.fade,custom,picture);
        var plate=panel.Plate;
        var hold=panel.Hold;
        var layoutWatch=new LayoutWatch();
        var layout=new ShellLayout();
        IntPtr revealed=IntPtr.Zero;
        double nextLayout=0,leaveAt=-1,nextFocus=0;
        bool passing=false;
        var win=new Window {
            Title="Codex · ASTRA",Width=800,Height=450,
            WindowStartupLocation=WindowStartupLocation.Manual,
            Background=Brushes.Transparent,WindowStyle=WindowStyle.None,AllowsTransparency=true,ResizeMode=ResizeMode.NoResize,
            ShowInTaskbar=false,Topmost=launch,ShowActivated=!verify,Opacity=0,Content=panel
        };
        var placement=new SplashPlacement(win,launch || liveTest,verify);
        var watch=new ReadyWatch();
        var clock=new Stopwatch();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
        double duration=0,furthest=0,nextProbe=0,nextFit=0,lastAdvance=0,tailAt=-1,endedAt=-1,fadeAt=-1;
        bool done=false,decoded=false,opened=false;
        int animatedFrames=0;
        bool probe=launch || liveTest;
        Action finish=delegate {
            if(done)return;
            done=true;timer.Stop();
            // Only pass our own foreground slot to the app. Don't pull the user
            // out of a different program if they have already switched away.
            if(launch)placement.Save();
            if(launch && watch.ReadyFor(placement.Target)){
                IntPtr handle=placement.Target;
                if(handle!=IntPtr.Zero && IsWindow(handle) &&
                  GetForegroundWindow()==new System.Windows.Interop.WindowInteropHelper(win).Handle)
                    SetForegroundWindow(handle);
            }
            win.Close();
        };
        Action observe=delegate {
            var len=player.NaturalDuration;
            if(len.HasTimeSpan && len.TimeSpan.TotalSeconds>0)duration=len.TimeSpan.TotalSeconds;
            double pos=player.Position.TotalSeconds;
            if(pos>furthest+.0001){furthest=pos;lastAdvance=clock.Elapsed.TotalSeconds;}
            if(player.HasVideo && (customMovie || player.HasAudio) && duration>0)decoded=true;
        };
        Action end=delegate {
            if(done || endedAt>=0)return;
            if(!still)observe();
            endedAt=clock.Elapsed.TotalSeconds;
            if(verify && (!decoded || furthest<duration-.16 || endedAt<duration-.25)){
                exitCode=7;finish();return;
            }
            if(plate==null){ if(verify)exitCode=8;finish();return; }
            if(tailAt<0)tailAt=endedAt;
            hold.Opacity=1;player.Visibility=Visibility.Hidden;
            player.Close();
        };
        // The film has no clickable controls. Keep shortcuts local to this window.
        win.PreviewMouseDown+=(sender,e)=>{if(!passing)e.Handled=true;};
        win.PreviewKeyDown+=(sender,e)=>{
            if(done || passing || !Skip(e.Key,Keyboard.Modifiers,e.IsRepeat))return;
            e.Handled=true;
            finish();
        };
        win.Closed+=delegate{done=true;timer.Stop();StartOnce();player.Close();};
        player.MediaOpened+=delegate{if(!done)observe();};
        player.MediaFailed+=delegate{if(!done && endedAt<0){if(verify)exitCode=3;finish();}};
        player.MediaEnded+=delegate{end();};
        timer.Tick+=delegate {
            if(done)return;
            double now=clock.Elapsed.TotalSeconds;
            if(now>=nextFit){
                nextFit=now+.045;
                if(!placement.Update(now)){if(verify)exitCode=12;finish();return;}
                // Electron can take focus as it opens under the film. Only reclaim
                // it from the covered client, never from a different application.
                if(launch && !passing && !win.IsActive && now>=nextFocus &&
                   placement.Target!=IntPtr.Zero && GetForegroundWindow()==placement.Target){
                    nextFocus=now+.35;
                    win.Activate();
                }
            }
            if(probe && now>=nextLayout && (tailAt>=0 || furthest>=10.4)){
                nextLayout=now+(passing?.44:.68);
                layoutWatch.Poll(placement.Target);
            }
            if(probe && !passing && now>=nextProbe){
                nextProbe=now+.41;watch.Poll(placement.Target);
            }
            if(endedAt<0 && still){
                furthest=Math.Min(duration,now);
                if(now>=duration)end();
            }else if(endedAt<0){
                observe();
                // Blend before the baked-in black fade, leaving the soundtrack untouched.
                if(plate!=null && duration>0 && furthest>=duration-.67){
                    if(tailAt<0)tailAt=now;
                    hold.Opacity=Math.Min(1,Math.Max(0,(furthest-(duration-.67))/.16));
                }
                if(duration>0 && (furthest>=duration ||
                    (furthest>=duration-.10 && now-lastAdvance>.135)))end();
                else if(now-lastAdvance>4.5 || now>124){if(verify)exitCode=7;finish();return;}
            }
            if(done)return;
            if(tailAt>=0 && plate!=null && !panel.Released){
                plate.Advance(now-tailAt);
                if(endedAt>=0)animatedFrames++;
            }
            double tail=tailAt<0?-1:now-tailAt;
            double waited=endedAt<0?-1:now-endedAt;
            if(endedAt>=0 && fadeAt<0) {
                bool ready=probe?watch.ReadyFor(placement.Target):(!simulateWait || waited>=(verify?3.0:5.0));
                if(exitCode==5){finish();return;}
                if(ready && tail>=.93){
                    fadeAt=now; revealed=placement.Target;
                    layout=layoutWatch.Read(revealed)??new ShellLayout();
                }
            }
            double release=fadeAt<0?-1:now-fadeAt;
            if(release>=0 && !passing && probe &&
                (revealed!=placement.Target || !watch.ReadyFor(revealed))) {
                fadeAt=-1;release=-1;
            }
            if(release>=AstraScene.OpenAt && !passing){
                if(!YieldInput(win,revealed)){ if(verify)exitCode=11;finish();return; }
                passing=true;
            }
            if(passing && launch && (placement.Target!=revealed || GetForegroundWindow()!=revealed)){
                finish();return;
            }
            panel.Draw(furthest,tail,release,waited,layout);
            if(release>=AstraScene.ClearAt){
                if(verify){
                    bool pass=decoded && tailAt>=0 && tailAt<endedAt-.12 && animatedFrames>=4 &&
                       passing && panel.Released && (custom || (panel.HasPortrait && panel.Docked));
                    if(liveTest)pass=pass && placement.LiveMatches>10 && revealed!=IntPtr.Zero;
                    if(simulateWait)pass=pass && fadeAt-endedAt>=2.99 && animatedFrames>=28;
                    else if(!liveTest)pass=pass && fadeAt-endedAt<1.75;
                    exitCode=pass?0:9;
                    finish();return;
                }
                // Keep the right-side artwork only while the real home view is positively
                // recognized. A resumed thread gets just a short, nonblocking afterglow.
                if(leaveAt<0) {
                    if(!layout.Home || !launch)leaveAt=fadeAt+1.49;
                    else {
                        var latest=layoutWatch.Read(revealed);
                        if(latest==null || !latest.Home || release>90)leaveAt=now;
                        else {layout=latest;timer.Interval=TimeSpan.FromMilliseconds(70);}
                    }
                }
                if(leaveAt>=0){
                    timer.Interval=TimeSpan.FromMilliseconds(16);
                    double u=Math.Min(1,Math.Max(0,(now-leaveAt)/(layout.Home?.27:.84)));
                    panel.Opacity=1-u*u*(3-2*u);
                    if(u>=1){finish();return;}
                }
            }
            // If UI Automation cannot expose a usable window, yield to the app anyway.
            if(!passing && waited>(verify?19:25)){if(verify)exitCode=10;finish();}
        };
        win.ContentRendered+=delegate {
            if(done || opened)return;
            opened=true;clock.Restart();
            placement.Update(0);
            panel.Draw(0,-1,-1,-1,layout);
            if(!verify)win.Opacity=1;
            // The animation and the real app run in parallel, including preparation time.
            StartOnce();
            if(exitCode==5){finish();return;}
            if(still){
                decoded=true; duration=opt.seconds; tailAt=0;
                hold.Opacity=1; player.Visibility=Visibility.Hidden;
            }else{
                player.Source=new Uri(path);player.Play();
            }
            timer.Start();
        };
        app.Run(win);
    }
    [STAThread]
    static int Main(string[] args) {
        AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
        if(args.Length>1)return 1;
        string mode=args.Length==0?"":args[0];
        if(mode=="--check"){
            if(!IsInstalled())return 5;
            foreach(string name in new[]{"Codex.mp4","AstraHold.png","AstraPortrait.png"})
                if(!File.Exists(Path.Combine(Folder,name)))return 2;
            return 0;
        }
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
