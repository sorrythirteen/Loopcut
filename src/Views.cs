using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;

class Art {
    public static SolidColorBrush Color(string s) {
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));b.Freeze();return b;
    }
    public static readonly Brush Green=Color("#C0F785"),Shade=Color("#A5080910"),Ink=Color("#172011"),Purple=Color("#CEBCFF");
    public static BitmapSource Image(int[] data,int w,int h) {
        var b=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,data,w*4);b.Freeze();return b;
    }
    public static DrawingBrush Board() {
        var group=new DrawingGroup();
        using(var d=group.Open()){
            d.DrawRectangle(Color("#343640"),null,new Rect(0,0,20,20));
            d.DrawRectangle(Color("#2A2B33"),null,new Rect(0,0,10,10));
            d.DrawRectangle(Color("#2A2B33"),null,new Rect(10,10,10,10));
        }
        var result=new DrawingBrush(group){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,20,20)};result.Freeze();return result;
    }
    public static int Clamp(int x,int a,int b){return Math.Max(a,Math.Min(b,x));}
}
class Stage:FrameworkElement {
    Main app;
    BitmapSource current;
    public bool Crop;
    public double Zoom=1;
    double panX,panY,z;
    Rect view,sel;
    Point down;
    Edit start;
    int mode;
    double oldPanX,oldPanY;
    Brush board=Art.Board();
    public Stage(Main a) {
        app=a;ClipToBounds=true;
        RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
        MouseWheel+=(s,e)=>{if(!IsMouseCaptured)app.ZoomBy(e.Delta>0?1.25:0.8);};
    }
    public void Fit(){Zoom=1;panX=panY=0;}
    public void Show() {
        Edit e=app.E;Movie m=app.M;
        if(app.Picking){e=e.Copy();e.Keyed=false;e.Filter=0;}
        current=Art.Image(e.Render(m,app.Index,Crop,false),Crop?e.Width(m):e.W,Crop?e.Height(m):e.H);
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext d) {
        if(current==null||ActualWidth<20||ActualHeight<20)return;
        d.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        int w=current.PixelWidth,h=current.PixelHeight;
        z=Math.Min((ActualWidth-16)/w,(ActualHeight-16)/h)*Zoom;
        z=Math.Min(z,8*Zoom);
        double rw=w*z,rh=h*z;
        double maxX=Math.Max(0,(rw-ActualWidth+16)/2),maxY=Math.Max(0,(rh-ActualHeight+16)/2);
        panX=Math.Min(maxX,Math.Max(-maxX,panX));panY=Math.Min(maxY,Math.Max(-maxY,panY));
        view=new Rect((ActualWidth-rw)/2+panX,(ActualHeight-rh)/2+panY,rw,rh);
        d.DrawRectangle(board,null,view);
        d.DrawImage(current,view);
        if(!Crop)return;
        var e=app.E;
        sel=new Rect(view.X+e.X*z,view.Y+e.Y*z,e.W*z,e.H*z);
        var shade=new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(view),new RectangleGeometry(sel));
        d.DrawGeometry(Art.Shade,null,shade);
        var pen=new Pen(Art.Color("#90FFFFFF"),1);
        for(int i=1;i<3;i++) {
            double x=sel.X+i*sel.Width/3,y=sel.Y+i*sel.Height/3;
            d.DrawLine(pen,new Point(x,sel.Top),new Point(x,sel.Bottom));
            d.DrawLine(pen,new Point(sel.Left,y),new Point(sel.Right,y));
        }
        d.DrawRectangle(null,new Pen(Art.Green,1.7),sel);
        if(app.E.Banner)return;
        for(int i=0;i<3;i++)for(int j=0;j<3;j++)if(i!=1||j!=1)
            d.DrawRoundedRectangle(Art.Green,new Pen(Art.Ink,1),new Rect(sel.X+i*sel.Width/2-5,sel.Y+j*sel.Height/2-5,10,10),2,2);
    }
    int Hit(Point p) {
        if(app.Picking)return 16;
        if(!Crop)return Zoom>1?32:0;
        if(app.E.Banner)return sel.Contains(p)?64:0;
        var outer=sel;outer.Inflate(8,8);
        if(!outer.Contains(p))return view.Contains(p)?16:0;
        int x=Math.Abs(p.X-sel.Left)<8?1:Math.Abs(p.X-sel.Right)<8?2:0;
        int y=Math.Abs(p.Y-sel.Top)<8?4:Math.Abs(p.Y-sel.Bottom)<8?8:0;
        return x+y==0?64:x+y;
    }
    protected override void OnMouseDown(MouseButtonEventArgs e) {
        if(current==null||z<=0)return;
        down=e.GetPosition(this);
        if(app.Picking&&e.ChangedButton==MouseButton.Left){
            if(view.Contains(down))app.PickColor(Art.Clamp((int)((down.X-view.X)/z),0,current.PixelWidth-1),Art.Clamp((int)((down.Y-view.Y)/z),0,current.PixelHeight-1));
            e.Handled=true;return;
        }
        mode=e.ChangedButton==MouseButton.Middle?32:e.ChangedButton==MouseButton.Left?Hit(down):0;
        if(mode==0)return;
        if(mode!=32){app.Pause();app.Remember();}
        oldPanX=panX;oldPanY=panY;start=app.E.Copy();CaptureMouse();e.Handled=true;
    }
    protected override void OnMouseMove(MouseEventArgs a) {
        Point p=a.GetPosition(this);
        int hit=IsMouseCaptured?mode:Hit(p);
        Cursor=hit==64?Cursors.SizeAll:hit==16?Cursors.Cross:hit==32?Cursors.Hand:hit==5||hit==10?Cursors.SizeNWSE:hit==6||hit==9?Cursors.SizeNESW:hit==1||hit==2?Cursors.SizeWE:hit==4||hit==8?Cursors.SizeNS:Cursors.Arrow;
        if(!IsMouseCaptured||mode==0||z<=0)return;
        if(mode==32){panX=oldPanX+p.X-down.X;panY=oldPanY+p.Y-down.Y;InvalidateVisual();return;}
        int dx=(int)Math.Round((p.X-down.X)/z),dy=(int)Math.Round((p.Y-down.Y)/z);
        Edit e=app.E;
        int w=e.Width(app.M),h=e.Height(app.M);
        if(mode==64) {
            e.X=Art.Clamp(start.X+dx,0,w-e.W);e.Y=Art.Clamp(start.Y+dy,0,h-e.H);
        } else if(mode==16) {
            int x=Art.Clamp((int)((down.X-view.X)/z),0,w-1),y=Art.Clamp((int)((down.Y-view.Y)/z),0,h-1);
            int x2=Art.Clamp(x+dx,0,w-1),y2=Art.Clamp(y+dy,0,h-1);
            e.X=Math.Min(x,x2);e.Y=Math.Min(y,y2);e.W=Math.Abs(x-x2)+1;e.H=Math.Abs(y-y2)+1;
        } else {
            int right=start.X+start.W,bottom=start.Y+start.H;
            if((mode&1)!=0)e.X=Art.Clamp(start.X+dx,0,right-1);
            if((mode&2)!=0)right=Art.Clamp(right+dx,e.X+1,w);
            if((mode&4)!=0)e.Y=Art.Clamp(start.Y+dy,0,bottom-1);
            if((mode&8)!=0)bottom=Art.Clamp(bottom+dy,e.Y+1,h);
            e.W=right-e.X;e.H=bottom-e.Y;
        }
        app.Refresh(false);InvalidateVisual();
    }
    protected override void OnMouseUp(MouseButtonEventArgs e){if(IsMouseCaptured){mode=0;ReleaseMouseCapture();}}
}
class Timeline:FrameworkElement {
    Main app;
    BitmapSource[] images;
    int action;
    double left,right;
    const double Grip=12;
    public Timeline(Main a) {
        app=a;ClipToBounds=true;
        ToolTip="Тяните зелёные края, чтобы оставить фрагмент. Нажмите на ленту для выбора кадра.";
    }
    public void Populate() {
        var m=app.M;
        int count=Math.Min(24,m.Frames.Count);
        images=new BitmapSource[count];
        double scale=Math.Min(1,140.0/Math.Max(m.W,m.H));
        int w=Math.Max(1,(int)(m.W*scale)),h=Math.Max(1,(int)(m.H*scale));
        for(int i=0;i<count;i++) {
            int[] p=m.Frames[count==1?0:(int)((long)i*(m.Frames.Count-1)/(count-1))].Pixels;
            var dst=new int[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)dst[y*w+x]=p[(y*m.H/h)*m.W+x*m.W/w];
            images[i]=Art.Image(dst,w,h);
        }
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext d) {
        if(images==null||ActualWidth<=30)return;
        double w=ActualWidth-2*Grip,h=ActualHeight-14;
        if(h<=0)return;
        d.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        var m=app.M;var e=app.E;
        int n=m.Frames.Count;
        left=Grip+w*e.Start/n;right=Grip+w*(e.End+1)/n;
        Rect tape=new Rect(Grip,7,w,h);
        d.DrawRectangle(Art.Color("#343642"),null,tape);
        int count=Math.Max(1,(int)Math.Round(w/75));
        for(int i=0;i<count;i++) {
            var img=images[count==1?0:(int)Math.Round((double)i*(images.Length-1)/(count-1))];
            var slot=new Rect(Grip+i*w/count,7,w/count,h);
            double f=Math.Max(slot.Width/img.PixelWidth,h/img.PixelHeight);
            d.PushClip(new RectangleGeometry(slot));
            d.DrawImage(img,new Rect(slot.X+(slot.Width-img.PixelWidth*f)/2,7+(h-img.PixelHeight*f)/2,img.PixelWidth*f,img.PixelHeight*f));
            d.Pop();
        }
        d.DrawRectangle(Art.Shade,null,new Rect(Grip,7,Math.Max(0,left-Grip),h));
        d.DrawRectangle(Art.Shade,null,new Rect(right,7,Math.Max(0,Grip+w-right),h));
        d.DrawRectangle(null,new Pen(Art.Green,2),new Rect(left,7,right-left,h));
        foreach(double x in new[]{left-Grip,right-1}) {
            d.DrawRoundedRectangle(Art.Green,null,new Rect(x,6,Grip+1,h+2),4,4);
            d.DrawRoundedRectangle(Art.Ink,null,new Rect(x+5.5,h/2-2,2,18),1,1);
        }
        double mark=Grip+w*(app.Index+.5)/n;
        d.DrawRectangle(Brushes.White,new Pen(Art.Color("#77000000"),1),new Rect(mark-1.5,4,3,h+9));
        d.DrawRoundedRectangle(Brushes.White,null,new Rect(mark-5,0,10,9),2,2);
    }
    int Hit(double x) {return x>=left-Grip-2&&x<=left+1?1:x>=right-1&&x<=right+Grip+2?2:3;}
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) {
        double x=e.GetPosition(this).X;action=Hit(x);app.Pause();CaptureMouse();
        if(action!=3)app.Remember();else Update(x);
    }
    void Update(double x) {
        var e=app.E;int n=app.M.Frames.Count;
        double pos=(x-Grip)/(ActualWidth-2*Grip)*n;
        if(action==1)app.Index=e.Start=Art.Clamp((int)Math.Round(pos+6*n/(ActualWidth-2*Grip)),0,e.End);
        else if(action==2)app.Index=e.End=Art.Clamp((int)Math.Round(pos-6*n/(ActualWidth-2*Grip))-1,e.Start,n-1);
        else app.Index=Art.Clamp((int)pos,0,n-1);
        app.UpdateTime();app.Preview.Show();InvalidateVisual();
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        double x=e.GetPosition(this).X;
        if(IsMouseCaptured)Update(x);
        Cursor=Hit(x)==3?Cursors.Hand:Cursors.SizeWE;
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){ReleaseMouseCapture();action=0;app.Refresh(false);}
}
