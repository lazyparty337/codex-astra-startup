using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

// The default scene is drawn from curves, projected orbital paths and type.
// Time is absolute, so slower frames never lengthen the opening.
internal sealed class Orbit : FrameworkElement
{
    const double Tau = Math.PI * 2;
    readonly DrawingGroup sky = new DrawingGroup(), dial = new DrawingGroup();
    readonly DrawingGroup[] letters = new DrawingGroup[5];
    readonly Brush fog, glow, pearl;
    readonly Pen trace = Stroke(66,108,229,204,.85);
    readonly Pen main = Stroke(205,134,255,224,1.55);
    readonly Pen gold = Stroke(235,255,195,127,1.6);
    readonly Typeface mono = new Typeface("Consolas");
    readonly FormattedText sub;
    double time;
    internal bool WithPicture;

    static Brush Paint(byte a, byte r, byte g, byte b) {
        var c = new SolidColorBrush(Color.FromArgb(a,r,g,b)); c.Freeze(); return c;
    }
    static Pen Stroke(byte a,byte r,byte g,byte b,double w) {
        var p = new Pen(Paint(a,r,g,b),w); p.Freeze(); return p;
    }
    static Brush Halo(byte a,byte r,byte g,byte b) {
        var h = new RadialGradientBrush();
        h.GradientStops.Add(new GradientStop(Color.FromArgb(a,r,g,b),0));
        h.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(a*.37),r,g,b),.36));
        h.GradientStops.Add(new GradientStop(Color.FromArgb(0,r,g,b),1));
        h.Freeze(); return h;
    }
    static Point Polar(double radius,double a) {
        return new Point(radius*Math.Cos(a),radius*Math.Sin(a));
    }
    internal static double Ease(double u) {
        u=Math.Max(0,Math.Min(1,u)); return u*u*(3-2*u);
    }
    internal static void Star(DrawingContext g, double size, Brush fill) {
        var s=new StreamGeometry();
        using(var c=s.Open()){
            c.BeginFigure(new Point(0,-size),true,true);
            c.QuadraticBezierTo(new Point(.07*size,-.07*size),new Point(size*.81,0),true,true);
            c.QuadraticBezierTo(new Point(.07*size,.07*size),new Point(0,size),true,true);
            c.QuadraticBezierTo(new Point(-.07*size,.07*size),new Point(-size*.81,0),true,true);
            c.QuadraticBezierTo(new Point(-.07*size,-.07*size),new Point(0,-size),true,true);
        }
        s.Freeze();g.DrawGeometry(fill,null,s);
    }
    internal Orbit() {
        IsHitTestVisible=false; ClipToBounds=true;
        fog=Halo(155,7,105,104);glow=Halo(170,63,244,201);pearl=Halo(184,255,185,110);
        sub=new FormattedText("C O D E X",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
            mono,15,Paint(222,151,251,218),1.0);
        var random=new Random(7504);
        using(var g=sky.Open()){
            for(int i=0;i<1450;i++) {
                double x=random.NextDouble()*2200-1100, y=random.NextDouble()*1400-700;
                double size=.3+.85*Math.Pow(random.NextDouble(),5);
                g.DrawEllipse(Paint((byte)random.Next(24,165),166,230,226),null,new Point(x,y),size,size);
            }
        }
        sky.Freeze();
        using(var g=dial.Open()){
            for(int i=0;i<240;i++){
                double a=Tau*i/240;
                g.DrawLine(i%20==0?main:trace,Polar(i%20==0?193:i%5==0?200:204,a),Polar(207,a));
            }
            g.DrawEllipse(null,trace,new Point(),189,189);
            g.DrawEllipse(null,Stroke(30,128,251,232,.9),new Point(),221,221);
            for(int i=0;i<8;i++)g.DrawEllipse(main.Brush,null,Polar(221,i*Tau/8),1.75,1.75);
        }
        dial.Freeze();
        string[] paths={
            "M 2,65 L 31,1 60,65 M 14,43 L 48,43",
            "M 55,10 C 39,-4 6,-2 6,17 C 6,37 55,25 55,47 C 55,68 20,71 3,56",
            "M 0,4 H 62 M 31,4 V 65",
            "M 8,65 V 4 H 34 C 64,4 64,37 34,37 H 8 M 30,37 L 58,65", null
        };
        var typePen=Stroke(255,226,255,246,6.1);
        for(int i=0;i<5;i++) {
            var d=new DrawingGroup();
            using(var g=d.Open())g.DrawGeometry(null,typePen,Geometry.Parse(paths[i]??paths[0]));
            d.Freeze(); letters[i]=d;
        }
    }
    internal void Advance(double seconds) {time=seconds;InvalidateVisual();}
    // Elliptical paths are projected from tilted circular orbits. Hide the
    // rear arc behind the central disc and let the nearer points pass over it.
    void Satellite(DrawingContext g,int i,double t,bool front) {
        double a=t*(i==0?.88:i==1?-.65:.49)+i*2.267-.8;
        double tilt=i==0?-.42:i==1?.35:-1.2;
        double radius=i==0?338:i==1?300:264;
        double rise=(i==0?.64:i==1?.62:.83);
        double depth=Math.Sin(a);
        double z=.73+depth*.21;
        g.PushTransform(new RotateTransform(tilt*360/Tau));
        if(!front)g.DrawEllipse(null,trace,new Point(),radius,radius*rise);
        if(front==(depth>0)){
            Point q=new Point(radius*Math.Cos(a),radius*rise*depth);
            for(int j=0;j<20;j++) {
                double b=a+(i==1?1:-1)*j*.017;
                g.PushOpacity(.8*(1-j/20.0));
                g.DrawEllipse((i==1?gold:main).Brush,null,
                    new Point(radius*Math.Cos(b),radius*rise*Math.Sin(b)),1.1*z,1.1*z);
                g.Pop();
            }
            g.DrawEllipse(i==1?pearl:glow,null,q,26*z,26*z);
            g.DrawEllipse(i==1?gold.Brush:main.Brush,null,q,5*z,5*z);
            g.DrawEllipse(Brushes.White,null,q,2*z,2*z);
        }
        g.Pop();
    }
    protected override void OnRender(DrawingContext g) {
        double w=ActualWidth,h=ActualHeight,t=time;
        double k=Math.Min(w/800,h/575);
        if(k<=0)return;
        g.PushTransform(new TranslateTransform(w*(WithPicture?.30:.5),h*.50));
        if(WithPicture)k=Math.Min(k,w/1300);
        g.PushTransform(new ScaleTransform(k,k));
        g.DrawEllipse(fog,null,new Point(-50,0),645,450);
        g.PushTransform(new RotateTransform(t*.73));
        g.DrawDrawing(sky);g.Pop();
        double arrive=Ease(t/1.25);
        double charge=Ease(t/.86)*(1-Ease((t-1.01)/.83));
        g.PushOpacity(.075+.925*arrive);
        double r=.57+.43*arrive;
        g.PushTransform(new ScaleTransform(r,r));
        for(int i=0;i<3;i++)Satellite(g,i,t,false);
        g.DrawEllipse(Paint(188,4,17,25),null,new Point(),187,187);
        g.PushTransform(new RotateTransform(123*(1-arrive)+t*4));
        g.DrawDrawing(dial);g.Pop();
        for(int i=0;i<3;i++)Satellite(g,i,t,true);
        g.Pop();g.Pop();

        double settle=Ease((t-1.1)/.9);
        double sy=-89*settle;
        double pulse=.5+.5*Math.Sin(t*2.48);
        g.PushTransform(new TranslateTransform(0,sy));
        g.DrawEllipse(glow,null,new Point(),75+charge*245+pulse*14,61+charge*170);
        g.PushTransform(new RotateTransform(90*Ease(t/1.34)+4*Math.Sin(t*1.6)-90));
        Star(g,16+charge*51+settle*10+pulse*4,Brushes.White);
        g.Pop();g.Pop();

        for(int i=0;i<5;i++) {
            double a=Ease((t-1.19-i*.105)/.72);
            g.PushOpacity(a);
            g.PushTransform(new TranslateTransform((i-2)*(84+31*(1-a))-31, -25+28*(1-a)));
            g.DrawDrawing(letters[i]);g.Pop();g.Pop();
        }
        double bar=Ease((t-1.86)/.91);
        g.PushOpacity(bar);
        g.DrawText(sub,new Point(-sub.Width/2,74));
        for(int i=-1;i<=1;i+=2) {
            g.DrawLine(trace,new Point(i*56,82),new Point(i*(56+53*bar),82));
            g.DrawEllipse(gold.Brush,null,new Point(i*(56+53*bar),82),1.55,1.55);
        }
        g.Pop();
        g.Pop();g.Pop();
    }
}
