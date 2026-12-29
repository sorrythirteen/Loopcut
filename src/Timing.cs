using System;
using System.Collections.Generic;
using System.IO;

struct Sample {
    public int Index,Delay;
    public Sample(int i,int t){Index=i;Delay=t;}
}
partial class Edit {
    public bool Ping,Banner,Keyed;
    public int Fps,Key,Tolerance=24,Colors=256;
    public bool Original(Movie m) {
        return !m.Video && m.Path!=null && Start==0 && End==m.Frames.Count-1 &&
            !Reverse&&!Ping&&!Banner&&!Keyed&&Colors==256&&Fps==0&&Scale==1&&Speed==1&&
            X==0&&Y==0&&W==m.W&&H==m.H&&Turns==0&&!Flip&&Filter==0&&Loop==m.Loop;
    }
    public List<Sample> Plan(Movie m,int limit) {
        int n=End-Start+1;
        var list=new List<Sample>(n);
        long total=0;
        for(int i=0;i<n;i++) {
            int k=Reverse?End-i:Start+i,t=Time(m.Frames[k]);
            list.Add(new Sample(k,t));total+=t;
        }
        int count=Fps==0?n:(int)Math.Min(20000,Math.Max(1,Math.Round(total*Fps/100.0)));
        if(n==1)count=1;
        if(Ping&&n>1)count=Math.Max(count,2);
        if(limit>0)count=Math.Min(count,Math.Max(2,limit));
        if((Fps!=0||count!=n)&&n>1){
            var output=new List<Sample>();
            int pos=0;long bound=list[0].Delay;
            for(int j=0;j<count;j++){
                long start=(long)Math.Round((double)j*total/count),end=(long)Math.Round((double)(j+1)*total/count);
                while(start>=bound && pos<n-1)bound+=list[++pos].Delay;
                if(j==count-1&&count>1)pos=n-1;
                int index=list[pos].Index,t=(int)Math.Min(65535,Math.Max(1,end-start));
                if(Ping && output.Count>0 && (index==Start||index==End) && output[output.Count-1].Index==index){
                    var last=output[output.Count-1];last.Delay=Math.Min(65535,last.Delay+t);output[output.Count-1]=last;
                } else output.Add(new Sample(index,t));
            }
            list=output;
        }
        if(Ping)for(int i=list.Count-2;i>0;i--)list.Add(list[i]);
        return list;
    }
}
