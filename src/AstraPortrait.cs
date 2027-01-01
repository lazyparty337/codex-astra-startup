using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Keyed to the 1920x1080 portrait from the existing film. All moving contours,
// including the two differently angled eyes, use that plate's pixel coordinates.
internal sealed class AstraPortrait
{
    readonly BitmapSource plate;
    readonly Rect full = new Rect(0,0,1920,1080);
    internal readonly DrawingGroup Drawing = new DrawingGroup();
    readonly DrawingBrush tone;
    readonly Brush focus,eyeLight,glint,neck;
    readonly BitmapSource leftEye,rightEye;
    static readonly Brush ink=Paint(28,26,31),paper=Paint(240,239,230);
    static readonly Brush line=Paint(44,42,46),catchlight=Paint(228,255,241);
    static readonly Pen lower=new Pen(line,1.35);
    static readonly Brush graphite=new SolidColorBrush(Color.FromArgb(138,35,34,38));
    static readonly Pen hairline=new Pen(graphite,.87);
    static readonly Pen lashEdge=new Pen(new SolidColorBrush(Color.FromArgb(109,34,29,33)),1.7);
    static readonly Brush gleam=new SolidColorBrush(Color.FromArgb(144,216,255,247));
    const double Tau=2*Math.PI;
    static Brush Paint(byte r,byte g,byte b) {
        var b1=new SolidColorBrush(Color.FromRgb(r,g,b));b1.Freeze();return b1;
    }
    static Brush Glow(Color a,Color b){
        var g=new RadialGradientBrush(a,b);g.Freeze();return g;
    }
    static double Ease(double t,double a,double b) {
        double u=Math.Max(0,Math.Min(1,(t-a)/(b-a)));
        return u*u*(3-2*u);
    }
    static double Window(double t,double a,double b,double c,double d) {
        return Ease(t,a,b)*(1-Ease(t,c,d));
    }
    static double Mix(double x,double y,double u){return x+(y-x)*u;}
    static Geometry Fixed(string data){
        var path=Geometry.Parse(data);path.Freeze();return path;
    }
    static readonly Geometry socket=Fixed(
      "M -3,-4 L 9,-3 Q 21,-20 35,-18 C 49,-16 78,-24 97,-16 L 119,6 122,11 "+
      "Q 105,36 83,33 Q 43,36 20,16 L 9,3 Z");

    internal AstraPortrait(BitmapSource img) {
        plate=img;
        // Match the printed halftone around the eyelids.
        var tile=new DrawingGroup();
        using(var g=tile.Open()){
            g.DrawRectangle(paper,null,new Rect(0,0,6.35,6.35));
            g.DrawEllipse(graphite,null,new Point(1.62,1.62),1.14,1.14);
            g.DrawEllipse(graphite,null,new Point(4.79,4.79),1.19,1.19);
        }
        tone=new DrawingBrush(tile) { TileMode=TileMode.Tile,
            ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,6.35,6.35) };
        tone.Freeze();
        // Retain the actual pupil, ink and specular details. Limit gaze travel to
        // a feathered patch inside each iris, leaving the outside contour fixed.
        leftEye=new CroppedBitmap(plate,new Int32Rect(798,456,62,51));
        rightEye=new CroppedBitmap(plate,new Int32Rect(964,449,62,51));
        leftEye.Freeze();rightEye.Freeze();
        var falloff=new RadialGradientBrush();
        falloff.GradientStops.Add(new GradientStop(Colors.Black,0));
        falloff.GradientStops.Add(new GradientStop(Colors.Black,.48));
        falloff.GradientStops.Add(new GradientStop(Colors.Transparent,1));
        falloff.Freeze();focus=falloff;
        var feather=new LinearGradientBrush {StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
        feather.GradientStops.Add(new GradientStop(Colors.Black,.58));
        feather.GradientStops.Add(new GradientStop(Colors.Transparent,.70));
        feather.Freeze();neck=feather;
        eyeLight=Glow(Color.FromArgb(164,46,255,192),Color.FromArgb(0,44,255,180));
        glint=Glow(Color.FromArgb(240,211,255,230),Color.FromArgb(0,121,255,223));
        using(var dc=Drawing.Open())dc.DrawImage(plate,full);
    }

