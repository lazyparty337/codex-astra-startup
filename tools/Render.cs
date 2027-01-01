using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Maintainer-only asset generator. No screen capture, app activation or network.
class Render {
    static void Png(RenderTargetBitmap b,Stream output) {
        var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(b));e.Save(output);
    }
    static void Icon(string name) {
        var v=new DrawingVisual();
        using(var g=v.RenderOpen()){
            g.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(4,19,27)),null,new Rect(0,0,256,256),56,56);
            g.PushTransform(new TranslateTransform(128,128));
            var mint=new SolidColorBrush(Color.FromRgb(116,250,210));
            g.DrawEllipse(null,new Pen(mint,29),new Point(),82,82);
            var cut=new Pen(new SolidColorBrush(Color.FromRgb(4,19,27)),9);
            for(int i=0;i<6;i++){
                g.PushTransform(new RotateTransform(i*60));
                g.DrawLine(cut,new Point(62,0),new Point(103,0));
                g.Pop();
            }
            g.DrawEllipse(null,new Pen(Brushes.White,5),new Point(),55,55);
            g.Pop();
        }
        var b=new RenderTargetBitmap(256,256,96,96,PixelFormats.Pbgra32);b.Render(v);
        using(var s=new MemoryStream())using(var writer=new BinaryWriter(File.Create(name))) {
            Png(b,s);
            writer.Write(new byte[]{0,0,1,0,1,0,0,0,0,0,1,0,32,0});
            writer.Write((int)s.Length);writer.Write(22);writer.Write(s.ToArray());
        }
    }
    [STAThread] static void Main(string[] args) {
        if(args.Length!=1)throw new ArgumentException("Pass the repository root.");
        Icon(Path.Combine(args[0],"src","Astra.ico"));
        var target=Directory.CreateDirectory(Path.Combine(args[0],"build","tail"));
        const int w=960,h=540;
        var movie=new MediaElement { Visibility=Visibility.Hidden,LoadedBehavior=MediaState.Manual,IsMuted=true };
        var stage=new AstraScene(AppDomain.CurrentDomain.BaseDirectory,movie);
        stage.Hold.Opacity=1;
        stage.Measure(new Size(w,h));stage.Arrange(new Rect(0,0,w,h));stage.Corners(true);
        var b=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        var layout=new ShellLayout();
        for(int i=0;i<50;i++){
            double t=i/12.0;
            stage.Plate.Advance(t);
            stage.Draw(Math.Min(13,12.33+t),t,-1,t-.67,layout);
            stage.UpdateLayout();
            b.Clear();b.Render(stage);
            using(var f=File.Create(Path.Combine(target.FullName,i.ToString("000")+".png")))Png(b,f);
        }
    }
}
