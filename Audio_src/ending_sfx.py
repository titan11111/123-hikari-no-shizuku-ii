# エンディング(赤い月が割れる)の効果音を自作する。numpyのみ。
import numpy as np, wave, os
SR=44100; rng=np.random.default_rng(7)
out=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','Project','Assets','Resources','Ending')
t=lambda d: np.arange(int(SR*d))/SR
noise=lambda n: rng.uniform(-1,1,n)
def lp(x,k): return np.convolve(x,np.ones(k)/k,'same')
def echo(x,d=.09,g=.45,n=6):
    y=np.concatenate([x,np.zeros(int(SR*d*n))]); s=int(SR*d)
    for i in range(1,n+1): y[i*s:i*s+len(x)]+=x*g**i
    return y
def save(name,x,peak=.8):
    f=min(len(x),int(SR*.02)); x[-f:]*=np.linspace(1,0,f)
    x=x/np.abs(x).max()*peak
    with wave.open(os.path.join(out,name+'.wav'),'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x*32767).astype('<i2').tobytes())
    print(name,round(len(x)/SR,2))
# ひび割れ: 短い破裂音の連なり
a=t(.5); x=np.zeros(len(a))
for at in (0,.03,.07,.15,.19):
    i=int(at*SR); n=len(a)-i; x[i:]+=np.diff(noise(n+1))*np.exp(-np.arange(n)/SR*60)
save('crack',echo(x,.07,.35,4),.6)
# 地鳴り: だんだん大きくなる
a=t(3.7); save('rumble',(lp(noise(len(a)),400)*8+np.sin(2*np.pi*(34*a+3*a*a)))*(a/3.7)**2,.7)
# 爆発: 低音の落下 + 轟き + ガラスの砕け
a=t(2.6); f=32+110*np.exp(-a*5)
x=np.sin(2*np.pi*np.cumsum(f)/SR)*np.exp(-a*2)*1.4+lp(noise(len(a)),30)*np.exp(-a*3)*3
for _ in range(90):
    i=int(rng.uniform(0,.7)*SR); n=int(.12*SR); b=np.arange(n)/SR
    x[i:i+n]+=np.sin(2*np.pi*rng.uniform(2200,7000)*b)*np.exp(-b*45)*rng.uniform(.05,.22)
save('burst',echo(x,.13,.4,5),.9)
# 波紋: 水のしずくのような響き
a=t(1.4); f=420+520*(1-np.exp(-a*14))
save('ripple',echo(np.sin(2*np.pi*np.cumsum(f)/SR)*np.exp(-a*5),.17,.5,6),.55)
# きらめきと和音: 本物の月が現れる
a=t(5.0); x=sum(np.sin(2*np.pi*f*a)+.5*np.sin(2*np.pi*f*1.004*a) for f in (293.66,369.99,440,587.33))*np.minimum(1,a/1.2)*np.exp(-a*.45)*.25
for k in range(26):
    i=int((.1+k*.13)*SR); n=int(.6*SR); b=np.arange(n)/SR
    x[i:i+n]+=np.sin(2*np.pi*rng.choice([1174.7,1480,1760,2349,2960])*b)*np.exp(-b*7)*.3
save('shine',echo(x,.19,.35,4),.6)
