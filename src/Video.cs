using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

class Video : IDisposable {
    string exe;
    public string Path;
    public double Duration;
    public static bool IsVideo(string path) {
        return path!=null && Regex.IsMatch(path,@"\.(mp4|mov|m4v|webm|mkv|avi|wmv|mpg|mpeg|ts|m2ts|flv|ogv|3gp|mts)$",RegexOptions.IgnoreCase);
    }
    public Video(string path){Path=System.IO.Path.GetFullPath(path);}
    static string Num(double n){return n.ToString("0.###",CultureInfo.InvariantCulture);}
    string Source(double start) {
        return "-nostdin -hide_banner -loglevel error -protocol_whitelist file,pipe -ss "+Num(start)+" -i \""+Path+"\" -map 0:v:0 -an -sn -dn ";
    }
    string Run(string arguments,Action<Stream> receive,CancellationToken cancel,bool probe) {
        cancel.ThrowIfCancellationRequested();
        using(var p=new Process()){
            p.StartInfo=new ProcessStartInfo(exe,arguments){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            var err=new StringBuilder();
            p.ErrorDataReceived+=(s,e)=>{if(e.Data!=null&&err.Length<24000)err.AppendLine(e.Data);};
            p.Start();p.BeginErrorReadLine();
            Action stop=()=>{try{if(!p.HasExited)p.Kill();}catch{}};
            using(cancel.Register(stop)){
                try{receive(p.StandardOutput.BaseStream);p.WaitForExit();}
                finally{stop();}
                cancel.ThrowIfCancellationRequested();
            }
            if(!probe && p.ExitCode!=0)throw new InvalidDataException("Не удалось прочитать видеодорожку. Проверьте формат и время начала.");
            return err.ToString();
        }
    }
    public void Prepare(CancellationToken cancel) {
        exe=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"Loopcut-"+Guid.NewGuid().ToString("N")+".exe");
        using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("video.gz"))
        using(var zip=new GZipStream(input,CompressionMode.Decompress))
        using(var output=new FileStream(exe,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            byte[] buf=new byte[131072];int count;
            while((count=zip.Read(buf,0,buf.Length))>0){cancel.ThrowIfCancellationRequested();output.Write(buf,0,count);}
        }
        var log=Run("-nostdin -hide_banner -protocol_whitelist file,pipe -i \""+Path+"\"",s=>s.CopyTo(Stream.Null),cancel,true);
        if(!log.Contains("Video:"))throw new InvalidDataException("В файле не найдена видеодорожка.");
        var match=Regex.Match(log,@"Duration:\s*(\d+):(\d+):([\d.]+)");
        if(match.Success)Duration=int.Parse(match.Groups[1].Value)*3600+int.Parse(match.Groups[2].Value)*60+double.Parse(match.Groups[3].Value,CultureInfo.InvariantCulture);
    }
    static string Token(Stream s){
        var b=new StringBuilder();
        for(int i=0;i<32;i++){
            int c=s.ReadByte();if(c<0)return null;
            if(c<=32){if(b.Length>0)return b.ToString();continue;}b.Append((char)c);
        }
        throw new InvalidDataException();
    }
    public Movie ConvertClip(double start,double duration,int fps,int maxSide,Action<int> report,CancellationToken cancel,bool single=false){
        var m=new Movie{Path=Path,Video=true,Loop=0};
        int count=single?1:Math.Max(1,(int)Math.Ceiling(duration*fps));
        int area=Math.Min(15500000,190000000/count);
        string scale="scale=w='max(1,trunc(iw*min(1,min("+maxSide+"/max(iw,ih),sqrt("+area+"/(iw*ih))))))':h=-1:flags=lanczos";
        string args=Source(start)+(single?"":"-t "+Num(duration)+" ")+"-vf \""+(single?"":"fps="+fps+":round=up,")+scale+"\" -frames:v "+count+" -c:v ppm -pix_fmt rgb24 -f image2pipe pipe:1";
        int last=-1;
        Run(args,stream=>{
            byte[] raw=null;
            while(Token(stream)=="P6"){
                cancel.ThrowIfCancellationRequested();
                int w=int.Parse(Token(stream)),h=int.Parse(Token(stream));
                if(Token(stream)!="255")throw new InvalidDataException();
                Movie.Check(w,h);
                if(raw==null){m.W=w;m.H=h;raw=new byte[w*h*3];}
                int i=m.Frames.Count;
                if(w!=m.W||h!=m.H||(long)(i+1)*w*h>200000000)throw new InvalidDataException("Сократите длительность или уменьшите размер при импорте.");
                for(int n=0;n<raw.Length;){
                    int len=stream.Read(raw,n,raw.Length-n);
                    if(len==0){cancel.ThrowIfCancellationRequested();throw new EndOfStreamException();}
                    n+=len;
                }
                int[] px=new int[w*h];
                for(int k=0,j=0;k<px.Length;k++,j+=3)
                    px[k]=unchecked((int)0xff000000)|(raw[j]<<16)|(raw[j+1]<<8)|raw[j+2];
                int delay=(int)Math.Round((i+1)*100.0/fps)-(int)Math.Round(i*100.0/fps);
                m.Frames.Add(new Frame{Pixels=px,Delay=delay});
                int pc=(i+1)*100/count;if(pc!=last){last=pc;report(pc);}
            }
        },cancel,false);
        if(m.Frames.Count==0)throw new InvalidDataException("В этом фрагменте нет кадров. Выберите более раннее начало.");
        return m;
    }
    public void Dispose(){try{if(exe!=null&&File.Exists(exe))File.Delete(exe);}catch(IOException){}}
}
partial class Main {
    Video pending;
    CancellationTokenSource seekCancel;
    System.Threading.Tasks.Task previewJob;
    bool entering;
    static double Number(string s){double n;return double.TryParse(s.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n)?n:-1;}
    void VideoControls(){
        B("VideoBack").Click+=(s,e)=>CloseVideo();
        B("VideoGo").Click+=(s,e)=>ImportClip();
        B("VideoLook").Click+=(s,e)=>SeekClip();
        var seek=Get<Slider>("Seek");
        seek.ValueChanged+=(s,e)=>{if(!entering)Box("ClipStart").Text=seek.Value.ToString("0.##");};
        seek.PreviewMouseLeftButtonUp+=(s,e)=>SeekClip();
        Box("ClipStart").LostKeyboardFocus+=(s,e)=>{
            double n=Number(Box("ClipStart").Text);
            if(n>=0){entering=true;seek.Value=n;entering=false;}
        };
    }
    async System.Threading.Tasks.Task OpenVideo(string path){
        pending=new Video(path);
        var v=pending;var token=cancellation.Token;
        try{
            await System.Threading.Tasks.Task.Run(()=>v.Prepare(token));
            token.ThrowIfCancellationRequested();
            entering=true;
            Get<Slider>("Seek").Maximum=v.Duration>0?Math.Max(0,v.Duration-.1):3600;
            Get<Slider>("Seek").Value=0;
            Box("ClipStart").Text="0";
            Box("ClipLength").Text=(v.Duration>0?Math.Min(10,v.Duration):10).ToString("0.###");
            Box("ClipFps").Text="15";Box("ClipSide").Text="960";
            T("VideoFile").Text=Path.GetFileName(path)+(v.Duration>0?"   ·   "+v.Duration.ToString("0.##")+" с":"");
            Visible("VideoPanel",true);entering=false;
            SeekClip();
        }catch{CloseVideo();throw;}
    }
    void CloseVideo(){
        var v=pending;pending=null;
        if(seekCancel!=null)seekCancel.Cancel();
        if(v!=null){
            if(previewJob!=null&&!previewJob.IsCompleted) previewJob.ContinueWith(t=>v.Dispose());
            else v.Dispose();
        }
        Visible("VideoPanel",false);Get<Image>("VideoImage").Source=null;
    }
    void SeekClip(){
        if(pending==null)return;
        if(seekCancel!=null)seekCancel.Cancel();
        seekCancel=new CancellationTokenSource();
        previewJob=Look(pending,seekCancel.Token);
    }
    async System.Threading.Tasks.Task Look(Video v,CancellationToken token){
        double start=Number(Box("ClipStart").Text);
        if(start<0||start>999999)return;
        try{
            var m=await System.Threading.Tasks.Task.Run(()=>v.ConvertClip(start,1,1,480,x=>{},token,true));
            if(!token.IsCancellationRequested&&pending==v)Get<Image>("VideoImage").Source=Art.Image(m.Frames[0].Pixels,m.W,m.H);
        }catch{if(!token.IsCancellationRequested)Get<Image>("VideoImage").Source=null;}
    }
    async void ImportClip(){
        if(busy||pending==null)return;
        var v=pending;
        double start=Number(Box("ClipStart").Text),duration=Number(Box("ClipLength").Text);
        int fps,side;
        if(start<0||start>999999||(v.Duration>0&&start>=v.Duration)||duration<=0||duration>120||
            !int.TryParse(Box("ClipFps").Text,out fps)||fps<1||fps>50||!int.TryParse(Box("ClipSide").Text,out side)||side<16||side>4096){
            Warn("Укажите начало внутри видео, длительность до 120 с, от 1 до 50 FPS и длинную сторону от 16 до 4096 пикселей.");return;
        }
        if(v.Duration>0)duration=Math.Min(duration,v.Duration-start);
        Begin("Импорт видео…",false);
        if(seekCancel!=null)seekCancel.Cancel();
        var token=cancellation.Token;
        IProgress<int> progress=new Progress<int>(p=>{if(busy)Get<ProgressBar>("Progress").Value=p;});
        try{
            if(previewJob!=null)await previewJob;
            var m=await System.Threading.Tasks.Task.Run(()=>v.ConvertClip(start,duration,fps,side,progress.Report,token));
            token.ThrowIfCancellationRequested();CloseVideo();SetMovie(m);
        }catch(OperationCanceledException){}catch(Exception ex){Warn(ex.GetBaseException().Message);}
        finally{End();}
    }
}
