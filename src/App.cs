using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

class Program {
    [STAThread] public static void Main(string[] args) {
        try {
            var a=new Application();
            var main=new Main();
            if(args.Length>0) main.Win.Loaded+=(s,e)=>main.Load(args[0]);
            a.Run(main.Win);
        } catch(Exception ex) {MessageBox.Show(ex.GetBaseException().Message,"Loopcut",MessageBoxButton.OK,MessageBoxImage.Error);}
    }
}
partial class Main {
    public Window Win;
    public Movie M;
    public Edit E;
    public int Index;
    public Stage Preview;
    public Timeline Film;
    Stack<Edit> back=new Stack<Edit>(),forward=new Stack<Edit>();
    bool busy,updating,playing,dirty,speedDrag;
    CancellationTokenSource cancellation;
    DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Render);
    Stopwatch watch=new Stopwatch();
    long deadline;
    int cycles;
    Slider speed;
    public T Get<T>(string id) where T:FrameworkElement {return (T)Win.FindName(id);}
    Button B(string id){return Get<Button>(id);}
    TextBlock T(string id){return Get<TextBlock>(id);}
    TextBox Box(string id){return Get<TextBox>(id);}
    void Visible(string id,bool v){Get<FrameworkElement>(id).Visibility=v?Visibility.Visible:Visibility.Collapsed;}
    void Click(string id,Action a){B(id).Click+=(s,e)=>{if(!busy&&pending==null)a();};}
    void Change(string id,Action a){Click(id,()=>{Remember();a();Refresh(true);});}
    void Highlight(string id,bool state) {
        var b=B(id);
        if(state){b.Background=Art.Color("#344631");b.Foreground=Art.Green;b.BorderBrush=Art.Color("#63804C");}
        else {b.ClearValue(Control.BackgroundProperty);b.ClearValue(Control.ForegroundProperty);b.ClearValue(Control.BorderBrushProperty);}
    }
    static Stream Resource(string name){return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
    public Main() {
        using(var s=Resource("Main.xaml"))Win=(Window)XamlReader.Load(s);
        Win.Width=Math.Min(Win.Width,SystemParameters.WorkArea.Width-18);
        Win.Height=Math.Min(Win.Height,SystemParameters.WorkArea.Height-20);
        Win.MinWidth=Math.Min(Win.MinWidth,SystemParameters.WorkArea.Width-18);
        Win.MinHeight=Math.Min(Win.MinHeight,SystemParameters.WorkArea.Height-20);
        Win.SourceInitialized+=(s,e)=>{try{int val=1;DwmSetWindowAttribute(new WindowInteropHelper(Win).Handle,20,ref val,4);}catch{}};
        Preview=new Stage(this);Film=new Timeline(this);
        Get<Grid>("Surface").Children.Add(Preview);Get<Grid>("Film").Children.Add(Film);
        foreach(string name in new[]{"Open","OpenMore","Save","Help","Undo","Redo","ZoomOut","ZoomIn","Prev","Play","Next","MarkIn","MarkOut","Crop","Uncrop","TurnL","TurnR","FlipH","FlipV","Lock","Reverse","Loop","Png","Pick","Ping"}) {
            var b=B(name);Icon(name,b.Tag.ToString(),b.Content as string);
        }
        Tools();Click("Open",Choose);Click("OpenMore",Choose);Click("Example",()=>Load(null));Click("Help",Help);
        Click("Save",()=>Save(false));Click("Png",()=>Save(true));
        B("Cancel").Click+=(s,e)=>{if(cancellation!=null)cancellation.Cancel();};
        Click("Undo",()=>Restore(back,forward));Click("Redo",()=>Restore(forward,back));
        Click("Reset",()=>{Remember();Pause();E=new Edit(M);Index=0;Picking=false;Preview.Crop=false;Preview.Fit();Refresh(true);});
        Click("ZoomOut",()=>ZoomBy(.8));Click("ZoomIn",()=>ZoomBy(1.25));Click("ZoomFit",()=>{Preview.Fit();Refresh(false);Preview.InvalidateVisual();});
        Click("Prev",()=>Step(-1));Click("Next",()=>Step(1));Click("Play",Toggle);
        Change("MarkIn",()=>{E.Start=Index;E.End=Math.Max(E.End,Index);Pause();});
        Change("MarkOut",()=>{E.End=Index;E.Start=Math.Min(E.Start,Index);Pause();});
        Change("All",()=>{E.Start=0;E.End=M.Frames.Count-1;});
        Click("Crop",ToggleCrop);
        Change("Uncrop",()=>{E.Full(M);Preview.Fit();});
        Change("Free",()=>E.Full(M));
        Change("Square",()=>Ratio(1,1));Change("Wide",()=>Ratio(16,9));Change("Tall",()=>Ratio(9,16));Change("Classic",()=>Ratio(4,3));
        Change("TurnL",()=>{E.Rotate(M,false);if(E.Banner)Ratio(5,2);});Change("TurnR",()=>{E.Rotate(M,true);if(E.Banner)Ratio(5,2);});
        Change("FlipH",()=>E.Mirror(M,false));Change("FlipV",()=>E.Mirror(M,true));
        Change("Original",()=>E.Scale=1);
        Change("Quarter",()=>E.Scale=.25);Change("Half",()=>E.Scale=.5);Change("FullSize",()=>E.Scale=1);Change("Double",()=>E.Scale=2);
        Change("Slow",()=>E.Speed=.5);Change("Normal",()=>E.Speed=1);Change("Fast",()=>E.Speed=1.5);Change("Twice",()=>E.Speed=2);
        Change("Reverse",()=>{E.Reverse=!E.Reverse;Index=E.Reverse?E.End:E.Start;cycles=0;});
        Change("Loop",()=>{E.Loop=E.Loop==0?-1:0;cycles=0;});
        Change("Clean",()=>E.Filter=0);Change("Gray",()=>E.Filter=1);Change("Sepia",()=>E.Filter=2);Change("Invert",()=>E.Filter=3);
        foreach(var name in new[]{"OutW","OutH","CropW","CropH"}) {
            var box=Box(name);
            box.GotKeyboardFocus+=(s,e)=>box.SelectAll();
            box.LostKeyboardFocus+=(s,e)=>ApplyBox(box);
            box.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Enter || e.Key==Key.Escape){
                    if(e.Key==Key.Escape)Refresh(false);
                    Keyboard.ClearFocus();e.Handled=true;
                }
            };
        }
        speed=Get<Slider>("Speed");
        speed.PreviewMouseLeftButtonDown+=(s,e)=>{Remember();speedDrag=true;};
        speed.PreviewMouseLeftButtonUp+=(s,e)=>speedDrag=false;
        speed.LostMouseCapture+=(s,e)=>speedDrag=false;
        speed.ValueChanged+=(s,e)=>{
            if(updating||M==null||busy)return;
            if(!speedDrag)Remember();
            E.Speed=Math.Round(speed.Value,1);Refresh(false);

        };
        timer.Interval=TimeSpan.FromMilliseconds(10);timer.Tick+=Tick;
        Win.PreviewMouseDown+=(s,e)=>{
            if(Keyboard.FocusedElement is TextBox && !((TextBox)Keyboard.FocusedElement).IsMouseOver)Keyboard.ClearFocus();
        };
        Win.PreviewKeyDown+=Keys;
        Win.PreviewDragOver+=(s,e)=>{
            bool ok=!busy && pending==null && e.Data.GetDataPresent(DataFormats.FileDrop);
            Visible("Drop",ok);e.Effects=ok?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;
        };
        Win.PreviewDragLeave+=(s,e)=>Visible("Drop",false);
        Win.PreviewDrop+=(s,e)=>{
            Visible("Drop",false);e.Handled=true;
            if(busy||pending!=null||!e.Data.GetDataPresent(DataFormats.FileDrop))return;
            string[] paths=(string[])e.Data.GetData(DataFormats.FileDrop);
            if(paths.Length>0)Load(paths[0]);
        };
        Win.Closing+=(s,e)=>{
            if(busy){e.Cancel=true;if(cancellation!=null)cancellation.Cancel();return;}
            if(!Confirm())e.Cancel=true;else if(pending!=null)CloseVideo();
        };
    }
    void ToggleCrop() {
        Pause();Picking=false;Preview.Crop=!Preview.Crop;Preview.Fit();Refresh(true);
    }
    void ApplyBox(TextBox b) {
        if(updating||busy||E==null)return;
        int n;
        if(!int.TryParse(b.Text,out n)||n<1||n>16384){Refresh(false);return;}
        var old=E.Copy();
        switch(b.Name){
            case "OutW":if(n==E.OutW)return;E.Scale=(double)n/E.W;break;
            case "OutH":if(n==E.OutH)return;E.Scale=(double)n/E.H;break;
            case "CropW":if(n==E.W)return;E.W=Math.Min(n,E.Width(M));E.X=Math.Min(E.X,E.Width(M)-E.W);break;
            case "CropH":if(n==E.H)return;E.H=Math.Min(n,E.Height(M));E.Y=Math.Min(E.Y,E.Height(M)-E.H);break;
        }
        if(E.OutW>16384||E.OutH>16384||(long)E.OutW*E.OutH>16000000){E=old;Refresh(false);Warn("Укажите размер до 16 млн пикселей и не более 16 384 по каждой стороне.");return;}
        back.Push(old);forward.Clear();dirty=true;Refresh(true);
    }
    void Ratio(int a,int b) {
        double f=Math.Min((double)E.Width(M)/a,(double)E.Height(M)/b);
        E.W=Math.Max(1,(int)Math.Round(f*a));E.H=Math.Max(1,(int)Math.Round(f*b));
        E.X=(E.Width(M)-E.W)/2;E.Y=(E.Height(M)-E.H)/2;
    }
    public void ZoomBy(double factor){
        Preview.Zoom=Math.Min(12,Math.Max(.25,Preview.Zoom*factor));
        Preview.InvalidateVisual();Refresh(false);
    }
    public void Remember() {
        if(M==null)return;back.Push(E.Copy());forward.Clear();dirty=true;
        B("Undo").IsEnabled=true;B("Redo").IsEnabled=false;
    }
    void Restore(Stack<Edit> from,Stack<Edit> to) {
        if(from.Count==0)return;
        Pause();Picking=false;to.Push(E.Copy());E=from.Pop();dirty=true;
        Index=Art.Clamp(Index,E.Start,E.End);Preview.Fit();Refresh(true);
    }
    public void Refresh(bool draw) {
        updating=true;
        if((long)E.OutW*E.OutH>16000000||E.OutW>16384||E.OutH>16384) E.Scale=1;
        B("Undo").IsEnabled=back.Count!=0;B("Redo").IsEnabled=forward.Count!=0;
        B("Double").IsEnabled=(long)E.W*E.H<=4000000&&E.W<=8192&&E.H<=8192;
        Icon("Crop","crop",Preview.Crop?"Готово":"Обрезать кадр");
        Visible("CropTools",Preview.Crop&&!E.Banner);
        Highlight("Crop",Preview.Crop);Highlight("Reverse",E.Reverse);Highlight("Loop",E.Loop>=0);
        B("Loop").ToolTip=E.Loop==0?"Повторять бесконечно":E.Loop<0?"Один показ":"Повторов после первого показа — "+E.Loop;
        Highlight("Slow",E.Speed==.5);Highlight("Normal",E.Speed==1);Highlight("Fast",E.Speed==1.5);Highlight("Twice",E.Speed==2);
        Highlight("Quarter",E.Scale==.25);Highlight("Half",E.Scale==.5);Highlight("FullSize",E.Scale==1);Highlight("Double",E.Scale==2);
        Highlight("Clean",E.Filter==0);Highlight("Gray",E.Filter==1);Highlight("Sepia",E.Filter==2);Highlight("Invert",E.Filter==3);
        Box("CropW").Text=E.W.ToString();Box("CropH").Text=E.H.ToString();
        Box("OutW").Text=E.OutW.ToString();Box("OutH").Text=E.OutH.ToString();
        T("SpeedLabel").Text=E.Speed.ToString("0.#")+"×";speed.Value=E.Speed;
        B("ZoomFit").Content=Math.Abs(Preview.Zoom-1)<.001?"Вписано":Preview.Zoom.ToString("0%");
        T("CanvasNote").Text=Preview.Crop?"Тяните за края рамки":E.OutW+" × "+E.OutH+" пикс.";
        ToolState();B("Play").IsEnabled=E.End>E.Start;
        if(draw)Preview.Show();else Preview.InvalidateVisual();
        UpdateTime();updating=false;
    }
    static string Clock(long cs) {
        return string.Format("{0:00}:{1:00}.{2:00}",cs/6000,cs/100%60,cs%100);
    }
    public void UpdateTime() {
        long total=0,time=0;
        if(!playing)BuildPlan();
        for(int i=0;i<plan.Count;i++) {
            total+=plan[i].Delay;
            if(i<cursor)time+=plan[i].Delay;
        }
        T("Time").Text=Clock(time)+" / "+Clock(total);
        T("Frames").Text="Кадр "+(Index+1)+" из "+M.Frames.Count;
        T("Range").Text="Выбрано   "+(E.Start+1)+" – "+(E.End+1)+"    ·    "+(total/100.0).ToString("0.##")+" с";
        Film.InvalidateVisual();
    }
    void Step(int offset){
        Pause();Index=Art.Clamp(Index+offset,0,M.Frames.Count-1);Preview.Show();UpdateTime();
    }
    public void Pause(){
        if(!playing)return;
        playing=false;timer.Stop();watch.Stop();Icon("Play","play",null);
    }
    void Toggle(){if(playing)Pause();else Start();}
    void Start() {
        if(E.Start==E.End)return;
        if(Picking){Picking=false;Refresh(true);}
        BuildPlan();
        if(Index<E.Start||Index>E.End||cursor==plan.Count-1)cursor=0;
        Index=plan[cursor].Index;
        playing=true;cycles=0;watch.Restart();deadline=10*plan[cursor].Delay;
        Icon("Play","pause",null);Preview.Show();UpdateTime();timer.Start();
    }
    void Tick(object sender,EventArgs args){
        long now=watch.ElapsedMilliseconds;
        if(!playing||now<deadline)return;
        if(now-deadline>400)deadline=now;
        while(now>=deadline) {
            if(++cursor>=plan.Count) {
                if(E.Loop<0 || (E.Loop>0&&++cycles>E.Loop)) {
                    cursor=plan.Count-1;Index=plan[cursor].Index;Pause();break;
                }
                cursor=0;
            }
            Index=plan[cursor].Index;
            deadline+=10*plan[cursor].Delay;
        }
        Preview.Show();UpdateTime();
    }
}
