import re,sys,glob,subprocess
SK=glob.glob('/root/.claude/skills/synced/*/mml-bgm-forge')[0]
sys.path.insert(0,SK+'/scripts'); import mml_bgm
# 長さ(拍) -> MML
LEN={4:'1',3:'2.',2:'2',1.5:'4.',1:'4',.75:'8.',.5:'8',.25:'16'}
def n(tok,beats=None):
    name,b=tok.split(':'); b=float(b)
    if name=='R': return 'R'+LEN[b]
    m=re.match(r'([A-G][+-]?)(\d)',name); return f'O{m[2]}{m[1]}{LEN[b]}'
def line(bars,beats,shift=0):
    out=[]
    for bar in bars:
        toks=bar.split(); assert abs(sum(float(t.split(':')[1]) for t in toks)-beats)<1e-6,(bar,beats)
        out.append(' '.join(n(re.sub(r'(\d):',lambda m:str(int(m[1])+shift)+':',t,1)) for t in toks))
    return ' | '.join(out)
CH={}
for root,i in zip(['C','C+','D','D+','E','F','F+','G','G+','A','A+','B'],range(12)): CH[root]=i
NAMES=['C','C+','D','D+','E','F','F+','G','G+','A','A+','B']
def tones(ch):
    m=re.match(r'([A-G]\+?)(m|dim)?$',ch); r=CH[m[1]]; iv={'m':(0,3,7),'dim':(0,3,6),None:(0,4,7)}[m[2]]
    return [NAMES[(r+x)%12] for x in iv], NAMES[r]
def bass(prog,style,beats):
    out=[]
    for c in prog:
        (a,b,f),r=tones(c)
        out.append({'long':f'O2{r}{LEN[beats]}',
          'half':f'O2{r}2 {f}2',
          'walk':f'O2{r}4 {r}4 {f}4 {b}4',
          'drive':f'O2L8 {r}{r}O3{r}O2{r} {r}{r}O3{r}O2{r}',
          'gallop':f'O2L8 {r}R16{r}16 {r}{r} {r}R16{r}16 O3{r}O2{f}',
          'stomp':f'O2L4 {r} R8 {r}8 {f} {r}8{r}8',
          'waltz':f'O2{r}4 O3{f}4 {f}4',
          'pulse':f'O2L4 {r} R {r} R'}[style])
    return ' | '.join(out)
def pads(prog,beats,k,octv=4):
    return ' | '.join(f'O{octv}{tones(c)[0][k]}{LEN[beats]}' for c in prog)
def arp(prog,beats):
    out=[]
    for c in prog:
        a,b,f=tones(c)[0]; seq=[a,b,f,b]*4
        out.append('O5L8 '+''.join(seq[:int(beats*2)]))
    return ' | '.join(out)
DR={'none':None,
 'march':'@6C4 @7C8C8 @6C4 @7C4','rock':'@6C8@6C8@7C4@6C8@6C8@7C4','stomp':'@6C4 R8 @6C8 @7C4 @6C8@6C8',
 'half':'@6C2 @7C2','waltz':'@6C4 @7C8R8 @7C8R8','toll':'@6C4 R4 R2','rush':'@6C8@7C8@6C8@7C8@6C8@6C8@7C8@7C8'}
FILL={4:'@6C8@7C16C16C16C16C16C16 @7C16C16C16C16 @6C4',3:'@7C16C16C16C16 C16C16C16C16 @6C4'}
def song(name,title,bpm,wet,prog,mel,beats=4,bs='long',lead=(2,55),dr='none',hat=None,bell=False,ar=False,padv=30,shift2=1,counter=True):
    assert len(prog)==len(mel)==8
    s=[f'#! wet={wet}',f'# {title}',
     f'bass pan=0: T{bpm} @0 V{60 if bs in("long","half") else 66} Q{8 if bs in("long","half") else 6} {bass(prog,bs,beats)} | {bass(prog,bs,beats)}']
    for k,(pan,v) in enumerate(((-.4,padv),(.4,padv-4),(0,padv-8))):
        s.append(f'pad{k} pan={pan}: @4 V{v} Q8 {pads(prog,beats,k,4 if k else 3)} | {pads(prog,beats,k,4 if k else 3)}')
    tone,v=lead
    s.append(f'lead pan=0.15: @{tone} V{v} Q7 {line(mel,beats)} | {line(mel,beats,shift2 if tone!=5 else 0)}')
    if counter:
        s.append('counter pan=-0.2: @5 V%d Q8 '%24+' | '.join(['R'+LEN[beats]]*8)+' | '+pads(prog,beats,2,4))
    if ar:
        s.append(f'arp pan=-0.55: @2 V20 Q4 {arp(prog,beats)} | {arp(prog,beats)}')
    if bell:
        s.append('bell pan=0.5: @5 V34 Q8 '+' | '.join([f'O4{tones(prog[i])[1]}{LEN[beats]}' if i%4==0 else 'R'+LEN[beats] for i in range(8)]*2))
    if DR[dr]:
        bars=[DR[dr]]*7+[FILL[beats]]
        s.append(f'drum pan=0: V{52 if bpm<120 else 66} Q8 '+' | '.join(bars*2))
    if hat=='tick':
        s.append('hat pan=0.45: @3 V16 Q1 O7 L4 '+' | '.join(['C'*int(beats)]*16))
    elif hat=='8':
        s.append('hat pan=0.45: @3 V15 Q2 O7 L8 '+' | '.join(['C'*int(beats*2)]*16))
    open(f'bgm/{name}.mml','w').write('\n'.join(s)+'\n')
    # 全パートの長さがそろっているか確認
    lens={t['name']:round(mml_bgm.events(t['mml'],bpm)[1],3) for t in mml_bgm.parse('\n'.join(s))}
    assert len(set(lens.values()))==1,(name,lens)

