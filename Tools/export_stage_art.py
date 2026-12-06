#!/usr/bin/env python3
"""HTML版から指定した面の地形・背景・装飾・データを書き出す。使い方: python3 export_stage_art.py 2 [出力先Assets]"""
import json, sys
from pathlib import Path
from playwright.sync_api import sync_playwright
import export_assets as E

N = int(sys.argv[1])
if len(sys.argv) > 2: E.ASSETS = Path(sys.argv[2])
if len(sys.argv) > 3: E.HTML = Path(sys.argv[3])
S = f'{N:02d}'

with sync_playwright() as p:
    browser, errors = p.chromium.launch(), []
    page = E.open_page(browser, errors)
    page.evaluate(f'loadStage({N}); window.glow = () => {{}}; window.glowP = () => {{}};')
    for name, test in (('terrain', 't => t !== 6'), ('breakable', 't => t === 6')):
        chunks = page.evaluate("""test => {
          const keep = eval(test), full = mkC(LW, LH), g = full.getContext('2d');
          const f = (x, y, w, h, c) => { g.fillStyle = c; g.fillRect(x, y, w, h); };
          for (let ty = 0; ty < NR; ty++) for (let tx = 0; tx < NC; tx++) if (keep(tileAt(tx, ty))) paintTile(f, tx, ty);
          const out = [];
          for (let x = 0; x < LW; x += 512) {
            const w = Math.min(512, LW - x), c = mkC(w, LH);
            c.getContext('2d').drawImage(full, x, 0, w, LH, 0, 0, w, LH);
            const used = c.getContext('2d').getImageData(0, 0, w, LH).data.some((v, i) => i % 4 === 3 && v);
            out.push(used ? c.toDataURL('image/png') : null);
          }
          return out; }""", test)
        for i, url in enumerate(chunks):
            if url: E.save_url(f'Art/Stage{S}/{name}_{i:02d}.png', url)
    bgs = page.evaluate('BG.map(c => c.toDataURL("image/png"))')
    for i, url in enumerate(bgs): E.save_url(f'Art/Stage{S}/bg_{i}.png', url)
    page.evaluate("pl = { x: -9999, y: -9999, w: 12, h: 11 }; G.t = 0;")
    kinds = page.evaluate('[...new Set(DECO.map(d => d.k))]')
    for kind in kinds:
        url = page.evaluate("""kind => __render(96, 96, () => {
          const saved = DECO; DECO = [{ k: kind, x: 40, y: 80 }]; drawDeco(0); DECO = saved; })""", kind)
        E.save_url(f'Art/Stage{S}/deco_{kind}.png', url)
    stage = page.evaluate("""n => { const s = STG[n]; return {
      rows: s.rows(), signs: s.signs(), gifts: s.gifts, arena: s.arena, trialX: s.trialX || 0,
      relics: s.relics, deco: DECO, lamps: LAMPS, tileCodes: TI, chests: s.chests, drops: s.drops,
      music: s.music, bossMusic: s.bossMusic, boss: s.boss }; }""", N)
    E.save_text(f'Data/stage{S}.txt', '\n'.join(stage.pop('rows')) + '\n')
    E.save_text(f'Data/stage{S}.json', json.dumps(stage, ensure_ascii=False, indent=1))
    print('bg', len(bgs), 'deco', kinds, 'arena', stage['arena'], 'errors', errors[:3])
    browser.close()
