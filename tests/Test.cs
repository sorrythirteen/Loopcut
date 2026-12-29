using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
class Test {
    static void Snap(Main a,string name,int w,int h) {
        var g=(Grid)a.Win.Content;
        a.Win.Width=w;a.Win.Height=h;
        g.Measure(new Size(w,h));g.Arrange(new Rect(0,0,w,h));g.UpdateLayout();
        var img=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        img.Render(g);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));
        using(var f=File.Create(name+".png"))png.Save(f);
    }
    static void Run() {
        var t=CancellationToken.None;
        foreach(string name in new[]{"alpha","noise","demo"}){
            var m=Movie.Load(name+".gif",t);
            Console.WriteLine(name+" "+m.W+"x"+m.H+" "+m.Frames.Count);
            var e=new Edit(m);
            Writer.Save(Path.GetFullPath(name+"-out.gif"),m,e,-1,x=>{},t);
            var reload=Movie.Load(name+"-out.gif",t);
            if(reload.Frames.Count!=m.Frames.Count)throw new Exception();
            e.X=4;e.Y=5;e.W=44;e.H=30;e.Rotate(m,true);e.Mirror(m,false);e.Speed=2;
            if(m.Frames.Count>1){e.Start=1;e.End=5;e.Reverse=true;}
            Writer.Save(Path.GetFullPath(name+"-crop.gif"),m,e,-1,x=>{},t);
            e.Scale=2;e.Filter=2;
            Writer.Save(Path.GetFullPath(name+"-big.gif"),m,e,-1,x=>{},t);
            Writer.Save(Path.GetFullPath(name+".png"),m,e,0,x=>{},t);
        }
        var bg=new Movie{W=5,H=5};
        var bgpx=new int[25];
        for(int i=0;i<25;i++)bgpx[i]=(i==12||i<5||i>=20||i%5==0||i%5==4)?-1:unchecked((int)0xff000000);
        bg.Frames.Add(new Frame{Pixels=bgpx,Delay=10});
        var keyEdit=new Edit(bg){Key=-1,Keyed=true,Edges=true};
        var cut=keyEdit.Render(bg,0,false,true);
        if(cut[12]!=-1||cut[0]!=0||cut[6]!=bgpx[6])throw new Exception("edge key");
        var app=new Application();
        var a=new Main();
        Snap(a,"home",1100,720);
        System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
        a.Get<Button>("Example").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var df=new System.Windows.Threading.DispatcherFrame();
        int ticks=0;
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
        timer.Tick+=(s,e)=>{if(a.Index>0||ticks++>150)df.Continue=false;};
        timer.Start();
        System.Windows.Threading.Dispatcher.PushFrame(df);
        timer.Stop();
        if(a.M==null || a.Index==0)throw new Exception("Demo failed");
        a.Pause();Snap(a,"editor",1100,720);
        foreach(string id in new[]{"Crop","Square","Fast","Reverse","Gray"})a.Get<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        a.E.Start=6;a.E.End=32;a.Index=18;a.Refresh(true);
        Snap(a,"crop",890,570);
        if(a.E.Filter!=1||a.E.Speed!=1.5||!a.E.Reverse||a.E.W!=360)throw new Exception("controls failed");
        a.Get<Button>("Undo").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(a.E.Filter!=0)throw new Exception("undo");
        a.Get<Button>("Redo").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(a.E.Filter!=1)throw new Exception("redo");
        foreach(string id in new[]{"Reset","TabMotion","Fps20","Ping"})a.Get<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Snap(a,"motion",1080,730);
        foreach(string id in new[]{"TabExport","Discord"})a.Get<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Snap(a,"banner",1080,730);
        if(!a.E.Ping||!a.E.Banner||a.E.OutW!=600||a.E.OutH!=240||a.E.Fps!=20)throw new Exception("banner controls");
        a.E.End=5;a.E.Fps=0;
        Writer.Save(Path.GetFullPath("banner.gif"),a.M,a.E,-1,x=>{},t);
        a.E=new Edit(a.M);
        a.E.Fps=15;
        Writer.Save(Path.GetFullPath("rate.gif"),a.M,a.E,-1,x=>{},t);
        a.E.Fps=0;a.E.End=3;a.E.Ping=true;
        Writer.Save(Path.GetFullPath("ping.gif"),a.M,a.E,-1,x=>{},t);
        a.E.Reverse=true;
        Writer.Save(Path.GetFullPath("backping.gif"),a.M,a.E,-1,x=>{},t);
        a.E.Ping=false;a.E.Reverse=false;a.Preview.Crop=false;a.Index=0;a.E.Tolerance=0;
        a.PickColor(1,1);
        Writer.Save(Path.GetFullPath("key.gif"),a.M,a.E,-1,x=>{},t);
        a.E.Colors=32;
        Writer.Save(Path.GetFullPath("reduced.gif"),a.M,a.E,-1,x=>{},t);
        a.Get<FrameworkElement>("VideoPanel").Visibility=Visibility.Visible;
        a.Get<Image>("VideoImage").Source=Art.Image(a.M.Frames[0].Pixels,a.M.W,a.M.H);
        a.Get<TextBlock>("VideoFile").Text="Пример.mp4  ·  15,0 с";
        Snap(a,"video",1080,730);
        if(File.Exists("heavy.test")){
            var heavy=new Movie{W=600,H=240,Loop=0,Video=true};
            var random=new Random(76);
            for(int i=0;i<110;i++){
                var pixels=new int[600*240];
                for(int j=0;j<pixels.Length;j++)pixels[j]=unchecked((int)0xff000000)|random.Next(256)*65793;
                heavy.Frames.Add(new Frame{Delay=5,Pixels=pixels});
            }
            var ed=new Edit(heavy){Banner=true};
            var summary=Writer.Save(Path.GetFullPath("heavy.gif"),heavy,ed,-1,x=>{if(x<0)Console.WriteLine("pass "+x);},t);
            Console.WriteLine(summary);
            if(new FileInfo("heavy.gif").Length>Writer.MaxBanner)throw new Exception("too big");
        }
        foreach(string ext in new[]{"mp4","webm","mkv","avi","mov","wmv"}){
            string path="ролик."+ext;
            if(!File.Exists(path))continue;
            using(var v=new Video(path)){
                v.Prepare(t);
                var preview=v.ConvertClip(.2,1,1,480,x=>{},t,true);
                var movie=v.ConvertClip(.2,1,12,240,x=>{},t);
                Console.WriteLine(ext+" "+v.Duration+"s "+movie.W+"x"+movie.H+" frames "+movie.Frames.Count);
                if(movie.W!=240||movie.Frames.Count!=12||preview.Frames.Count!=1)throw new Exception(ext);
                Writer.Save(Path.GetFullPath(ext+".gif"),movie,new Edit(movie),-1,x=>{},t);
            }
        }
        if(File.Exists("ролик.mp4")){
            var b=new Main();
            b.Load("ролик.mp4");
            WaitUntil(()=>b.Get<Image>("VideoImage").Source!=null);
            Snap(b,"import",1024,700);
            b.Get<TextBox>("ClipStart").Text="0,25";
            b.Get<TextBox>("ClipLength").Text="1";
            b.Get<TextBox>("ClipFps").Text="10";
            b.Get<Button>("VideoGo").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            WaitUntil(()=>b.M!=null);
            b.Pause();
            if(b.M.Frames.Count!=10)throw new Exception("import UI");
            Snap(b,"imported",1024,700);
        }
        Console.WriteLine("OK");
    }
    static void WaitUntil(Func<bool> done) {
        var frame=new System.Windows.Threading.DispatcherFrame();
        int n=0;
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
        timer.Tick+=(s,e)=>{if(done()||++n>500)frame.Continue=false;};
        timer.Start();
        System.Windows.Threading.Dispatcher.PushFrame(frame);
        timer.Stop();
        if(!done())throw new Exception("timeout");
    }
    [STAThread] public static int Main() {
        try{Run();return 0;}catch(Exception ex){Console.WriteLine(ex.ToString());return 1;}
    }
}
