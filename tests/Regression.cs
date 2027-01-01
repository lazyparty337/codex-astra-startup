using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

class Regression {
    static void Require(bool ok,string test) {
        if(!ok)throw new Exception(test);
    }
    static byte[] Render(Stage stage,int w,int h,double t,double release) {
        stage.Measure(new Size(w,h));
        stage.Arrange(new Rect(0,0,w,h));
        stage.UpdateLayout();
        stage.Draw(t,-1,release);
        var image=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        image.Render(stage);
        var pixels=new byte[w*h*4];
        image.CopyPixels(pixels,w*4,0);
        return pixels;
    }
    static int Visible(byte[] p){
        int count=0;
        for(int i=3;i<p.Length;i+=4)if(p[i]>128)count++;
        return count;
    }
    [STAThread] static void Main(){
        foreach(Key k in Enum.GetValues(typeof(Key))){
            bool intended=k==Key.Space||k==Key.Escape||k==Key.Return;
            Require(AstraLauncher.Skip(k,ModifierKeys.None,false)==intended,"keys");
            Require(!AstraLauncher.Skip(k,ModifierKeys.Control,false),"modifier");
            Require(!AstraLauncher.Skip(k,ModifierKeys.None,true),"key repeat");
        }
        foreach(int w in new[]{380,680,960}){
            const int h=460;
            foreach(bool fade in new[]{false,true}){
                var panel=new Stage(null,fade);
                var a=Render(panel,w,h,4,-1);
                var b=Render(panel,w,h,8,-1);
                int changes=0;
                for(int i=0;i<a.Length;i++)if(Math.Abs(a[i]-b[i])>4)changes++;
                Require(changes>500,"waiting motion");
                Require(Visible(b)>w*h*.96,"unbroken cover");
                Require(Visible(Render(panel,w,h,9,Stage.End))<w*h*.01,"revealed");
            }
        }
        Console.WriteLine("PASS: skip keys, modifiers, waiting motion, 3 sizes, both transitions");
    }
}
