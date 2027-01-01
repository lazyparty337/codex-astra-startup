using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// The first frame is the exact undecorated pre-fade plate at 298/24s.
// Rotate only the segmented rim, not the inner ticks or the other glyphs.
internal sealed class AstraTail : FrameworkElement
{
    const double X=749, Y=503;
    readonly BitmapSource plate;
    readonly DrawingGroup orbit=new DrawingGroup(), reflected=new DrawingGroup();
    readonly Geometry rim;
    readonly Brush halo, spark;
    readonly Pen rail;
    double t;
    internal AstraTail(string path)
    {
        Width=1920; Height=1080; IsHitTestVisible=false;
        BitmapImage img=new BitmapImage();
        using(var fs=File.OpenRead(path)){
            img.BeginInit(); img.CacheOption=BitmapCacheOption.OnLoad;
            img.StreamSource=fs; img.EndInit(); img.Freeze();
        }
        plate=img;
        rim=new CombinedGeometry(GeometryCombineMode.Exclude,
             new EllipseGeometry(new Point(X,Y),117,117),
             new EllipseGeometry(new Point(X,Y),82,82));
        rim.Freeze();
        var h=new RadialGradientBrush();
        h.GradientStops.Add(new GradientStop(Color.FromArgb(0,42,255,165),0));
        h.GradientStops.Add(new GradientStop(Color.FromArgb(14,55,255,169),.33));
        h.GradientStops.Add(new GradientStop(Color.FromArgb(84,70,255,177),.5));
        h.GradientStops.Add(new GradientStop(Color.FromArgb(18,24,234,142),.70));
        h.GradientStops.Add(new GradientStop(Color.FromArgb(0,12,216,166),1));
        h.Freeze(); halo=h;
        var s=new RadialGradientBrush(Color.FromArgb(248,226,255,244),Color.FromArgb(0,97,255,205));
        s.Freeze(); spark=s;
        rail=new Pen(new SolidColorBrush(Color.FromArgb(53,111,243,184)),1.7);rail.Freeze();
        using(var g=orbit.Open()){
            Trail(g,X,Y,129,92,3.5,1);
            Trail(g,X,Y,138,26,1.8,.55);
        }
        orbit.Freeze();
        using(var g=reflected.Open()){
            Trail(g,960,540,505,39,1.9,.37);
            Trail(g,960,540,512,17,1.2,.42);
        }
        reflected.Freeze();
    }
    static Point P(double x,double y,double r,double a)
    {
        return new Point(x+r*Math.Cos(a*Math.PI/180),y+r*Math.Sin(a*Math.PI/180));
    }
    void Trail(DrawingContext g,double x,double y,double r,int length,double w,double alpha)
    {
        for(int i=length;i>0;i--){
            double u=1-(i-1.0)/length;
            var pen=new Pen(new SolidColorBrush(Color.FromArgb((byte)(218*alpha*u*u),136,255,211)),w*(.36+.64*u));
            g.DrawLine(pen,P(x,y,r,-i-.06),P(x,y,r,-i+1.1));
        }
        var head=P(x,y,r,0);
        g.PushOpacity(alpha);
        g.DrawEllipse(spark,null,head,10*w/3,10*w/3);
        g.DrawEllipse(Brushes.White,null,head,w*.85,w*.85);
        g.Pop();
    }
    internal void Advance(double seconds){
        t=Math.Max(0,seconds);
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        var rect=new Rect(0,0,1920,1080);
        dc.DrawImage(plate,rect);
        dc.PushClip(rim);
        dc.PushTransform(new RotateTransform(t*24,X,Y));
        dc.DrawImage(plate,rect);
        dc.Pop();dc.Pop();
        var intro=Math.Min(1,t/.48);
        double u=intro*intro*(3-2*intro);
        double pulse=.5-.5*Math.Cos(t*Math.PI*2/2.5);
        dc.PushOpacity(u);
        var o=new Point(X,Y);
        dc.PushOpacity(.32+.65*pulse);
        dc.DrawEllipse(halo,null,o,213,213);
        dc.Pop();
        dc.DrawEllipse(null,rail,o,129,129);
        dc.PushTransform(new RotateTransform(-82+144*t,X,Y));
        dc.DrawDrawing(orbit); dc.Pop();
        dc.PushTransform(new RotateTransform(142-72*t,960,540));
        dc.DrawDrawing(reflected);dc.Pop();
        dc.PushTransform(new RotateTransform(-38-72*t,960,540));
        dc.DrawDrawing(reflected);dc.Pop();
        // A restrained light traverses the two existing subtitle hairlines.
        double phase=(t/2.5)%1;
        double glow=Math.Sin(phase*Math.PI);
        dc.PushOpacity(glow*glow*.84);
        for(int side=-1;side<=1;side+=2)
            dc.DrawEllipse(spark,null,new Point(960+side*(137+161*phase),694),26,2.1);
        dc.Pop();dc.Pop();
    }
}
