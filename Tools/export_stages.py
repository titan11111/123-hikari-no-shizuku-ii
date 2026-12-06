import json
from playwright.sync_api import sync_playwright
out='/tmp/t/export'
with sync_playwright() as p:
    b=p.chromium.launch(); pg=b.new_page(viewport={'width':960,'height':600}); err=[]
    pg.on('pageerror',lambda e:err.append(str(e)))
    pg.route('**/*',lambda r:r.continue_() if r.request.url.startswith('file:') else r.abort())
    pg.goto('file:///mnt/user-data/uploads/TitanUnity100/Days/day121/HTML/index.html'); pg.wait_for_timeout(1500)
    pg.evaluate("__SV.startGame(false)"); pg.wait_for_timeout(500)
    for n in range(1,8):
        try:
            d=pg.evaluate("""(n)=>{__SV.enterStage(n);const S=STG[n],T0=T,w=Math.round(LW/T),h=Math.round(LH/T);
              const grid=[];for(let y=0;y<h;y++){const r=[];for(let x=0;x<w;x++)r.push(tileAt(x,y));grid.push(r);}
              const pick=o=>{const r={};for(const k in o){const v=o[k];if(['number','string','boolean'].includes(typeof v))r[k]=v;}return r;};
              const safe=f=>{try{return f()}catch(e){return null}};
              return {stage:n,name:S.name,theme:S.theme,boss:S.boss,music:S.music,bossMusic:S.bossMusic,arena:S.arena,tile:T0,w,h,start:[G.startX,G.startY],
               grid,rows:safe(()=>S.rows()),signs:safe(()=>S.signs()),gifts:S.gifts||null,relics:S.relics||null,
               enemies:__SV.E.map(pick),checkpoints:safe(()=>CPS.map(pick)),gates:safe(()=>GATES.map(pick))}}""",n)
            json.dump(d,open(f'{out}/stage{n}.json','w'),ensure_ascii=False)
            print(n,d['name'],d['theme'],d['boss'],f"{d['w']}x{d['h']}",'enemies',len(d['enemies']),sorted({e['t'] for e in d['enemies']}),'cp',len(d['checkpoints'] or []),'tiles',sorted({t for r in d['grid'] for t in r},key=str))
            pg.wait_for_timeout(2600); pg.screenshot(path=f'{out}/stage{n}.png')
        except Exception as e: print(n,'ERR',str(e)[:300])
    print(err[:3]); b.close()
