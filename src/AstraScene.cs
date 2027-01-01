using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

// One physical surface from first frame through live desktop handoff.
// The included plates are registered to frames 64 and 298. See THIRD_PARTY.md.
internal sealed class AstraScene : Grid
{
    readonly Grid field = new Grid(), center = new Grid(), cinema = new Grid();
    readonly Grid stage = new Grid {Width=1920, Height=1080, ClipToBounds=true};
    readonly Canvas track = new Canvas {ClipToBounds=true};
    readonly MatrixTransform pose = new MatrixTransform();
    readonly Grid portrait = new Grid { IsHitTestVisible=false, Opacity=0 };
    readonly Rectangle face = new Rectangle();
    readonly SolidColorBrush backing = new SolidColorBrush(Color.FromRgb(6,12,16));
    readonly TextBlock hint;
    readonly Rectangle bloom = new Rectangle {IsHitTestVisible=false,Opacity=0};
    readonly RadialGradientBrush revealMask = new RadialGradientBrush {MappingMode=BrushMappingMode.Absolute};
    readonly RadialGradientBrush ray = new RadialGradientBrush {MappingMode=BrushMappingMode.Absolute};
    readonly double[] band={-1.95,-.48,-.097,0,.095,.38,1.8};
    internal const double OpenAt=.20, ClearAt=1.13;
    readonly LinearGradientBrush featherX=Ramp(false,0,.2,.8,1);
    readonly LinearGradientBrush featherY=Ramp(true,0,.16,.84,1);
    readonly LinearGradientBrush faceY=Ramp(true,0,.11,.32,.48,.7,.98,1);
    readonly DrawingBrush image=new DrawingBrush {ViewboxUnits=BrushMappingMode.Absolute};
    readonly AstraPortrait actor;
    readonly bool fadeOnly, custom;
    double oldRatio,oldHeading=-1,oldInput=-1,oldEdge=-1;
    bool square;
    public readonly AstraTail Plate;
    public readonly Viewbox Hold;
    public readonly bool HasPortrait;
    public bool Released {get;private set;}
    public bool Docked {get;private set;}

