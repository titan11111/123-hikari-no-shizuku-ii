import numpy as np
from PIL import Image
src='Concept/title_parts/'; dst='Project/Assets/Resources/Title/'
import os; os.makedirs(dst,exist_ok=True)
def key(n):
    a=np.array(Image.open(src+n+'.png').convert('RGBA'))
    r,g,b=[a[...,i].astype(int) for i in range(3)]
    k=((np.minimum(r,b)-g)>80)&(r>130)&(b>130)
    a[k]=0
    return Image.fromarray(a,'RGBA')
bg=Image.open(src+'bg.png').convert('RGB'); bg.resize((1672,941),Image.LANCZOS).save(dst+'bg.bytes','PNG'); print('bg',bg.size)
for n in ('logo','start','statue'):   # drop は見本から直接切り抜いた物を使う
    im=key(n); box=im.getchannel('A').getbbox(); im=im.crop(box); im.save(dst+n+'.bytes','PNG'); print(n,im.size,box)
f=key('frame'); print('frame',f.size,f.getchannel('A').getbbox()); f.crop(f.getchannel('A').getbbox()).resize((1672,941),Image.NEAREST).save(dst+'frame.bytes','PNG')
# 見本の座標(中心x,中心y,幅)に合わせて重ねた確認画像
c=Image.open(dst+'bg.bytes').convert('RGBA')
def put(n,cx,cy,w):
    im=Image.open(dst+n+'.bytes').convert('RGBA'); h=round(im.height*w/im.width); im=im.resize((w,h),Image.LANCZOS); c.alpha_composite(im,(cx-w//2,cy-h//2))
put('statue',258,288,200); put('logo',836,202,970); put('drop',836,500,66); put('start',836,722,720)
c.alpha_composite(Image.open(dst+'frame.bytes').convert('RGBA'))
c.save('Shots/title_mock.png')