B=lambda *a:list(a)
song('stage1','1面 忘却の地下牢: ニ短調・重く静か。しずくのような鐘',84,.45,B('Dm','Dm','A+','A','Gm','Dm','A+','A'),
 B('R:1 A4:1 G4:.5 F4:.5 E4:1','D4:3 R:1','F4:1 D4:1 A+3:2','C+4:3 R:1','R:1 G4:1 A4:.5 A+4:.5 A4:1','F4:2 D4:2','D4:1 F4:1 A+4:1 A4:1','E4:4'),bell=True,hat=None,dr='toll')
song('boss1','1面ボス 鉄仮面の番人: ホ短調・鎖のような重い刻み',132,.25,B('Em','Em','F','Em','C','Am','B','B'),
 B('E4:1 E4:.5 G4:.5 B4:1 A4:.5 G4:.5','F+4:1.5 G4:.5 E4:2','F4:1 A4:1 C5:1 A4:1','B4:2 G4:1 E4:1','G4:1 C5:1 E5:1 D5:.5 C5:.5','A4:1.5 B4:.5 C5:2','B4:1 D+5:1 F+5:1 D+5:1','B4:3 R:1'),bs='stomp',lead=(1,44),dr='stomp')
song('stage2','2面 蒼月の礼拝堂: ハ短調・冷たいオルガンの祈り',72,.55,B('Cm','G+','Fm','G','Cm','D+','Fm','G'),
 B('G4:2 D+4:1 D4:1','C4:2 D+4:2','F4:1.5 G4:.5 G+4:2','G4:3 R:1','C5:2 A+4:1 G+4:1','G4:2 A+4:2','G+4:1 G4:1 F4:1 D+4:1','D4:4'),ar=True,padv=36,counter=False)
song('boss2','2面ボス 蒼炎の吸血魔: ト短調・血のワルツ',168,.32,B('Gm','Gm','Cm','D','Gm','D+','Cm','D'),
 B('D5:2 A+4:1','G4:1 A+4:1 D5:1','D+5:2 C5:1','A4:1 F+4:1 D4:1','G5:1.5 F5:.5 D5:1','D+5:1 A+4:1 G4:1','C5:1 D+5:1 G5:1','F+5:3'),beats=3,bs='waltz',lead=(2,55),dr='waltz')
song('stage3','3面 奇想の地獄: ホ短調フリギア・ねじれた明るさ',104,.35,B('Em','F','Em','F','Am','G','F','Em'),
 B('E4:.5 F4:.5 G4:1 F4:.5 E4:.5 B3:1','C4:1.5 F4:.5 A4:2','B4:.5 A+4:.5 B4:1 G4:1 E4:1','F4:1 A4:.5 C5:.5 B4:2','C5:1 A4:.5 E4:.5 A4:1 C5:1','D5:1.5 B4:.5 G4:2','A4:.5 G4:.5 F4:1 C5:1 A4:1','E4:3 R:1'),bs='walk',lead=(1,38),dr='march')
song('boss3','3面ボス 奇想の巨卵: 嬰ヘ短調・骨の足音',138,.28,B('F+m','F+m','G','F+m','D','Bm','G','C+'),
 B('F+4:1 R:.5 F+4:.5 A4:1 G+4:1','F+4:2 C+4:2','G4:1 B4:1 D5:1 B4:1','C+5:3 R:1','D5:1 A4:1 F+4:1 A4:1','B4:1.5 C+5:.5 D5:2','D5:.5 C+5:.5 B4:1 G4:1 B4:1','C+5:2 F4:2'),bs='gallop',lead=(1,42),dr='stomp',hat='8')