    static LinearGradientBrush Ramp(bool vertical,params double[] stops) {
        var b=new LinearGradientBrush {StartPoint=new Point(), EndPoint=vertical?new Point(0,1):new Point(1,0)};
        foreach(var s in stops)b.GradientStops.Add(new GradientStop(Colors.Black,s));
        return b;
    }
    static void Alpha(GradientBrush g,int n,double a) {
        var c=Color.FromArgb((byte)Math.Round(255*Math.Min(1,Math.Max(0,a))),0,0,0);
        if(g.GradientStops[n].Color!=c)g.GradientStops[n].Color=c;
    }
    static double Step(double t,double start,double end) {
        double x=Math.Max(0,Math.Min(1,(t-start)/(end-start)));
        return x*x*x*(10+x*(-15+6*x));
    }
    static double Lerp(double a,double b,double u) {return a+(b-a)*u;}
    static BitmapImage Load(string path) {
        var bitmap=new BitmapImage();
        using(var stream=File.OpenRead(path)){
            bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
            bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();
        }
        return bitmap;
    }
    internal AstraScene(string folder, MediaElement video, bool fadeOnly=false, bool custom=false, string picture=null) {
        this.fadeOnly=fadeOnly;
        this.custom=custom;
        ClipToBounds=true;
        SizeChanged+=delegate{Corners(square);};
        center.Background=backing;
        revealMask.GradientStops.Add(new GradientStop(Colors.Transparent,0));
        revealMask.GradientStops.Add(new GradientStop(Colors.Black,1));
        foreach(var c in new []{Color.FromArgb(0,24,246,170),Color.FromArgb(31,57,253,184),
          Color.FromArgb(99,124,255,227),Color.FromArgb(228,226,255,247),
          Color.FromArgb(108,91,253,216),Color.FromArgb(37,56,231,183),Color.FromArgb(0,44,219,177)})
            ray.GradientStops.Add(new GradientStop(c,0));
        bloom.Fill=ray;
        field.Children.Add(center);
        Children.Add(field);

        stage.Children.Add(video);
        try{Plate=new AstraTail(System.IO.Path.Combine(folder,"AstraHold.png"));}catch{}
        Hold=new Viewbox {Child=Plate, Stretch=Stretch.Uniform, Opacity=0, IsHitTestVisible=false};
        stage.Children.Add(Hold);
        var mount=new Grid {Width=1920,Height=1080,RenderTransform=pose};
        mount.Children.Add(stage);
        track.Children.Add(mount);cinema.Children.Add(track);Children.Add(cinema);
        // Only animate inside the right-hand portrait. Its registration and both
        // of its masks stay fixed while the actual workspace is revealed.
        try {
            if(!custom){
                actor=new AstraPortrait(Load(System.IO.Path.Combine(folder,"AstraPortrait.png")));
                image.Drawing=actor.Drawing;
                image.Stretch=Stretch.Fill; HasPortrait=true;
            }else if(!String.IsNullOrEmpty(picture) && File.Exists(picture)){
                var art=new ImageBrush(Load(picture)) { Stretch=Stretch.UniformToFill };
                art.Viewport=new Rect(.405,0,.595,1);
                face.Fill=art;
                HasPortrait=true;
            }
        }catch{}
        var silhouette=Ramp(false,0,.37,.485,.61,.73,.86,1);
        Alpha(silhouette,0,0); Alpha(silhouette,1,0); Alpha(silhouette,2,.085);
        Alpha(silhouette,3,.76); Alpha(silhouette,5,.95);Alpha(silhouette,6,.5);
        silhouette.Freeze();
        if(!custom)face.Fill=image;
        face.OpacityMask=silhouette;
        portrait.OpacityMask=faceY;
        portrait.Children.Add(face);Children.Add(portrait);Children.Add(bloom);
        hint=new TextBlock {Text="正在等待 Codex 就绪     ·     按空格、回车或 Esc 跳过",FontSize=13,
          Foreground=new SolidColorBrush(Color.FromRgb(176,218,205)),
          VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center,
          Margin=new Thickness(0,0,0,32),Opacity=0};
        Children.Add(hint);
    }
    internal void Corners(bool maximized) {
        square=maximized;
        Clip=square?null:new RectangleGeometry(new Rect(RenderSize),8,8);
    }
    void LayoutFace(double ratio, ShellLayout shell) {
        if(oldRatio!=ratio){
            // The midpoint of the eyes in frame 64 is (906,477).
            double h=Math.Min(.75,Math.Min(1/1.64,1.085/ratio));
            double w=h*ratio*1080/1920;
            image.Viewbox=new Rect(906-.737*w*1920,477-.419*h*1080,w*1920,h*1080);
            oldRatio=ratio;
        }
        double edge=Math.Max(.04, Math.Min(.5,shell.Sidebar));
        double heading=Math.Max(.045,Math.Min(.21,shell.Top));
        double input=Math.Max(.51,Math.Min(.90,shell.Bottom));
        if(edge==oldEdge && heading==oldHeading && input==oldInput)return;
        oldEdge=edge;oldHeading=heading;oldInput=input;
        faceY.GradientStops[1].Offset=heading;
        faceY.GradientStops[2].Offset=heading+.16;
    }
    // Start on the segmented O already in the film. Both axes are measured in
    // DIPs so the advancing rim remains circular in a resized, high-DPI window.
    void Open(double elapsed,Point origin,double initial,double w,double h) {
        if(elapsed<OpenAt) {
            field.OpacityMask=null; bloom.Opacity=0;return;
        }
        if(elapsed>=ClearAt){
            if(!Released){
                Released=true;
                field.Visibility=cinema.Visibility=hint.Visibility=bloom.Visibility=Visibility.Collapsed;
            }
            return;
        }
        double t=(elapsed-OpenAt)/(ClearAt-OpenAt);
        if(fadeOnly){
            field.Opacity=1-Step(t,0,1);
            return;
        }
        double farX=Math.Max(origin.X,w-origin.X),farY=Math.Max(origin.Y,h-origin.Y);
        double soft=Math.Max(8,.048*Math.Min(w,h));
        double extent=Math.Sqrt(farX*farX+farY*farY)+soft*3;
        double phase=t*t*(2.55-1.55*t);
        double radius=Lerp(initial,extent-soft,phase);
        ray.Center=ray.GradientOrigin=revealMask.Center=revealMask.GradientOrigin=origin;
        ray.RadiusX=ray.RadiusY=revealMask.RadiusX=revealMask.RadiusY=extent;
        // The aperture is cut only in the backing. The original portrait
        // is already on its final layer and stays registered throughout.
        double front=Step(t,.01,.17);
        Alpha(revealMask,0,1-front);
        revealMask.GradientStops[0].Offset=Math.Max(0,(radius-soft)/extent);
        revealMask.GradientStops[1].Offset=Math.Min(1,(radius+soft)/extent);
        field.OpacityMask=revealMask;
        for(int i=0;i<band.Length;i++)
            ray.GradientStops[i].Offset=Math.Max(0,Math.Min(1,(radius+band[i]*soft)/extent));
        bloom.Opacity=Step(t,0,.09)*(1-Step(t,.76,1));
    }
    // t is the plate clock, release is time since the app and soundtrack were BOTH ready.
    internal void Draw(double position, double t,double release,double waited,ShellLayout shell) {
        double w=ActualWidth,h=ActualHeight;
        if(w<=0 || h<=0)return;
        double ratio=w/h;
        LayoutFace(ratio,shell);
        double dock=HasPortrait?Step(t,.045,.895):0;
        double fade=Step(release,.035,.39);
        if(dock>=.999)Docked=true;
        double cover=Math.Max(w/1920,h/1080);
        double safe=Math.Min(w/1330,h/910);
        // "GPT" and "6.3" sit at opposite edges. Pull back for that beat, then follow
        // the circular transition back to a full-height frame with the original aspect.
        double title=custom?1:Step(position,8.32,8.91)*(1-Step(position,10.30,10.72));
        double scale=Lerp(Math.Min(cover,safe),Math.Min(w/1920,h/1080),title);
        double fit=Lerp(scale,Math.Min(w*.635/1920,h*.69/1080),dock);
        double cx=w*Lerp(.5,.267,dock),cy=h*Lerp(.5,.492,dock);
        double x=cx-960*fit,y=cy-540*fit;
        pose.Matrix=new Matrix(fit,0,0,fit,x,y);
        double gapX=Math.Max(0,w-1920*scale),gapY=Math.Max(0,h-1080*scale);
        // Match the black stock of the title card. Sampling the player twice can
        // leave an echo of an earlier frame above and below the type.
        var stock=Color.FromRgb(6,(byte)(12-5*title),(byte)(16-8*title));
        if(stock!=backing.Color)backing.Color=stock;
        // Faded edges are on the outer mount, never the title itself.
        var mount=(Grid)track.Children[0];
        double sx=Math.Max(dock,Step(gapX/w,0,.06)),sy=Math.Max(dock,Step(gapY/h,0,.06));
        if(sx>0 || sy>0) {
            if(mount.OpacityMask==null)mount.OpacityMask=featherX;
            if(stage.OpacityMask==null)stage.OpacityMask=featherY;
            Alpha(featherX,0,1-sx);Alpha(featherX,3,1-sx);
            Alpha(featherY,0,1-sy);Alpha(featherY,3,1-sy);
        }else if(mount.OpacityMask!=null){mount.OpacityMask=null;stage.OpacityMask=null;}
        cinema.Opacity=1-fade;
        hint.Opacity=.83*Step(waited,6,6.55)*(1-fade);
        Open(release,new Point(cx-211*fit,cy-37*fit),117*fit,w,h);
        if(!HasPortrait)return;
        if(dock>.08 && actor!=null)actor.Advance(t,release);
        double mid=Step(release,.52,ClearAt);
        double boundary=Step(release,.21,.82);
        double shade=Step(release,0,.56);
        faceY.GradientStops[3].Offset=Lerp(.48,Math.Min(.48,oldInput-.05),boundary);
        faceY.GradientStops[4].Offset=Lerp(.74,Math.Max(.48,oldInput-.038),boundary);
        faceY.GradientStops[5].Offset=Lerp(.99,oldInput,boundary);
        Alpha(faceY,0,.32*(1-boundary));Alpha(faceY,1,.73*(1-boundary));
        Alpha(faceY,4,.64*(1-boundary));Alpha(faceY,5,0);Alpha(faceY,6,0);
        double strength=.69+.018*Math.Sin(t*2.5);
        double settled=shell.Home?.246:.135;
        portrait.Opacity=Step(dock,.09,1)*Lerp(Lerp(strength,.361,shade),settled,mid);
    }
}
