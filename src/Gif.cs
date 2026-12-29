using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;

class Frame {
    public int[] Pixels;
    public int Delay;
}
class Movie {
    public int W,H,Loop=-1;
    public List<Frame> Frames = new List<Frame>();
    public string Path;
    public bool Video;
    public long OriginalSize;
    public DateTime OriginalTime;
    public static void Check(int w,int h) {
        if(w<1 || h<1 || w>16384 || h>16384 || (long)w*h>16000000)
            throw new InvalidDataException("Слишком большой или пустой кадр. Предел — 16 млн пикселей и 16 384 пикселя по каждой стороне.");
    }
    static int[] Palette(BinaryReader r,int flags) {
        int[] p=new int[2<<(flags&7)];
        for(int i=0;i<p.Length;i++) p[i]=unchecked((int)0xff000000)|(r.ReadByte()<<16)|(r.ReadByte()<<8)|r.ReadByte();
        return p;
    }
    static byte[] Blocks(BinaryReader r) {
        using(var m=new MemoryStream()) {
            int n;
            while((n=r.ReadByte())!=0) {
                if(m.Length>48000000) throw new InvalidDataException("Слишком большой блок GIF.");
                m.Write(r.ReadBytes(n),0,n);
            }
            return m.ToArray();
        }
    }
    static byte[] Decode(byte[] data,int size,int length) {
        if(size<1||size>8) throw new InvalidDataException();
        int clear=1<<size,end=clear+1,next=end+1,bits=size+1,prev=-1,first=0,pos=0,idx=0,buf=0,avail=0;
        var dest=new byte[length];
        var prefix=new int[4096];var suffix=new byte[4096];var stack=new byte[4097];
        while(pos<length) {
            while(avail<bits) {
                if(idx==data.Length) throw new InvalidDataException("Данные кадра обрываются.");
                buf|=data[idx++]<<avail;avail+=8;
            }
            int c=buf&((1<<bits)-1);buf>>=bits;avail-=bits;
            if(c==clear){next=end+1;bits=size+1;prev=-1;continue;}
            if(c==end || c>next || (prev<0 && c>=clear)) throw new InvalidDataException("Повреждённый кадр GIF.");
            int code=c,k=0;
            if(c==next) {stack[k++]=(byte)first;c=prev;}
            while(c>=clear) {stack[k++]=suffix[c];c=prefix[c];}
            first=c;
            dest[pos++]=(byte)c;
            while(k>0 && pos<length) dest[pos++]=stack[--k];
            if(prev>=0 && next<4096) {
                prefix[next]=prev;suffix[next++]=(byte)first;
                if(next==(1<<bits) && bits<12) bits++;
            }
            prev=code;
        }
        return dest;
    }
    public static Movie Load(string path,CancellationToken cancel) {
        var m=new Movie();m.Path=path;
        var info=new FileInfo(path);m.OriginalSize=info.Length;m.OriginalTime=info.LastWriteTimeUtc;
        using(var r=new BinaryReader(File.OpenRead(path))) {
            var head=System.Text.Encoding.ASCII.GetString(r.ReadBytes(6));
            if(head!="GIF89a" && head!="GIF87a") throw new InvalidDataException("Выберите файл в формате GIF.");
            int w=m.W=r.ReadUInt16(),h=m.H=r.ReadUInt16();
            Check(w,h);
            int packed=r.ReadByte(),bg=r.ReadByte();r.ReadByte();
            int[] global=(packed&128)!=0?Palette(r,packed):null;
            var canvas=new int[w*h];
            int delay=10,trans=-1,dispose=0;
            while(r.BaseStream.Position<r.BaseStream.Length) {
                cancel.ThrowIfCancellationRequested();
                int type=r.ReadByte();
                if(type==59) break;
                if(type==0) continue;
                if(type==33) {
                    int ext=r.ReadByte();
                    byte[] b=Blocks(r);
                    if(ext==249 && b.Length>=4) {
                        dispose=(b[0]>>2)&7;delay=b[1]+256*b[2];trans=(b[0]&1)!=0?b[3]:-1;
                    }
                    if(ext==255 && b.Length>=14 && b[11]==1) {
                        string id=System.Text.Encoding.ASCII.GetString(b,0,11);
                        if(id=="NETSCAPE2.0"||id=="ANIMEXTS1.0") m.Loop=b[12]+256*b[13];
                    }
                    continue;
                }
                if(type!=44) throw new InvalidDataException("Неверная структура GIF.");
                if((long)(m.Frames.Count+1)*w*h>200000000 || m.Frames.Count>=20000)
                    throw new InvalidDataException("Этот GIF слишком велик для редактора. Предел — 200 млн пикселей во всех кадрах или 20 000 кадров.");
                int x=r.ReadUInt16(),y=r.ReadUInt16(),fw=r.ReadUInt16(),fh=r.ReadUInt16(),flag=r.ReadByte();
                Check(fw,fh);
                int[] pal=(flag&128)!=0?Palette(r,flag):global;
                if(pal==null) throw new InvalidDataException("В GIF нет палитры.");
                int size=r.ReadByte();
                byte[] pix=Decode(Blocks(r),size,fw*fh);
                int background=trans<0 && global!=null && bg<global.Length?global[bg]:0;
                if(m.Frames.Count==0 && background!=0 && (fw!=w||fh!=h||x!=0||y!=0))
                    for(int i=0;i<canvas.Length;i++) canvas[i]=background;
                int[] rendered=(int[])canvas.Clone();
                int j=0;
                bool interlace=(flag&64)!=0;
                int[] starts={0,4,2,1},steps={8,8,4,2};
                for(int pass=0;pass<(interlace?4:1);pass++) {
                    for(int line=starts[pass];line<fh;line+=interlace?steps[pass]:1) {
                        for(int col=0;col<fw;col++) {
                            int index=pix[j++];
                            if(index!=trans && index<pal.Length && col+x<w && line+y<h) rendered[(line+y)*w+col+x]=pal[index];
                        }
                    }
                }
                m.Frames.Add(new Frame{Pixels=rendered,Delay=delay==0?10:delay});
                if(dispose==2) {
                    canvas=(int[])rendered.Clone();
                    for(int row=y;row<Math.Min(h,y+fh);row++)
                        for(int col=x;col<Math.Min(w,x+fw);col++) canvas[row*w+col]=background;
                } else if(dispose!=3) canvas=rendered;
                delay=10;trans=-1;dispose=0;
            }
        }
        if(m.Frames.Count==0) throw new InvalidDataException("В GIF нет кадров.");
        return m;
    }
}
partial class Edit {
    public int X,Y,W,H,Turns,Start,End,Filter,Loop;
    public bool Flip,Reverse;
    public double Scale=1,Speed=1;
    public Edit(Movie m){W=m.W;H=m.H;End=m.Frames.Count-1;Loop=m.Loop;}
    public Edit Copy(){return (Edit)MemberwiseClone();}
    public int OutW {get{return Banner?600:Math.Max(1,(int)Math.Round(W*Scale));}}
    public int OutH {get{return Banner?240:Math.Max(1,(int)Math.Round(H*Scale));}}
    public int Time(Frame f){return Math.Max(1,Math.Min(65535,(int)Math.Round(f.Delay/Speed)));}
    public int Width(Movie m){return Turns%2==0?m.W:m.H;}
    public int Height(Movie m){return Turns%2==0?m.H:m.W;}
    public void Full(Movie m){X=Y=0;W=Width(m);H=Height(m);}
    public void Rotate(Movie m,bool right) {
        int oldX=X,oldW=W;
        X=right?Height(m)-Y-H:Y;Y=right?oldX:Width(m)-oldX-oldW;
        W=H;H=oldW;Turns=(Turns+(right!=Flip?1:3))%4;
    }
    public void Mirror(Movie m,bool vertical) {
        if(vertical) {Y=Height(m)-Y-H;Turns=(Turns+2)%4;}
        else X=Width(m)-X-W;
        Flip=!Flip;
    }
    public bool Edges;
    bool Matches(int c) {
        if(c==0)return true;
        int dr=(c>>16&255)-(Key>>16&255),dg=(c>>8&255)-(Key>>8&255),db=(c&255)-(Key&255);
        return dr*dr+dg*dg+db*db<=3*Tolerance*Tolerance;
    }
    bool[] Background(int[] src,int w,int h) {
        int[] queue=new int[src.Length];
        bool[] visited=new bool[src.Length];
        int head=0,tail=0;
        Action<int> add=i=>{if(!visited[i]&&Matches(src[i])){visited[i]=true;queue[tail++]=i;}};
        for(int i=0;i<w;i++){add(i);add(src.Length-1-i);}
        for(int j=0;j<h;j++){add(j*w);add(j*w+w-1);}
        while(head<tail){
            int k=queue[head++];
            if(k>=w)add(k-w);
            if(k<src.Length-w)add(k+w);
            if(k%w!=0)add(k-1);
            if(k%w!=w-1)add(k+1);
        }
        return visited;
    }
    public int[] Render(Movie m,int index,bool full,bool output) {
        int w=full?Width(m):W,h=full?Height(m):H,x=full?0:X,y=full?0:Y;
        var src=m.Frames[index].Pixels;
        var mask=Keyed&&Edges?Background(src,m.W,m.H):null;
        int[] dst;
        if(Turns==0&&!Flip&&!Keyed&&Filter==0&&w==m.W&&h==m.H) dst=src;
        else {
            dst=new int[w*h];
            for(int j=0;j<h;j++) {
                int v=j+y;
                for(int i=0;i<w;i++) {
                    int u=Flip?Width(m)-1-i-x:i+x;
                    int at=Turns==0?v*m.W+u:Turns==1?(m.H-1-u)*m.W+v:Turns==2?(m.H-1-v)*m.W+m.W-1-u:u*m.W+m.W-1-v;
                    int c=src[at];
                    if(Keyed && (Edges?mask[at]:Matches(c)))c=0;
                    if(Filter!=0 && c!=0) {
                        int r=c>>16&255,g=c>>8&255,b=c&255,gray=(r*77+g*150+b*29)>>8;
                        if(Filter==1) r=g=b=gray;
                        else if(Filter==2) {
                            int nr=(393*r+769*g+189*b)/1000,ng=(349*r+686*g+168*b)/1000;
                            b=Math.Min(255,(272*r+534*g+131*b)/1000);r=Math.Min(nr,255);g=Math.Min(ng,255);
                        }
                        else if(Filter==3) {r=255-r;g=255-g;b=255-b;}
                        c=unchecked((int)0xff000000)|(r<<16)|(g<<8)|b;
                    }
                    dst[j*w+i]=c;
                }
            }
        }
        if(!output || (w==OutW&&h==OutH)) return dst;
        Movie.Check(OutW,OutH);
        using(var input=BitmapOf(dst,w,h))
        using(var result=new Bitmap(OutW,OutH,PixelFormat.Format32bppArgb))
        using(var attr=new ImageAttributes()) {
            attr.SetWrapMode(WrapMode.TileFlipXY);
            using(var g=Graphics.FromImage(result)) {
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                g.CompositingMode=CompositingMode.SourceCopy;
                g.DrawImage(input,new Rectangle(0,0,OutW,OutH),0,0,w,h,GraphicsUnit.Pixel,attr);
            }
            int[] resized=new int[OutW*OutH];
            var d=result.LockBits(new Rectangle(0,0,OutW,OutH),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            Marshal.Copy(d.Scan0,resized,0,resized.Length);result.UnlockBits(d);
            return resized;
        }
    }
    public static Bitmap BitmapOf(int[] p,int w,int h) {
        var bmp=new Bitmap(w,h,PixelFormat.Format32bppArgb);
        var d=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
        Marshal.Copy(p,0,d.Scan0,p.Length);bmp.UnlockBits(d);return bmp;
    }
}
