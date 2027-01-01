using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

// The mask opens in the launcher. The surface underneath is the real app.
internal sealed class Stage : Grid
{
    internal const double End = .94;
    internal readonly MediaElement Video;
    readonly Grid cover=new Grid();
    readonly Orbit orbit=new Orbit();
    readonly RadialGradientBrush hole=new RadialGradientBrush {MappingMode=BrushMappingMode.Absolute};
    readonly RadialGradientBrush wave=new RadialGradientBrush {MappingMode=BrushMappingMode.Absolute};
    readonly Rectangle rim=new Rectangle{Opacity=0,IsHitTestVisible=false};
    readonly TextBlock waiting;
    readonly double[] stops={-2,-.45,-.05,0,.1,.65,2.1};
    readonly bool fade;
    bool square;

    internal Stage(string picture,bool fade) {
        this.fade=fade;
        ClipToBounds=true;
        SizeChanged+=delegate{Corners(square);};
        Children.Add(cover);
        cover.Background=new SolidColorBrush(Color.FromRgb(4,11,19));
        cover.Children.Add(orbit);
        if(!String.IsNullOrEmpty(picture) && File.Exists(picture)) {
            try {
                var bitmap=new BitmapImage();
                using(var file=File.OpenRead(picture)){
                    bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
                    bitmap.DecodePixelWidth=1440;bitmap.StreamSource=file;bitmap.EndInit();
                }
                bitmap.Freeze();
                var soft=new LinearGradientBrush();
                soft.StartPoint=new Point(0,0);soft.EndPoint=new Point(1,0);
                soft.GradientStops.Add(new GradientStop(Colors.Transparent,.46));
                soft.GradientStops.Add(new GradientStop(Colors.Black,.74));
                var panel=new Grid {OpacityMask=soft,Opacity=.81};
                panel.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(.44,GridUnitType.Star)});
                panel.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(.56,GridUnitType.Star)});
                var art=new Image{Source=bitmap,Stretch=Stretch.UniformToFill,ClipToBounds=true};
                Grid.SetColumn(art,1); panel.Children.Add(art);
                cover.Children.Add(panel);
                orbit.WithPicture=true;
            }catch(Exception){ /* A bad optional picture must never block startup. */ }
        }
        Video=new MediaElement {LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Close,
            Stretch=Stretch.Uniform,Opacity=0,IsHitTestVisible=false};
        cover.Children.Add(Video);
        waiting=new TextBlock {Text="正在等待工作区    ·    空格 / 回车 / Esc 跳过",
            VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center,
            Foreground=new SolidColorBrush(Color.FromRgb(193,223,217)),
            Margin=new Thickness(0,0,0,20),FontSize=13,Opacity=0};
        cover.Children.Add(waiting);
        hole.GradientStops.Add(new GradientStop(Colors.Transparent,0));
        hole.GradientStops.Add(new GradientStop(Colors.Black,1));
        foreach(var a in new byte[]{0,35,129,229,104,27,0})
            wave.GradientStops.Add(new GradientStop(Color.FromArgb(a,139,255,228),0));
        rim.Fill=wave;
        Children.Add(rim);
    }
    internal void Corners(bool maximized) {
        square=maximized;
        Clip=square ? null : new RectangleGeometry(new Rect(RenderSize),8,8);
    }
    internal void Draw(double t,double wait,double release) {
        orbit.Advance(t);
        waiting.Opacity=.82*Orbit.Ease((wait-2)/.45);
        if(release<0)return;
        double u=Math.Min(1,release/End);
        if(fade){cover.Opacity=1-Orbit.Ease(u);return;}
        double w=ActualWidth,h=ActualHeight;
        if(w<1 || h<1)return;
        double k=Math.Min(w/(orbit.WithPicture?1300:800),h/575);
        Point center=new Point(w*(orbit.WithPicture?.30:.5),h*.50-k*89);
        double dx=Math.Max(center.X,w-center.X),dy=Math.Max(center.Y,h-center.Y);
        double soft=Math.Max(9,k*23);
        double radius=Math.Sqrt(dx*dx+dy*dy)+3*soft;
        double front=(radius-soft)*u*u*(2.45-1.45*u);
        wave.Center=wave.GradientOrigin=hole.Center=hole.GradientOrigin=center;
        wave.RadiusX=wave.RadiusY=hole.RadiusX=hole.RadiusY=radius;
        hole.GradientStops[0].Offset=Math.Max(0,(front-soft)/radius);
        hole.GradientStops[1].Offset=Math.Min(1,(front+soft)/radius);
        cover.OpacityMask=hole;
        for(int i=0;i<stops.Length;i++)
            wave.GradientStops[i].Offset=Math.Min(1,Math.Max(0,(front+stops[i]*soft)/radius));
        rim.Opacity=Orbit.Ease(u*8)*Orbit.Ease((1-u)*6);
    }
}