song('stage4','4面 天球の階梯: ロ短調・星空の鐘と光',66,.62,B('Bm','G','D','A','Em','Bm','G','F+'),
 B('F+4:2 B4:2','D5:3 B4:1','A4:2 F+4:2','E4:2 C+5:2','B4:1 G4:1 E5:2','D5:2 F+5:2','D5:1.5 C+5:.5 B4:2','A+4:4'),lead=(5,46),ar=True,padv=28,counter=False)
song('boss4','4面ボス 熾天使: ニ短調・容赦ない聖歌',140,.45,B('Dm','C','A+','A','Dm','F','Gm','A'),
 B('D5:3 F5:1','E5:2 C5:2','D5:2 F5:1 A+4:1','C+5:4','F5:2 A5:2','G5:1 F5:1 C5:2','A+4:1 D5:1 G5:2','E5:2 A5:2'),bs='drive',lead=(4,50),dr='half',ar=True,shift2=0,padv=32,bell=True,counter=False)
song('stage5','5面 薄明の国: イ短調・止まった夕暮れ',70,.58,B('Am','F','C','G','Am','Dm','F','E'),
 B('E4:3 R:1','R:1 C4:1 F4:2','E4:2 G4:2','D4:3 R:1','R:1 A4:1 C5:1 B4:1','A4:2 F4:2','R:2 C5:1 A4:1','G+4:4'),lead=(2,50),padv=32,bell=True)
song('boss5','5面ボス 黄昏の守護機: ハ短調・巨大な歯車と地響き',112,.3,B('Cm','Cm','C+','Cm','G+','Fm','C+','G'),
 B('C4:2 G4:2','D+4:1 D4:1 C4:2','C+4:2 F4:2','G4:3 R:1','C5:2 D+5:2','C5:1 G+4:1 F4:2','F4:1 G+4:1 C+5:2','B4:2 G4:2'),bs='stomp',lead=(1,40),dr='march',hat='tick',padv=34)
song('stage6','6面 折り紙の黒き森: ヘ短調・角ばった足取り',90,.5,B('Fm','Fm','C+','C','A+m','Fm','C+','C'),
 B('F4:.5 R:.5 C5:.5 R:.5 G+4:1 G4:1','F4:2 R:2','C+5:.5 R:.5 C5:.5 R:.5 G+4:2','E4:3 R:1','A+4:.5 R:.5 C+5:.5 R:.5 F5:2','C5:1 G+4:1 F4:2','F4:1 G+4:1 C+5:1 C5:1','G4:4'),bs='pulse',lead=(2,52),bell=True,hat='tick')
song('boss6','6面ボス 嗤う刈り手: 嬰ハ短調・笑い声のような半音',162,.25,B('C+m','C+m','D','C+m','A','F+m','D','G+'),
 B('G+4:.5 G4:.5 G+4:1 C+5:.5 C5:.5 C+5:1','E5:.5 D+5:.5 C+5:1 G+4:2','D5:.5 C+5:.5 D5:1 A4:1 F+4:1','E5:1.5 D+5:.5 C+5:2','E5:1 C+5:1 A4:1 E5:1','F+5:.5 E5:.5 C+5:1 A4:2','D5:1 F+5:1 A5:1 F+5:1','G+5:.5 G5:.5 F+5:.5 F5:.5 D+5:2'),bs='gallop',lead=(1,40),dr='rock',hat='8',shift2=0)
song('stage7','7面 時の止まった教会: ニ短調・秒針とオルガン、赤い月',60,.6,B('Dm','Gm','Dm','A','A+','Gm','D+','A'),
 B('A4:4','A+4:2 D5:2','A4:3 F4:1','E4:4','F4:2 D5:2','D5:1 C5:1 A+4:2','G4:2 A+4:2','A4:2 C+4:2'),lead=(4,40),hat='tick',bell=True,shift2=0,padv=34,counter=False)
song('boss7','7面ボス 教祖: ニ短調・全楽器の最終決戦',160,.3,B('Dm','A+','Gm','A','Dm','C','D+','A'),
 B('D5:1 A4:.5 D5:.5 F5:1 E5:.5 D5:.5','F5:1.5 D5:.5 A+4:2','G4:1 A+4:1 D5:1 G5:1','E5:2 C+5:1 A4:1','A5:1.5 G5:.5 F5:1 D5:1','E5:1 G5:1 C5:2','A+4:1 D+5:1 G5:1 A+5:1','A5:3 R:1'),bs='drive',lead=(1,44),dr='rush',hat='8',ar=True,bell=True,shift2=0)
for f in sorted(glob.glob('bgm/*.mml')):
    w=f[:-4]+'.wav'
    mml_bgm.main(f,w)
    subprocess.run(['ffmpeg','-y','-loglevel','error','-i',w,'-c:a','libvorbis','-q:a','5',f[:-4]+'.ogg'],check=True)
