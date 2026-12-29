from PIL import Image,ImageChops,ImageSequence
for n in ['alpha','noise','demo']:
    src=Image.open(n+'.gif')
    out=Image.open(n+'-out.gif')
    def pixels(im):
        rgba=im.convert('RGBA')
        return Image.alpha_composite(Image.new('RGBA',im.size),rgba)
    ref=[(pixels(i),i.info.get('duration') or 100) for i in ImageSequence.Iterator(src)]
    assert len(ref)==out.n_frames
    assert src.info.get('loop')==out.info.get('loop')
    for num,i in enumerate(ImageSequence.Iterator(out)):
        if pixels(i).tobytes()!=ref[num][0].tobytes():
            print(n,num,ImageChops.difference(pixels(i),ref[num][0]).getbbox(alpha_only=False))
        assert i.info['duration']==ref[num][1]
    sub=Image.open(n+'-crop.gif')
    order=[5,4,3,2,1] if len(ref)>1 else [0]
    assert len(order)==sub.n_frames
    for num,i in enumerate(ImageSequence.Iterator(sub)):
        frame,time=ref[order[num]]
        target=frame.crop((4,5,48,35)).transpose(Image.Transpose.TRANSPOSE)
        assert i.info['duration']==round(time/20)*10
        assert target.tobytes()==pixels(i).tobytes(), (n,num)
    big=Image.open(n+'-big.gif')
    assert big.size==(60,88)
    for i in ImageSequence.Iterator(big): i.load()
    assert Image.open(n+'.png').size==(60,88)
    print(n, 'checked',len(ref))
