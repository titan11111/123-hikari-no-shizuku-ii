#!/usr/bin/env python3
"""仕掛け(ぶんれつ・踏み板・装置・扉・リフト・取得物)を含むHTML版の動きを記録する。敵は除く。

出力: Tools/stage_oracle.txt。HTMLは読み取りのみ。
入力ビット: 左1 右2 上4 下8 ジャンプ16 ふわり32 / 64=1コマ内のジャンプ / ぶんれつ128
"""
import random
from pathlib import Path
from playwright.sync_api import sync_playwright

DAY = Path(__file__).resolve().parents[1]
HTML = DAY.parent / 'day121' / 'HTML' / 'index.html'
L, R, U, D, A, X, TAP, Y = 1, 2, 4, 8, 16, 32, 64, 128

RUN = """([x, y, inputs]) => {
  freshG(); loadSettings(); enterStage(1);
  E.length = 0; ch = null; tongue = null; boss = null;
  pl = newBody(x, y, 12, 11); pl.dir = 1; G.cpX = x; G.cpY = y; G.state = 'play';
  for (const k of KEYS) K[k] = KP[k] = PR[k] = 0;
  const bits = a => a.reduce((m, v, i) => m | (v ? 1 << i : 0), 0);
  return inputs.map(m => {
    K.l = m & 1 ? 1 : 0; K.r = m & 2 ? 1 : 0; K.u = m & 4 ? 1 : 0; K.d = m & 8 ? 1 : 0;
    K.a = m & 16 ? 1 : 0; K.x = m & 32 ? 1 : 0; PR.a = m & 64 ? 1 : 0; K.y = m & 128 ? 1 : 0;
    G.t++; G.hp = G.hpMax; G.state = 'play';
    playerUpdate(); chibiUpdate(); enemiesUpdate(); itemsUpdate(); animBody(pl); if (ch) animBody(ch);
    endInputFrame();
    return [m, pl.x, pl.y, pl.vx, pl.vy, pl.onG ? 1 : 0, pl.h, pl.mode === 'seep' ? 1 : pl.mode === 'machine' ? 2 : 0,
      ch ? 1 : 0, ch ? ch.x : 0, ch ? ch.y : 0,
      bits(PLATES.map(p => p.on)), bits(LOCKS.map(l => l.done)), bits(GATES.map(g => g.opening)),
      G.cp, ITEMS.filter(i => i.dead).length, CHESTS.filter(c => c.open).length, LIFTS.length ? LIFTS[0].x : 0, pl.sqx];
  });
}"""


def hold(mask, n):
    return [mask] * n


def main():
    rng = random.Random(7)
    with sync_playwright() as p:
        browser = p.chromium.launch()
        page = browser.new_page()
        page.add_init_script('window.requestAnimationFrame = () => 0;')
        page.goto(HTML.as_uri())
        page.wait_for_function('typeof window.__SV === "object"')
        info = page.evaluate("""() => { freshG(); loadSettings(); enterStage(1);
          return { plates: PLATES.map(p => [p.x, p.y]), locks: LOCKS.map(l => [l.x, l.y]), lifts: LIFTS.map(l => [l.x, l.y]),
            chests: CHESTS.map(c => [c.x, c.y]), cps: CPS.map(c => [c.x, c.y]), items: ITEMS.map(i => [i.x, i.y]),
            water: (() => { for (let tx = 0; tx < NC; tx++) for (let ty = 0; ty < NR; ty++) if (tileAt(tx, ty) === 5) return [tx, ty]; })() }; }""")

        def run(x, y, inputs):
            return page.evaluate(RUN, [x, y, inputs])

        cases = []
        # 踏み板2枚: 片方の板の近くで分裂し、分身が板に乗る位置を探してから本体がもう片方へ歩く
        (ax, ay), (bx, by) = sorted(info['plates'])
        floor = ay + 3 - 11
        solved = None
        for target, other in ((bx, ax), (ax, bx)):
            for offset in range(-70, 71, 2):
                for face in (R, L):
                    start = target + 2 + offset
                    inputs = hold(0, 20) + hold(face, 1) + hold(0, 20) + [Y] + hold(0, 90)
                    frames = run(start, floor, inputs)
                    last = frames[-1]
                    if not (last[8] and last[11]):
                        continue
                    walk = R if other + 2 > last[1] else L
                    for n in range(10, 140):
                        full = inputs + hold(walk, n) + hold(0, 40)
                        out = run(start, floor, full)
                        if out[-1][11] == 3:
                            solved = (start, floor, full + hold(0, 60))
                            break
                    if solved:
                        break
                if solved:
                    break
            if solved:
                break
        assert solved, 'could not stand on both plates'
        cases.append(('plates_open', *solved))

        lx, ly = info['locks'][0]
        lock_floor = ly + 14 - 11
        cases.append(('lock_machine', lx - 40, lock_floor, hold(0, 20) + hold(D, 20) + hold(D | R, 40) + hold(0, 90) + hold(R, 200)))
        fx, fy = info['lifts'][0]
        cases.append(('lift_ride', fx + 10, fy - 11, hold(0, 300) + hold(A, 10) + hold(0, 60)))
        cx, cy = info['chests'][0]
        cases.append(('chest', cx - 30, cy - 11, hold(0, 20) + hold(R, 80) + hold(L, 80)))
        px, py = info['cps'][0]
        cases.append(('checkpoint', px - 40, py - 11, hold(0, 20) + hold(R, 90)))
        wx, wy = info['water']
        water_at = (wx * 16 + 40, wy * 16 - 40)
        cases.append(('water_swim', *water_at, hold(0, 60) + ([TAP] + hold(0, 12)) * 8 + hold(A, 40) + hold(R | A, 80) + hold(0, 60)))
        cases.append(('split_merge', 600, lock_floor, hold(0, 30) + [Y] + hold(0, 60) + hold(R, 40) + [Y] + hold(0, 60) + [Y] + hold(0, 20) + [Y]))

        spots = [(x * 1 - 30, y - 11) for x, y in info['chests'] + info['cps']]
        spots += [(x - 40, y - 8) for x, y in info['items']] + [(ax - 30, floor), (bx + 30, floor), (lx - 30, lock_floor),
                                                              (fx, fy - 11), water_at, (water_at[0] + 60, water_at[1])]
        for i in range(90):
            inputs = []
            while len(inputs) < 360:
                mask = rng.choice([0, L, R, R, R, L | A, R | A, A, D, D | L, D | R, D | A, X | R, X, TAP, Y, 0, R])
                inputs += hold(mask, 1 if mask & (TAP | Y) else rng.choice([2, 3, 5, 8, 13, 21, 34]))
            cases.append((f'fuzz{i:02d}', *rng.choice(spots), inputs[:360]))

        lines, summary = [], {}
        for name, x, y, inputs in cases:
            frames = run(x, y, inputs)
            lines.append(f'CASE {name} {x} {y}')
            lines += [' '.join(repr(float(v)) if isinstance(v, float) else str(v) for v in f) for f in frames]
            if not name.startswith('fuzz'):
                last = frames[-1]
                summary[name] = {'plates': max(f[11] for f in frames), 'lock': last[12], 'gates': last[13], 'cp': last[14],
                                 'items': last[15], 'chests': last[16]}
        browser.close()
    (DAY / 'Tools' / 'stage_oracle.txt').write_text('\n'.join(lines) + '\n')
    print('cases', len(cases), 'frames', sum(len(c[3]) for c in cases))
    for k, v in summary.items():
        print(k, v)


if __name__ == '__main__':
    main()
