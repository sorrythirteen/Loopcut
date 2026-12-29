using System;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Text;
using System.Drawing.Imaging;

class Writer {
    class Bin {
        public int N,Key;
        public long R,G,B;
        public int Value(int c) {return (Key>>(c*5))&31;}
    }
    class Box {
        public List<Bin> Bins;
        public double Score;
        public int Channel,Count;
        public Box(List<Bin> bins) {
            Bins=bins;
            foreach(var b in bins) Count+=b.N;
            for(int i=0;i<3;i++) {
                int lo=32,hi=-1;
                foreach(var b in bins) {int v=b.Value(i);lo=Math.Min(lo,v);hi=Math.Max(hi,v);}
                double score=(hi-lo)*Math.Sqrt(Count)*(i==1?1.18:1.0);
                if(score>Score){Score=score;Channel=i;}
            }
        }
        public void Split(List<Box> boxes) {
            Bins.Sort((a,b)=>a.Value(Channel).CompareTo(b.Value(Channel)));
            int n=0,i=0;
            do {n+=Bins[i++].N;} while(i<Bins.Count-1 && n<Count/2);
            boxes.Add(new Box(Bins.GetRange(0,i)));
            boxes.Add(new Box(Bins.GetRange(i,Bins.Count-i)));
        }
    }
    static int Key(int c){return (c>>9&31744)|(c>>6&992)|(c>>3&31);}
    static List<int> Quantize(int[] pixels,byte[] indices,bool alpha,int capacity,out bool exact) {
        exact=true;
        var colors=new List<int>();
        if(alpha) colors.Add(0);
        var map=new Dictionary<int,byte>();
        int k=0;
        for(;k<pixels.Length;k++) {
            int p=pixels[k];
            if(p>=0)continue;
            int color=p&0xffffff;
            byte id;
            if(!map.TryGetValue(color,out id)) {
                if(colors.Count==capacity)break;
                id=(byte)colors.Count;map.Add(color,id);colors.Add(color);
            }
            indices[k]=id;
        }
        if(k==pixels.Length)return colors;
        exact=false;
        colors.Clear();if(alpha) colors.Add(0);
        var hist=new Bin[32768];var bins=new List<Bin>();
        foreach(int p in pixels) if(p<0) {
            int key=Key(p);Bin b=hist[key];
            if(b==null){hist[key]=b=new Bin{Key=key};bins.Add(b);}
            b.N++;b.R+=p>>16&255;b.G+=p>>8&255;b.B+=p&255;
        }
        var groups=new List<Box>{new Box(bins)};
        while(groups.Count+colors.Count<capacity) {
            Box best=null;
            foreach(var g in groups) if(g.Score>0 && (best==null||g.Score>best.Score)) best=g;
            if(best==null)break;
            groups.Remove(best);best.Split(groups);
        }
        var lookup=new byte[32768];
        foreach(var g in groups) {
            long r=0,b=0,t=0;
            foreach(var bin in g.Bins) {r+=bin.R;t+=bin.G;b+=bin.B;lookup[bin.Key]=(byte)colors.Count;}
            int n=g.Count;
            colors.Add((int)((r+n/2)/n<<16|(t+n/2)/n<<8|(b+n/2)/n));
        }
        for(int i=0;i<pixels.Length;i++)indices[i]=pixels[i]>=0?(byte)0:lookup[Key(pixels[i])];
        return colors;
    }
    class StreamCodes {
        BinaryWriter Out;
        int buffer,bits,n;
        byte[] block=new byte[255];
        public StreamCodes(BinaryWriter w){Out=w;}
        void Add(byte b) {block[n++]=b;if(n==255)Flush();}
        void Flush(){if(n>0){Out.Write((byte)n);Out.Write(block,0,n);n=0;}}
        public void Push(int code,int size) {
            buffer|=code<<bits;bits+=size;
            while(bits>=8){Add((byte)buffer);buffer>>=8;bits-=8;}
        }
        public void End(){if(bits!=0)Add((byte)buffer);Flush();Out.Write((byte)0);}
    }
    static void Compress(BinaryWriter w,byte[] indices,int size) {
        w.Write((byte)size);
        var stream=new StreamCodes(w);
        var dict=new Dictionary<int,int>(4096);
        int clear=1<<size,end=clear+1,next=end+1,bits=size+1,word=indices[0];
        stream.Push(clear,bits);
        for(int i=1;i<indices.Length;i++) {
            int key=(word<<8)|indices[i],value;
            if(dict.TryGetValue(key,out value)){word=value;continue;}
            stream.Push(word,bits);
            if(next==(1<<bits) && bits<12)bits++;
            if(next<4096) dict.Add(key,next++);
            else {stream.Push(clear,bits);dict.Clear();next=end+1;bits=size+1;}
            word=indices[i];
        }
        stream.Push(word,bits);
        if(next==(1<<bits)&&bits<12)bits++;
        stream.Push(end,bits);stream.End();
    }
    public const long MaxBanner=10000000;
    public static string Save(string path,Movie m,Edit e,int png,Action<int> report,CancellationToken cancel) {
        Movie.Check(e.OutW,e.OutH);
        string tmp=Path.Combine(Path.GetDirectoryName(path),".loopcut-"+Guid.NewGuid().ToString("N")+".tmp");
        try {
            int colors=e.Colors,limit=0,attempt=0,used=0;
            bool original=false,requantized=false;
            while(true) {
            double estimate=0;
            using(var file=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)) {
                if(png>=0) {
                    using(var bmp=Edit.BitmapOf(e.Render(m,png,false,true),e.OutW,e.OutH))bmp.Save(file,ImageFormat.Png);
                } else {
                    bool alpha=e.Keyed;
                    for(int i=e.Start;i<=e.End&&!alpha;i++) {
                        cancel.ThrowIfCancellationRequested();
                        foreach(int p in m.Frames[i].Pixels)if(p==0){alpha=true;break;}
                    }
                    using(var w=new BinaryWriter(file)) {
                        w.Write(Encoding.ASCII.GetBytes("GIF89a"));
                        w.Write((ushort)e.OutW);w.Write((ushort)e.OutH);
                        w.Write(new byte[]{240,0,0,0,0,0,255,255,255});
                        if(e.Loop>=0 && e.End>e.Start) {
                            w.Write(new byte[]{33,255,11});w.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0"));
                            w.Write(new byte[]{3,1});w.Write((ushort)e.Loop);w.Write((byte)0);
                        }
                        var plan=e.Plan(m,limit);
                        int count=used=plan.Count,last=-1;
                        int[] previous=null;
                        for(int i=0;i<count;i++) {
                            cancel.ThrowIfCancellationRequested();
                            int frame=plan[i].Index;
                            int[] px=e.Render(m,frame,false,true);
                            int x=0,y=0,width=e.OutW,height=e.OutH;
                            bool transparent=alpha;
                            if(alpha&&colors==256&&!Array.Exists(px,c=>c>=0)){
                                var entries=new HashSet<int>();
                                for(int j=0;j<px.Length && entries.Count<256;j++)entries.Add(px[j]);
                                if(entries.Count==256)transparent=false;
                            }
                            int[] region=px;
                            if(!alpha && previous!=null) {
                                int x0=width,y0=height,x1=-1,y1=-1,changed=0;
                                for(int row=0;row<height;row++) {
                                    for(int col=0;col<width;col++) {
                                        int k=row*width+col;
                                        if(px[k]==previous[k])continue;
                                        x0=Math.Min(x0,col);y0=Math.Min(y0,row);
                                        x1=Math.Max(x1,col);y1=Math.Max(y1,row);changed++;
                                    }
                                }
                                if(changed==0) x0=y0=x1=y1=0;
                                x=x0;y=y0;width=x1-x0+1;height=y1-y0+1;
                                if(changed<width*height*.75) {
                                    var unique=new HashSet<int>();
                                    for(int k=0;k<px.Length && unique.Count<256;k++)
                                        if(px[k]!=previous[k])unique.Add(px[k]);
                                    transparent=unique.Count<256;
                                }
                                if(transparent||width*height<px.Length) {
                                    region=new int[width*height];
                                    for(int row=0;row<height;row++) {
                                        int offset=(y+row)*e.OutW+x;
                                        if(!transparent) Array.Copy(px,offset,region,row*width,width);
                                        else for(int col=0;col<width;col++) {
                                            int k=offset+col;
                                            if(px[k]!=previous[k])region[row*width+col]=px[k];
                                        }
                                    }
                                }
                            }
                            previous=px;
                            byte[] data=new byte[region.Length];
                            bool exact;
                            var palette=Quantize(region,data,transparent,colors,out exact);
                            if(!exact)requantized=true;
                            int bits=1;while((1<<bits)<palette.Count)bits++;
                            w.Write(new byte[]{33,249,4,(byte)((alpha?8:4)+(transparent?1:0))});
                            w.Write((ushort)plan[i].Delay);
                            w.Write(new byte[]{0,0,44});
                            w.Write((ushort)x);w.Write((ushort)y);
                            w.Write((ushort)width);w.Write((ushort)height);w.Write((byte)(128+bits-1));
                            for(int j=0;j<(1<<bits);j++) {
                                int c=j<palette.Count?palette[j]:0;
                                w.Write((byte)(c>>16));w.Write((byte)(c>>8));w.Write((byte)c);
                            }
                            Compress(w,data,Math.Max(2,bits));
                            int pc=(i+1)*100/count;
                            if(pc!=last){report(pc);last=pc;}
                            if(e.Banner && file.Position>MaxBanner) {
                                estimate=(double)file.Position*count/(i+1);
                                break;
                            }
                        }
                        w.Write((byte)59);
                    }
                }
            }
            cancel.ThrowIfCancellationRequested();
            long size=new FileInfo(tmp).Length;
            if(png>=0||!e.Banner||size<=MaxBanner)break;
            if(++attempt>12 || used<=2)throw new IOException("Не удалось уложиться в 10 МБ. Укоротите фрагмент.");
            report(-attempt);
            if(colors>128)colors=128;
            else if(colors>64)colors=64;
            else {
                int forward=e.Ping?(used+2)/2:used;
                limit=Math.Max(2,(int)(forward*Math.Min(.8,.92*MaxBanner/Math.Max(size,estimate))));
            }
            }
            if(png<0 && e.Original(m)) {
                var info=new FileInfo(m.Path);
                if(info.Exists&&info.Length==m.OriginalSize&&info.LastWriteTimeUtc==m.OriginalTime&&(requantized||info.Length<=new FileInfo(tmp).Length)){
                    File.Copy(m.Path,tmp,true);original=true;
                }
            }
            cancel.ThrowIfCancellationRequested();
            if(File.Exists(path))File.Replace(tmp,path,null);
            else File.Move(tmp,path);
            long bytes=new FileInfo(path).Length;
            string detail=bytes<1000000?(bytes/1000.0).ToString("0.#")+" КБ":(bytes/1000000.0).ToString("0.##")+" МБ";
            if(png<0){
                detail+="   ·   "+e.OutW+" × "+e.OutH+"   ·   Кадров "+used;
                if(original)detail+="\nСохранена точная копия оригинала без потери качества.";
                else if(e.Original(m)&&m.OriginalSize>bytes)detail+="\nЭкономия "+(1-(double)bytes/m.OriginalSize).ToString("0.#%")+" без изменения изображения.";
                if(requantized&&!original&&e.Colors==256&&attempt==0)detail+="\nЦвета адаптированы к палитре GIF.";
                if(attempt>0) detail+="\nДля лимита Discord выбрано до "+colors+" цветов."+(limit>0?" Частота кадров снижена.":"");
            }
            return detail;
        } finally {if(File.Exists(tmp))File.Delete(tmp);}
    }
}
