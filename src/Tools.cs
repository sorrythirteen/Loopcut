using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Collections.Generic;

partial class Main {
    public bool Picking;
    Slider tolerance;
    bool sliding;

    List<Sample> plan;
    int cursor;
    void Switch(int i) {

        Visible("FrameTools",i==0);Visible("MotionTools",i==1);Visible("ExportTools",i==2);
        Highlight("TabFrame",i==0);Highlight("TabMotion",i==1);Highlight("TabExport",i==2);
        Get<ScrollViewer>("SideScroll").ScrollToTop();
        if(i!=0 && Picking){Picking=false;Refresh(true);}
    }
    void Tools(){
        VideoControls();
        Click("TabFrame",()=>Switch(0));Click("TabMotion",()=>Switch(1));Click("TabExport",()=>Switch(2));
        Click("JumpMotion",()=>Switch(1));Click("JumpExport",()=>Switch(2));Click("ToExport",()=>Switch(2));
        Change("Ping",()=>{E.Ping=!E.Ping;if(E.Ping)E.Loop=0;Index=E.Reverse?E.End:E.Start;cycles=0;});
        Change("AutoFps",()=>E.Fps=0);
        foreach(int i in new[]{10,15,20,24,30})Change("Fps"+i,()=>E.Fps=i);
        var fps=Box("FpsInput");
        fps.GotKeyboardFocus+=(s,e)=>fps.SelectAll();
        fps.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Escape||e.Key==Key.Enter){
                if(e.Key==Key.Escape)Refresh(false);
                Keyboard.ClearFocus();e.Handled=true;
            }
        };
        fps.LostKeyboardFocus+=(s,e)=>{
            int n;
            if(updating||M==null||busy)return;
            if(int.TryParse(fps.Text,out n)&&n>=1&&n<=50&&fps.Text!=autoText&&n!=E.Fps){Remember();E.Fps=n;}
            Refresh(false);
        };
        Change("Optimal",()=>E.Colors=256);
        foreach(int i in new[]{32,64,128})Change("C"+i,()=>E.Colors=i);
        Click("Discord",()=>{
            Remember();Pause();Picking=false;Preview.Fit();
            E.Banner=!E.Banner;E.Scale=1;
            if(E.Banner){Ratio(5,2);E.Loop=0;Preview.Crop=true;}
            else {E.Full(M);Preview.Crop=false;}
            Refresh(true);
        });
        Click("Reframe",ToggleCrop);
        Click("Pick",()=>{Pause();Picking=!Picking;Refresh(true);});
        Change("Edges",()=>E.Edges=!E.Edges);
        Change("ClearKey",()=>{Picking=false;E.Keyed=false;});
        tolerance=Get<Slider>("Tolerance");
        tolerance.PreviewMouseLeftButtonDown+=(s,e)=>{Remember();sliding=true;};
        tolerance.PreviewMouseLeftButtonUp+=(s,e)=>sliding=false;
        tolerance.LostMouseCapture+=(s,e)=>sliding=false;
        tolerance.ValueChanged+=(s,e)=>{
            if(updating||M==null||busy)return;
            if(!sliding)Remember();
            E.Tolerance=(int)tolerance.Value;Refresh(true);
        };
    }
    public void PickColor(int x,int y) {
        var ed=E.Copy();ed.Filter=0;ed.Keyed=false;
        var px=ed.Render(M,Index,Preview.Crop,false);
        int color=px[y*(Preview.Crop?ed.Width(M):ed.W)+x];
        if(color==0)return;
        Remember();E.Key=color;E.Keyed=true;Picking=false;Refresh(true);
    }
    string autoText;
    void ToolState(){
        Highlight("Edges",E.Edges);Highlight("Pick",Picking);Highlight("Ping",E.Ping);
        Highlight("Discord",E.Banner);
        Visible("Reframe",E.Banner);
        B("Reframe").Content=Preview.Crop?"Готово":"Подвинуть рамку";
        B("Uncrop").IsEnabled=!E.Banner;
        Get<StackPanel>("SizeTools").IsEnabled=!E.Banner;
        Get<StackPanel>("SizeTools").Opacity=E.Banner?.57:1;
        B("ClearKey").IsEnabled=E.Keyed;
        Get<Border>("Swatch").Background=E.Keyed?(Brush)new SolidColorBrush(Color.FromRgb((byte)(E.Key>>16),(byte)(E.Key>>8),(byte)E.Key)):Art.Board();
        T("TolText").Text=E.Tolerance.ToString();
        tolerance.Value=E.Tolerance;
        if(Picking)T("CanvasNote").Text="Нажмите на цвет фона";
        else if(Preview.Crop&&E.Banner)T("CanvasNote").Text="Перемещайте рамку  ·  600 × 240";
        else if(E.Banner)T("CanvasNote").Text="Discord  ·  600 × 240  ·  до 10 МБ";
        long total=0;
        for(int i=E.Start;i<=E.End;i++)total+=E.Time(M.Frames[i]);
        autoText=E.Fps==0?((E.End-E.Start+1)*100.0/total).ToString("0.#"):null;
        Box("FpsInput").Text=autoText??E.Fps.ToString();
        T("FpsLabel").Text=E.Fps==0?"Авто":E.Fps+" FPS";
        Highlight("AutoFps",E.Fps==0);
        foreach(int i in new[]{10,15,20,24,30})Highlight("Fps"+i,E.Fps==i);
        Highlight("Optimal",E.Colors==256);
        foreach(int i in new[]{32,64,128})Highlight("C"+i,E.Colors==i);
        bool original=E.Original(M);
        B("Optimal").Content=M.Video||E.OutW!=E.W||E.OutH!=E.H?"Оптимально  ·  до 256 цветов":"Без потерь  ·  до 256 цветов";
        T("CompressHint").Text=E.Colors==256?(original?"Сравним результат с оригиналом и сохраним меньший файл.":"Сохраняем изменения между кадрами. При переводе видео в GIF и масштабировании палитра ограничена 256 цветами."):"Меньше цветов — компактнее GIF. На градиентах могут появиться полосы.";
        BuildPlan();
    }
    void BuildPlan(){
        plan=E.Plan(M,0);
        int old=cursor;
        cursor=0;
        int closest=int.MaxValue;
        for(int j=0;j<plan.Count;j++){
            int diff=Math.Abs(plan[j].Index-Index);
            if(diff<closest||(diff==closest&&Math.Abs(j-old)<Math.Abs(cursor-old))){cursor=j;closest=diff;}
        }
        if(playing)deadline=watch.ElapsedMilliseconds+10*plan[cursor].Delay;
    }
}
