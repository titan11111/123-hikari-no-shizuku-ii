# Concept/boss_poses/*.png → 切り抜き・縮小して Resources/BossPoses/*.bytes と軸(pivot.txt)
import numpy as np, os
from PIL import Image
src,dst='Concept/boss_poses/','Project/Assets/Resources/BossPoses/'; os.makedirs(dst,exist_ok=True)
H={'warden':82,'vampire':84,'dino':122,'seraph':104,'guardian':108,'reaper':108,'cultist':102}
def load(n):
    a=np.array(Image.open(src+n+'.png').convert('RGBA')).astype(np.float32)
    r,g,b=a[...,0],a[...,1],a[...,2]
    k=((np.minimum(r,b)-g)>80)&(r>130)&(b>130)
    a[...,3]=np.where(k,0,255)
    a[...,:3]*=(a[...,3:4]/255)
    im=Image.fromarray(a.astype(np.uint8),'RGBA'); return im.crop(im.getchannel('A').getbbox())
lines=[]; sheet=Image.new('RGBA',(4*190,7*140),(60,60,70,255))
for row,(boss,h) in enumerate(H.items()):
    k=h/load(boss+'_idle').height
    for col,pose in enumerate(('idle','wind','hit')+(('walk',) if boss=='dino' else ())):
        im=load(f'{boss}_{pose}')
        o=np.dstack([np.array(c.resize((max(1,round(im.width*k)),max(1,round(im.height*k))),Image.LANCZOS)) for c in im.split()]).astype(np.float32)
        al=o[...,3:4]/255
        rgb=np.clip(o[...,:3]/np.maximum(al,1e-3),0,255)
        out=Image.fromarray(np.dstack([rgb,np.where(o[...,3]>120,255,0)]).astype(np.uint8),'RGBA')
        out.save(f'{dst}{boss}_{pose}.bytes','PNG')
        A=np.array(out)[...,3]>0
        xs=np.nonzero(A[int(out.height*.85):])[1]
        lines.append(f'{boss}_{pose} {np.median(xs)/out.width:.3f}')
        sheet.alpha_composite(out.crop((0,0,min(190,out.width),min(140,out.height))),(col*190,row*140+max(0,140-out.height)))
open(dst+'pivot.txt','w').write('\n'.join(lines)+'\n')
sheet.resize((sheet.width*2,sheet.height*2),Image.NEAREST).save('Shots/poses.png')
