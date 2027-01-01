using System;
using System.IO;
using System.Windows;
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
            g.PushTransform(new RotateTransform(-32));
            g.DrawEllipse(null,new Pen(mint,10),new Point(),110,51);
            g.DrawEllipse(new SolidColorBrush(Color.FromRgb(255,193,128)),null,new Point(108,0),15,15);
            g.Pop(); Orbit.Star(g,94,Brushes.White);g.Pop();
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
        var target=Directory.CreateDirectory(Path.Combine(args[0],"build","frames"));
        const int w=784,h=438;
        var stage=new Stage(null,false){Width=w,Height=h};
        stage.Measure(new Size(w,h));stage.Arrange(new Rect(0,0,w,h));stage.Corners(true);
        var b=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        for(int i=0;i<72;i++){
            stage.Draw(i/15.0,-1,-1);stage.UpdateLayout();
            b.Clear();b.Render(stage);
            using(var f=File.Create(Path.Combine(target.FullName,i.ToString("000")+".png")))Png(b,f);
        }
    }
}
