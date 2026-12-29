from PIL import Image,ImageSequence
from pathlib import Path
def load(n):
    im=Image.open(n+".gif")
    return [i.convert("RGBA") for i in ImageSequence.Iterator(im)]
ref=load("demo")
for file,indices in [('ping',[0,1,2,3,2,1]),('backping',[3,2,1,0,1,2])]:
    frames=load(file)
    assert len(frames)==len(indices)
    for i,idx in enumerate(indices):assert frames[i].tobytes()==ref[idx].tobytes(),(i,idx)
def timing(n,count,total):
    imgs=load(n)
    t=sum(im.info["duration"] for im in imgs)
    print(n, imgs[0].size,len(imgs),t)
    assert not count or len(imgs)==count
    assert t==total
timing('rate',48,3200)
timing('banner',10,800)
timing('heavy',None,5500)
for n in ['banner','heavy']:
    assert Path(n+'.gif').stat().st_size<=10000000 and Image.open(n+'.gif').size==(600,240)
for n in ['reduced','key']:
    imgs=load(n)
    assert len(imgs)==4
    for i,im in enumerate(imgs):
        assert im.getpixel((1,1))[3]==0
        assert im.getpixel((1,359))[3]==255
        if n=='reduced':assert len(im.getcolors(33))<=32
        if n=='key':
            key=ref[0].getpixel((1,1))
            for orig,actual in zip(ref[i].getdata(),im.getdata()):
                if orig==key:assert actual[3]==0
                else: assert orig==actual
for ext in ['mp4','mkv','avi','mov','webm','wmv']:
    if Path(ext+'.gif').exists():timing(ext,12,1000)
print("passed")
