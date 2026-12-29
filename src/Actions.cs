using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.Win32;

partial class Main {
    static Dictionary<string,string> icons=new Dictionary<string,string>{
        {"pick","M15,4 L20,9 M13,6 L18,11 M15,8 L19,4 Q22,1 23,4 L18,10 M13,7 L4,16 3,21 8,20 17,11"},
        {"folder","M2,7 V5 Q2,3 4,3 H9 L12,6 H20 Q22,6 22,8 V18 Q22,21 19,21 H5 Q2,21 2,18 Z M2,10 H22"},
        {"help","M22,12 A10,10 0 1 1 2,12 A10,10 0 1 1 22,12 M9,9 C9,5 16,5 15,10 Q15,11 12,13 V14 M12,17 V17.3"},
        {"undo","M9,4 L3,10 9,16 M4,10 H14 Q21,10 21,18 V20"},
        {"redo","M15,4 L21,10 15,16 M20,10 H10 Q3,10 3,18 V20"},
        {"download","M12,2 V16 M6,10 L12,16 18,10 M3,16 V19 Q3,21 5,21 H19 Q21,21 21,19 V16"},
        {"plus","M12,4 V20 M4,12 H20"},{"minus","M4,12 H20"},
        {"play","M6,3 L21,12 6,21 Z"},{"pause","M6,4 H10 V20 H6 Z M14,4 H18 V20 H14 Z"},
        {"prev","M19,4 L7,12 19,20 Z M4,4 V20"},{"next","M5,4 L17,12 5,20 Z M20,4 V20"},
        {"left","M9,3 H5 V21 H9 M11,12 H21 M15,8 L11,12 15,16"},
        {"right","M15,3 H19 V21 H15 M3,12 H13 M9,8 L13,12 9,16"},
        {"crop","M6,2 V18 H22 M2,6 H18 V22 M10,14 L21,3"},
        {"reset","M3,4 V10 H9 M3,10 A9,9 0 1 1 4,16"},
        {"turnL","M3,8 H9 M3,8 V2 M3,8 Q6,3 11,3 Q21,3 21,13 M4,13 H15 V21 H4 Z"},
        {"turnR","M21,8 H15 M21,8 V2 M21,8 Q18,3 13,3 Q3,3 3,13 M20,13 H9 V21 H20 Z"},
        {"flipH","M12,2 V5 M12,10 V14 M12,19 V22 M8,5 L2,19 H8 Z M16,5 L22,19 H16 Z"},
        {"flipV","M2,12 H5 M10,12 H14 M19,12 H22 M5,8 L19,2 V8 Z M5,16 L19,22 V16 Z"},
        {"link","M9,15 L15,9 M11,6 L13,4 A5,5 0 0 1 20,11 L17,14 M7,10 L4,13 A5,5 0 0 0 11,20 L14,17"},
        {"reverse","M21,5 L12,12 21,19 Z M11,5 L2,12 11,19 Z"},
        {"loop","M17,2 L21,6 17,10 M21,6 H7 Q3,6 3,10 V12 M7,22 L3,18 7,14 M3,18 H17 Q21,18 21,14 V12"},
        {"image","M3,3 H21 V21 H3 Z M3,17 L9,11 14,16 17,13 21,17 M15,8 A1.5,1.5 0 1 1 18,8 A1.5,1.5 0 1 1 15,8"}
    };
    void Icon(string id,string name,string text) {
        var b=B(id);
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        var shape=new System.Windows.Shapes.Path{Data=Geometry.Parse(icons[name]),StrokeThickness=2,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
        shape.SetBinding(System.Windows.Shapes.Path.StrokeProperty,new System.Windows.Data.Binding("Foreground"){Source=b});
        if(name=="play"||name=="pause")shape.SetBinding(System.Windows.Shapes.Path.FillProperty,new System.Windows.Data.Binding("Foreground"){Source=b});
        var g=new Grid{Width=24,Height=24};g.Children.Add(shape);
        int size=id=="Reverse"||id=="Loop"||id=="Lock"?16:19;
        row.Children.Add(new Viewbox{Width=size,Height=size,Child=g});
        if(text!=null)row.Children.Add(new TextBlock{Text=text,Margin=new Thickness(7,0,0,0),VerticalAlignment=VerticalAlignment.Center});
        b.Content=row;
    }
    void Warn(string text){MessageBox.Show(Win,text,"Loopcut",MessageBoxButton.OK,MessageBoxImage.Information);}
    bool Confirm() {
        return !dirty||MessageBox.Show(Win,"Есть несохранённые изменения. Закрыть GIF без сохранения?","Loopcut",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
    }
    void Help() {
        string instructions="Откройте GIF или видео через Ctrl+O или перетащите файл в окно. Для видео выберите начало и длительность фрагмента.\n\n"+
        "Чтобы вырезать фрагмент, потяните зелёные края ленты. Щелчок по ленте выбирает кадр. Клавиши I и O задают начало и конец фрагмента.\n\n"+
        "Для обрезки нажмите «Обрезать кадр» и потяните рамку за угол или сторону. Рамку можно перемещать. Нажмите «Готово», чтобы увидеть результат.\n\n"+
        "«Кадр» — пипетка убирает выбранный цвет на всех кадрах. Допуск расширяет диапазон близких оттенков.\n\n«Анимация» — скорость, FPS и реверс-петля без повторов при развороте.\n\n«Экспорт» — размер, сжатие и баннер Discord. Зелёную рамку баннера можно двигать.\n\n"+
        "Пробел — запуск и пауза     •     ← и → — по кадрам\nКолесо мыши — масштаб, средняя кнопка — сдвиг\nCtrl+Z и Ctrl+Y — отменить и повторить\nCtrl+S — сохранить GIF с текущими настройками\n\nОбработка выполняется на компьютере. Видео декодирует FFmpeg (ffmpeg.org).";
        var dialog=new Window{Owner=Win,Title="Loopcut — Справка",Width=570,Height=550,MinWidth=380,MinHeight=300,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Art.Color("#1C1D24"),Foreground=Brushes.White,FontSize=14};
        var dock=new DockPanel{Margin=new Thickness(22)};
        var buttons=new DockPanel{Margin=new Thickness(0,16,0,0)};
        DockPanel.SetDock(buttons,Dock.Bottom);dock.Children.Add(buttons);
        var text=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Text=instructions,Foreground=Art.Color("#EEEEF6"),BorderThickness=new Thickness(0),Background=Brushes.Transparent,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var credits=new Button{Content="Лицензия FFmpeg",Padding=new Thickness(12,6,12,6),HorizontalAlignment=HorizontalAlignment.Left};
        var close=new Button{Content="Закрыть",IsCancel=true,Padding=new Thickness(16,6,16,6),HorizontalAlignment=HorizontalAlignment.Right};
        credits.Click+=(s,e)=>{
            if(text.Text==instructions){
                using(var stream=Resource("ffmpeg-license.txt")){
                    if(stream==null)return;
                    using(var reader=new StreamReader(stream))text.Text=reader.ReadToEnd();
                }
                credits.Content="Назад";
            } else {text.Text=instructions;credits.Content="Лицензия FFmpeg";}
            text.ScrollToHome();
        };
        buttons.Children.Add(credits);buttons.Children.Add(close);dock.Children.Add(text);dialog.Content=dock;
        dialog.ShowDialog();

    }
    void Keys(object sender,KeyEventArgs e) {
        if(busy){if(e.Key==Key.Escape)cancellation.Cancel();e.Handled=true;return;}
        if(pending!=null){if(e.Key==Key.Escape){CloseVideo();e.Handled=true;}return;}
        if(e.Key==Key.Escape&&Picking){Picking=false;Refresh(true);e.Handled=true;return;}
        bool ctrl=(Keyboard.Modifiers&ModifierKeys.Control)!=0;
        if(e.Key==Key.F1){Help();e.Handled=true;return;}
        if(ctrl&&e.Key==Key.O){Keyboard.ClearFocus();Choose();e.Handled=true;return;}
        if(M==null)return;
        if(ctrl&&e.Key==Key.S){Keyboard.ClearFocus();Save(false);e.Handled=true;return;}
        if(Keyboard.FocusedElement is TextBox)return;
        e.Handled=true;
        if(ctrl&&e.Key==Key.Z)Restore(back,forward);
        else if(ctrl&&e.Key==Key.Y)Restore(forward,back);
        else if(e.Key==Key.Space)Toggle();
        else if(e.Key==Key.Left)Step(-1);
        else if(e.Key==Key.Right)Step(1);
        else if(e.Key==Key.I&&!ctrl)B("MarkIn").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        else if(e.Key==Key.O&&!ctrl)B("MarkOut").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        else if(e.Key==Key.Escape&&Preview.Crop)ToggleCrop();
        else e.Handled=false;
    }
    void Choose() {
        var dlg=new OpenFileDialog{Title="Открыть GIF или видео",Filter="GIF и видео|*.gif;*.mp4;*.mov;*.m4v;*.webm;*.mkv;*.avi;*.wmv;*.mpg;*.mpeg;*.ts;*.m2ts;*.flv;*.ogv;*.3gp;*.mts|Анимация GIF|*.gif|Видео|*.mp4;*.mov;*.m4v;*.webm;*.mkv;*.avi;*.wmv;*.mpg;*.mpeg;*.ts;*.m2ts;*.flv;*.ogv;*.3gp;*.mts",CheckFileExists=true};
        if(dlg.ShowDialog(Win)==true)Load(dlg.FileName);
    }
    void Begin(string message,bool indefinite) {
        Pause();busy=true;cancellation=new CancellationTokenSource();
        T("Status").Text=message;var p=Get<ProgressBar>("Progress");p.Value=0;p.IsIndeterminate=indefinite;
        Visible("Busy",true);B("Cancel").Focus();
    }
    void End() {
        busy=false;Visible("Busy",false);cancellation.Dispose();cancellation=null;Win.Focus();
    }
    static Movie Read(string path,CancellationToken cancel) {
        if(path!=null)return Movie.Load(path,cancel);
        string file=Path.Combine(Path.GetTempPath(),"Loopcut-"+Guid.NewGuid().ToString("N")+".gif");
        try {
            using(var src=Resource("demo.gif"))using(var dst=File.Create(file))src.CopyTo(dst);
            var m=Movie.Load(file,cancel);m.Path=null;return m;
        } finally {if(File.Exists(file))File.Delete(file);}
    }
    public async void Load(string path) {
        if(busy||pending!=null||!Confirm())return;
        bool video=Video.IsVideo(path);
        Begin(video?"Подготовка видео…":"Открываем GIF…",true);
        try {
            var token=cancellation.Token;
            if(video){await OpenVideo(path);return;}
            var m=await Task.Run(()=>Read(path,token));
            token.ThrowIfCancellationRequested();SetMovie(m);
        } catch(OperationCanceledException){} catch(Exception ex){
            Warn("Не удалось открыть файл.\n\n"+ex.GetBaseException().Message);
        } finally {End();}
    }
    public void SetMovie(Movie m) {
        M=m;E=new Edit(m);Index=0;back.Clear();forward.Clear();dirty=false;
        Preview.Fit();Preview.Crop=false;Picking=false;cursor=0;Switch(0);
        T("FileName").Text=m.Path==null?"Воздушный шар.gif":Path.GetFileName(m.Path);
        T("FileInfo").Text=m.W+" × "+m.H+" пикс.   ·   Кадров "+m.Frames.Count+(m.Path==null?"   ·   Пример":"");
        Visible("FileInfo",true);Visible("FileActions",true);Visible("Home",false);Visible("Editor",true);
        Film.Populate();Refresh(true);Start();
    }
    async void Save(bool png) {
        Pause();
        string ext=png?".png":".gif";
        string name=M.Path==null?"Воздушный шар":Path.GetFileNameWithoutExtension(M.Path);
        var dlg=new SaveFileDialog{Title=png?"Сохранить кадр":"Сохранить GIF",FileName=name+(png?" — кадр "+(Index+1):" — копия")+ext,
            DefaultExt=ext,AddExtension=true,OverwritePrompt=true,Filter=png?"Изображение PNG|*.png":"Анимация GIF|*.gif"};
        if(M.Path!=null)dlg.InitialDirectory=Path.GetDirectoryName(Path.GetFullPath(M.Path));
        if(dlg.ShowDialog(Win)!=true)return;
        string path=dlg.FileName;
        if(!string.Equals(Path.GetExtension(path),ext,StringComparison.OrdinalIgnoreCase)){Warn("Укажите расширение "+ext);return;}
        if(!png&&M.Path!=null&&string.Equals(Path.GetFullPath(M.Path),Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase)){
            Warn("Чтобы сохранить оригинал, выберите другое имя файла.");return;
        }
        Begin(png?"Сохраняем кадр…":"Сохраняем GIF…",png);
        try {
            var token=cancellation.Token;
            var edit=E.Copy();var m=M;int index=png?Index:-1;
            int attempt=0;
            var progress=new Progress<int>(v=>{if(busy){if(v<0)attempt=-v;Get<ProgressBar>("Progress").Value=Math.Max(v,0);T("Status").Text=(attempt>0?"Сжимаем до 10 МБ…  ":"Сохраняем GIF…  ")+Math.Max(v,0)+"%";}});
            string summary=await Task.Run(()=>Writer.Save(path,m,edit,index,v=>((IProgress<int>)progress).Report(v),token));
            if(!png)dirty=false;
            Warn("Сохранено\n\n"+summary+"\n\n"+path);
        } catch(OperationCanceledException){} catch(Exception ex){Warn("Не удалось сохранить файл.\n\n"+ex.GetBaseException().Message);}
        finally {End();}
    }
}