    // A full blink travels much faster on the way down than on the way up.
    // The initial look up is intentionally slower and is visible even on a warm start.
    static double Closed(double t) {
        double phase=t%13.37;
        return 1-Ease(t,.555,.905)
          +Window(phase,2.79,2.898,2.947,3.128)
          +Window(phase,7.34,7.443,7.481,7.682)
          +Window(phase,10.955,11.055,11.109,11.322);
    }
    static Point P(double x,double y) {return new Point(x,y);}
    static void Curve(StreamGeometryContext path,double a,double b,double c,double d,double x,double y) {
        path.BezierTo(P(a,b),P(c,d),P(x,y),true,true);
    }
    void Eye(DrawingContext dc,bool right,double t,double gaze,double light) {
        var basis=right?new Matrix(-1,.212,0,1,1072,452):new Matrix(1,.12,0,1,751,465);
        double shut=Closed(t-(right?.009:0));
        double dy=1.95*(1-Ease(t,.69,1.04))+.54*Math.Sin(t*1.66);
        double x=(right?995:829)+gaze,y=(right?474:481)+dy;
        if(shut<.999){
            dc.PushOpacityMask(focus);
            dc.DrawImage(right?rightEye:leftEye,new Rect(x-31,y-25,62,51));
            dc.Pop();
            double sx=x+(right?-1:1)*3.45*Math.Sin(2*t-2);
            dc.PushOpacity((1-shut)*(.13+light*.75));
            dc.DrawEllipse(eyeLight,null,P(x,y+7),31,19);
            dc.DrawEllipse(glint,null,P(sx,y-3),5.6+4*light,4+3*light);
            dc.DrawEllipse(catchlight,null,P(sx,y-3),1.85,1.86);
            dc.DrawEllipse(gleam,null,P(sx+(right?9:-9),y+8),1.35,1);
            dc.Pop();
        }
        if(shut<.002)return;
        dc.PushTransform(new MatrixTransform(basis));
        dc.PushOpacity(Ease(shut,0,.195));
        double outer=Mix(-.6,10.4,shut), arch=Mix(-8.4,27.7,shut);
        double inner=Mix(9,12,shut);
        double low1=Mix(25,27.7,shut), low2=Mix(32,27.7,shut);
        // The upper lash pivots around the corners, covering the iris instead
        // of compressing it. The lower lash lifts slightly to meet it.
        var opening=new StreamGeometry();
        using(var g=opening.Open()){
            g.BeginFigure(P(21,outer),true,true);
            Curve(g,42,arch,96,arch,117,inner);
            Curve(g,96,low2,42,low1,21,outer);
        }
        // Occlude only the two lids; the exposed eye is always the source artwork.
        dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude,socket,opening));
        dc.DrawGeometry(tone,null,socket);
        dc.Pop();
        dc.DrawGeometry(null,lower,opening);
        var lashes=new StreamGeometry();
        using(var g=lashes.Open()){
            g.BeginFigure(P(-.4,outer-.55),true,true);
            Curve(g,12,outer+3,16,outer-6,24,outer-8);
            Curve(g,46,arch-6.3,101,arch-7.5,119.7,inner+1.1);
            Curve(g,96,arch+1,42,arch+1,23,outer+2.6);
            Curve(g,25,outer+6,29,outer+9,30,outer+12);
            Curve(g,21,outer+8,12,outer+2,0,outer-.55);
        }
        dc.DrawGeometry(ink,lashEdge,lashes);
        dc.Pop();dc.Pop();
    }

    // Two near locks have fixed roots. Their tips settle later than the head.
    // Coordinates are in the plate, so the outline stays registered on resize.
    static void Strand(DrawingContext dc,Point root,Point a,Point b,Point tip,double thickness) {
        var path=new StreamGeometry();
        using(var p=path.Open()){
            p.BeginFigure(root,true,true);
            Curve(p,a.X,a.Y,b.X,b.Y,tip.X,tip.Y);
            Curve(p,b.X+thickness*.55,b.Y-1,a.X+thickness,a.Y+2,root.X,root.Y);
        }
        dc.DrawGeometry(paper,hairline,path);
    }
    static void Locks(DrawingContext dc,double t) {
        double u=Math.Max(0,t-.54);
        double follow=12.5*Math.Sin(u*6.75)*Math.Exp(-u*2.35);
        double a=follow+4.9*Math.Sin(t*2.38-.83)+2.9*Math.Sin(t*1.42+.3);
        double b=.83*follow+4.2*Math.Sin(t*2.38-1.3)+3.1*Math.Sin(t*1.42-.4);
        Strand(dc,P(721,481),P(701,579),P(810+a,638),P(794+b,765),5.4);
        Strand(dc,P(727,533),P(745,601),P(830+.75*a,653),P(829+.94*b,706),3.6);
        Strand(dc,P(1109,482),P(1125,578),P(1005+b,656),P(1023+1.2*a,766),-5);
        Strand(dc,P(1102,533),P(1087,609),P(997+b,638),P(993+a,720),-3);
        // A fine fringe following the part above the bridge of the nose.
        Strand(dc,P(865,338),P(865,390),P(899+a*.26,427),P(921+b*.47,438),3.3);
        Strand(dc,P(969,356),P(973,399),P(944+b*.18,436),P(930+a*.31,465),-2.45);
    }
    internal void Advance(double t,double release) {
        if(t<0)return;
        // Damped head lift, then slow breathing. Keep the neckline and
        // mechanical foreground on their own layer with a soft seam.
        double nod=1-Ease(t,.475,1.23);
        double breath=Math.Sin((t-1.02)*Tau/3.86);
        double x=-3.25*nod+1.05*Math.Sin((t-.97)*Tau/5.52);
        double y=8.8*nod-1.94*breath-.53*Math.Sin(2.66*t-2.13);
        double angle=-1.22*nod+.34*Math.Sin((t-.97)*Tau/6.3);
        double gaze=-4.1*(1-Ease(t,.751,.93))-3.2*Window(t%9.85,3.8,3.94,4.84,5.02)
            +1.75*Window(t%9.85,6.23,6.35,6.91,7.11);
        double light=.21+.135*Math.Sin((t-.58)*Tau/2.5)+.67*Window(t,.64,.96,1.06,1.49);
        if(release>=0)light+=.27*Window(release,.493,.672,.736,.88);
        light=Math.Min(1,light);
        using(var dc=Drawing.Open()) {
            dc.DrawImage(plate,full);
            dc.PushOpacityMask(neck);
            var m=Matrix.Identity;
            m.RotateAt(angle,916,648);
            m.Translate(x,y);
            dc.PushTransform(new MatrixTransform(m));
            dc.DrawImage(plate,full);
            Eye(dc,false,t,gaze,light);
            Eye(dc,true,t,gaze,light);
            Locks(dc,t);
            dc.Pop();dc.Pop();
        }
    }
}
