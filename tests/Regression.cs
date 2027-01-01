using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

class Regression {
    static void Require(bool ok,string test) {
        if(!ok)throw new Exception(test);
    }
    static byte[] Render(AstraScene stage,int w,int h,double t,double release) {
        stage.Measure(new Size(w,h));
        stage.Arrange(new Rect(0,0,w,h));
        stage.UpdateLayout();
        stage.Plate.Advance(t);
        stage.Draw(13.0,t,release,t-.67,new ShellLayout());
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
                var video=new MediaElement {Visibility=Visibility.Hidden,LoadedBehavior=MediaState.Manual,IsMuted=true};
                var panel=new AstraScene(AppDomain.CurrentDomain.BaseDirectory,video,fade);
                Require(panel.HasPortrait && panel.Plate!=null,"two plates");
                panel.Hold.Opacity=1;
                var a=Render(panel,w,h,4,-1);
                var b=Render(panel,w,h,8,-1);
                int left=0,right=0;
                for(int i=0;i<a.Length;i+=4){
                    if(Math.Abs(a[i+1]-b[i+1])<=2)continue;
                    int x=i/4%w;
                    if(x<w*.45)left++;
                    if(x>w*.60)right++;
                }
                Require(left>30 && right>500 && panel.Docked,"moving mark and portrait");
                Require(Visible(b)>w*h*.96,"unbroken cover");
                Require(Visible(Render(panel,w,h,9,AstraScene.ClearAt))<w*h*.01 && panel.Released,"revealed");
            }
        }
        Console.WriteLine("PASS: skip keys, modifiers, moving wordmark and character, 3 sizes, both transitions");
    }
}
