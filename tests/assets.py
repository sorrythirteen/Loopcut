from PIL import Image,ImageDraw,ImageFont
import random, math
from math import sin,cos,pi
icon=Image.new("RGBA",(512,512))
d=ImageDraw.Draw(icon)
d.rounded_rectangle((4,4,507,507),radius=138,fill="#C0F785")
color="#192217"
d.arc((74,74,438,438),9,327,fill=color,width=43)
d.line([(412,82),(412,175),(314,175)],fill=color,width=42,joint="curve")
d.polygon([(209,166),(209,346),(354,256)],fill=color)
icon.save("loopcut.ico",sizes=[(i,i) for i in [16,24,32,48,64,128,256]])
w,h=640,360
def frame(a):
    im=Image.new("RGB",(w,h))
    g=ImageDraw.Draw(im)
    for y in range(h):
        f=min(1,y/219)
        c=tuple(int(x+(z-x)*f) for x,z in zip((86,78,176),(255,169,143)))
        g.line((0,y,w,y),fill=c)
    random.seed(421)
    for i in range(72):
        x,y=random.randrange(w),random.randrange(135)
        v=1+int(sin(a+i)>.75)
        g.line((x-v,y,x+v,y),fill="#FFD3CD")
        g.line((x,y-v,x,y+v),fill="#FFD3CD")
    g.ellipse((391,79,529,217),fill="#FFE29A")
    for x,y,z in [(90,106,38),(285,88,19),(527,122,41),(371,154,29),(612,61,23)]:
        x+=int(sin(a+y)*8)
        g.rounded_rectangle((x-z,y,x+z,y+4),2,fill="#FFC0A9")
        g.rounded_rectangle((x-z*.6,y-4,x+z*.45,y+3),3,fill="#FFC0A9")
    for i,col in enumerate(["#B66388","#804F8A","#513D79","#342D5C"]):
        pts=[(0,h)]
        for x in range(-20,701,22):
            y=int(202+20*i+38*sin(x*.016+i)*sin(.006*x+1.1*i)+12*sin(.035*x+3*i)+random.uniform(-7,7))
            pts.append((x,y))
        g.polygon(pts+[(w,h)],fill=col)
    g.rectangle((0,250,w,h),fill="#765D9A")
    for i in range(84):
        y=random.randrange(252,h)
        x=int(460+(y-250)*random.uniform(-1.25,1.25)+18*sin(a+i))
        g.line((x,y,x+random.randrange(5,32),y),fill=random.choice(["#FDB394","#E78D9B","#CD83A1"]),width=2)
    for j,c in enumerate(["#433664","#252449","#191B39"]):
        for x in range(0,w,3):
            y=int(308+24*j-0.31*abs(x-350)+22*sin(.014*x+1.7*j))
            g.line((x,y,x,360),fill=c,width=4)
            if random.random()<.35:
                s=random.randrange(12,40)+j*9
                for l in range(3):
                    r=int(s*(.09+.04*l))
                    g.polygon([(x,y-s+l*s*.21),(x-r,y-s*.48+l*s*.27),(x+r,y-s*.48+l*s*.27)],fill=c)
    x=207+int(9*cos(a));y=108+int(13*sin(a))
    for k in [-1,1]:
        g.line((x+18*k,y+47,x+8*k,y+71),fill="#472544",width=2)
    g.rounded_rectangle((x-10,y+65,x+10,y+78),3,fill="#482745")
    g.rectangle((x-11,y+65,x+11,y+69),fill="#FD9562")
    for r,c in [(52,"#962F58"),(46,"#F86754"),(34,"#FFCA7D"),(15,"#F75647")]:
        g.ellipse((x-r,y-52,x+r,y+38),fill=c)
        g.polygon([(x-r,y-7),(x-r*.79,y+22),(x-r*.23,y+55),(x+r*.23,y+55),(x+r*.79,y+22),(x+r,y-7)],fill=c)
    g.rounded_rectangle((x-13,y+52,x+13,y+57),2,fill="#6E2C49")
    return im
frames=[frame(i*pi/20) for i in range(40)]
frames[0].save("demo.gif",save_all=True,append_images=frames[1:],disposal=1,loop=0,duration=80,optimize=True)
random.seed(6)
t=Image.new("P",(260,230))
t.putpalette([random.randrange(256) for i in range(768)])
t.putdata([random.randrange(256) for i in range(260*230)])
t.save("noise.gif",interlace=True)
seq=[]
for i in range(8):
    im=Image.new("RGBA",(96,65))
    g=ImageDraw.Draw(im)
    g.ellipse((i*9,2*i,22+i*9,22+2*i),fill="#55B1FF")
    g.rectangle((14,38,20,45),fill="#FF3300")
    seq.append(im)
seq[0].save("alpha.gif",save_all=True,append_images=seq[1:],duration=[50,150,30,100,80,40,90,110],disposal=[2,2,3,1,2,2,3,2],loop=2)
