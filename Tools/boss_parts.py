# Concept/boss_parts/*.png (マゼンタ背景) → 切り抜き・縮小して Resources/BossParts/*.bytes
import numpy as np
from PIL import Image
src, dst = 'Concept/boss_parts/', 'Project/Assets/Resources/BossParts/'
# (軸, 大きさpx)  h=高さ指定 w=幅指定
SIZE = {'warden_body':('h',76),'warden_flail':('h',52),'vampire_body':('h',80),'vampire_wing':('h',66),
 'egg_shell':('h',46),'dino_body':('w',124),'dino_leg':('h',44),'seraph_body':('h',96),'seraph_wing':('h',60),'seraph_halo':('h',38),
 'guardian_body':('h',104),'guardian_arm':('h',66),'reaper_body':('h',84),'reaper_scythe':('h',108),'cultist_body':('h',96)}
for n,(axis,v) in SIZE.items():
    a = np.array(Image.open(src+n+'.png').convert('RGBA')).astype(np.float32)
    r,g,b = a[...,0],a[...,1],a[...,2]
    mag = np.minimum(r,b)-g
    key = (mag>90)&(r>150)&(b>150)
    a[...,3] = np.where(key,0,a[...,3])
    spill = (~key)&(mag>40)&(r>120)&(b>120)   # 縁のにじみ
    a[...,3] = np.where(spill,0,a[...,3])
    # 縮小は乗算アルファで(縁がピンクにならないように)
    al = a[...,3:4]/255
    pm = np.dstack([a[...,:3]*al, a[...,3]]).astype(np.uint8)
    im = Image.fromarray(pm,'RGBA')
    im = im.crop(im.getchannel('A').getbbox())
    k = v/(im.height if axis=='h' else im.width)
    chans = [c.resize((max(1,round(im.width*k)),max(1,round(im.height*k))),Image.LANCZOS) for c in im.split()]
    o = np.dstack([np.array(c) for c in chans]).astype(np.float32)
    al = o[...,3:4]/255
    rgb = np.clip(o[...,:3]/np.maximum(al,1e-3),0,255)
    out = np.dstack([rgb, np.where(o[...,3]>120,255,0)]).astype(np.uint8)
    out = Image.fromarray(out,'RGBA')
    out.save(dst+n+'.bytes','PNG')
    print(n,out.size)
