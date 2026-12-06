#!/usr/bin/env python3
"""HTML版の playerUpdate() を1コマずつ実行し、スライムの動きの正解データを記録する。

出力: Tools/motion_oracle.txt (C#版との照合に使う)。HTMLは読み取りのみ。
入力ビット: 左1 右2 上4 下8 ジャンプ16 ふわり32 / 64=そのコマ内で押して離したジャンプ
"""
import random
from pathlib import Path
from playwright.sync_api import sync_playwright

DAY = Path(__file__).resolve().parents[1]
HTML = DAY.parent / 'day121' / 'HTML' / 'index.html'
L, R, U, D, A, X, TAP = 1, 2, 4, 8, 16, 32, 64

SETUP = """() => {
  freshG(); loadSettings(); enterStage(1);
  E.length = 0; LOCKS = []; PLATS = []; boss = null; ch = null; tongue = null;
}"""

RUN = """([x, y, inputs]) => {
  pl = newBody(x, y, 12, 11); pl.dir = 1;
  G.floatG = 180; G.safe = null; G.cpX = x; G.cpY = y; G.state = 'play'; G.t = 0;
  for (const k of KEYS) K[k] = KP[k] = PR[k] = 0;
  return inputs.map(m => {
    K.l = m & 1 ? 1 : 0; K.r = m & 2 ? 1 : 0; K.u = m & 4 ? 1 : 0; K.d = m & 8 ? 1 : 0;
    K.a = m & 16 ? 1 : 0; K.x = m & 32 ? 1 : 0; PR.a = m & 64 ? 1 : 0;
    G.t++; G.hp = G.hpMax; playerUpdate(); animBody(pl); endInputFrame();
    return [m, pl.x, pl.y, pl.vx, pl.vy, pl.onG ? 1 : 0, pl.h, pl.mode === 'seep' ? 1 : 0, G.floatG, pl.sqx, pl.sqy];
  });
}"""


def hold(mask, n):
    return [mask] * n


def main():
    rng = random.Random(123)
    with sync_playwright() as p:
        browser = p.chromium.launch()
        page = browser.new_page()
        page.add_init_script('window.requestAnimationFrame = () => 0;')
        page.goto(HTML.as_uri())
        page.wait_for_function('typeof window.__SV === "object"')
        page.evaluate(SETUP)
        info = page.evaluate("""() => ({ sx: G.startX, sy: G.startY, nc: NC, nr: NR, map: Array.from(M),
          spots: (() => { const out = [];
            for (let tx = 2; tx < NC - 2; tx++) for (let ty = 2; ty < NR - 1; ty++)
              if (tileAt(tx, ty) === 0 && [1, 2, 8].includes(tileAt(tx, ty + 1))) out.push([tx, ty, tileAt(tx, ty + 1)]);
            return out; })() })""")

        sx, sy = info['sx'], info['sy']
        floors = [s for s in info['spots'] if s[2] == 1]
        ledges = [s for s in info['spots'] if s[2] == 2]
        grates = [s for s in info['spots'] if s[2] == 8]
        at = lambda s: (s[0] * 16 + 2, (s[1] + 1) * 16 - 11)
        start = (sx, sy)

        cases = [
            ('settle', start, hold(0, 30)),
            ('tap_jump', start, hold(0, 40) + [TAP] + hold(0, 60)),
            ('full_jump', start, hold(0, 40) + hold(A, 60) + hold(0, 20)),
            ('jump_cut6', start, hold(0, 40) + hold(A, 6) + hold(0, 50)),
            ('run_stop', start, hold(0, 40) + hold(R, 30) + hold(0, 20)),
            ('turn', start, hold(0, 40) + hold(R, 20) + hold(L, 25) + hold(0, 15)),
            ('run_jump', start, hold(0, 40) + hold(R, 10) + hold(R | A, 40) + hold(0, 30)),
            ('float', start, hold(0, 40) + hold(A, 18) + hold(A | X, 90) + hold(0, 30)),
            ('buffer', start, hold(0, 40) + hold(A, 20) + hold(0, 12) + [A] + hold(A, 30) + hold(0, 20)),
            ('seep', start, hold(0, 40) + hold(D, 20) + hold(D | R, 90) + hold(0, 20)),
        ]
        for i, s in enumerate(ledges[:6]):
            cases.append((f'ledge_drop{i}', at(s), hold(0, 40) + [D | A] + hold(D, 20) + hold(0, 40)))
            cases.append((f'ledge_walkoff{i}', at(s), hold(0, 40) + hold(R, 40) + hold(R | A, 30) + hold(0, 20)))
        for i, s in enumerate(grates[:3]):
            cases.append((f'grate_seep{i}', at(s), hold(0, 40) + hold(D, 40) + hold(0, 30)))
        # コヨーテ: 足場の端から歩き出し、離れた後のさまざまなタイミングで跳ぶ
        for delay in range(14, 40, 2):
            cases.append((f'coyote{delay}', at(ledges[0]), hold(0, 40) + hold(R, delay) + hold(R | A, 25) + hold(0, 20)))
        # 乱数入力: ステージ全域の床から
        spots = floors[::7] + ledges[::2] + grates
        for i in range(160):
            inputs = []
            while len(inputs) < 420:
                mask = rng.choice([0, L, R, R, R, L | A, R | A, A, D, D | L, D | R, D | A, X | A, X | R, R | X, A | R | X, U, TAP, TAP | R])
                n = 1 if mask & TAP else rng.choice([1, 2, 3, 5, 8, 13, 21, 34])
                inputs += hold(mask, n)
            cases.append((f'fuzz{i:03d}', at(rng.choice(spots)), inputs[:420]))

        lines = [f"MAP {info['nc']} {info['nr']} " + ''.join(format(v, 'x') for v in info['map'])]
        stats = {}
        for name, (x, y), inputs in cases:
            frames = page.evaluate(RUN, [x, y, inputs])
            lines.append(f'CASE {name} {x} {y}')
            lines += [' '.join(repr(float(v)) if isinstance(v, float) else str(v) for v in f) for f in frames]
            if name in ('tap_jump', 'full_jump', 'jump_cut6', 'float'):
                assert frames[39][5] == 1, 'jump must start from the floor'
                base = frames[39][2]
                air = [f for f in frames[40:] if not f[5]]
                stats[name] = {'height_px': round(base - min(f[2] for f in frames), 3), 'air_frames': len(air)}
        browser.close()
    (DAY / 'Tools' / 'motion_oracle.txt').write_text('\n'.join(lines) + '\n')
    print('start', start, 'cases', len(cases), 'frames', sum(len(c[2]) for c in cases))
    print(stats)


if __name__ == '__main__':
    main()
