#!/usr/bin/env python3
"""day121のHTML版を実行し、STAGE 01の絵と音をUnityプロジェクトへ書き出す。

HTMLは読み取るだけで変更しない。出力は Assets/{Art,Audio,Data} を上書き再生成する。
使い方: python3 Days/day123/Tools/export_assets.py
"""
import base64, json, re, struct, wave
from array import array
from pathlib import Path
from playwright.sync_api import sync_playwright

DAY = Path(__file__).resolve().parents[1]
HTML = DAY.parent / 'day121' / 'HTML' / 'index.html'
ASSETS = DAY / 'Project' / 'Assets'
RATE = 44100

# ページのスクリプトより先に実行。ゲームループを止め、音をオフライン描画へ差し替え、乱数を固定する。
INIT = """
window.requestAnimationFrame = () => 0;
let seed = 123;
Math.random = () => (seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0) / 4294967296;
window.__DUR = 1;
window.AudioContext = window.webkitAudioContext = function () {
  return window.__oac = new OfflineAudioContext(2, Math.ceil(44100 * window.__DUR), 44100);
};
"""

HELPERS = """
window.__render = (w, h, fn) => {
  const c = mkC(w, h), saved = [cx, camx, camy];
  cx = c.getContext('2d'); cx.imageSmoothingEnabled = false; camx = 0; camy = 0;
  try { fn(); } finally { [cx, camx, camy] = saved; }
  return c.toDataURL('image/png');
};
window.__pcm = buf => {
  const l = buf.getChannelData(0), r = buf.getChannelData(1), out = new Int16Array(l.length * 2);
  let peak = 0;
  for (let i = 0; i < l.length; i++) for (const [k, v] of [[0, l[i]], [1, r[i]]]) {
    peak = Math.max(peak, Math.abs(v));
    out[i * 2 + k] = Math.max(-32768, Math.min(32767, Math.round(v * 32767)));
  }
  const bytes = new Uint8Array(out.buffer); let s = '';
  for (let i = 0; i < bytes.length; i += 0x8000) s += String.fromCharCode.apply(null, bytes.subarray(i, i + 0x8000));
  return { data: btoa(s), peak };
};
true;
"""


def save_url(rel, url):
    path = ASSETS / rel
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(base64.b64decode(url.split(',', 1)[1]))


def save_text(rel, text):
    path = ASSETS / rel
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding='utf-8')


def save_wav(rel, frames):
    path = ASSETS / rel
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), 'wb') as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(frames)


def open_page(browser, errors):
    page = browser.new_page()
    page.on('pageerror', lambda e: errors.append(str(e)))
    page.route(re.compile(r'^https?://'), lambda route: route.abort())
    page.add_init_script(INIT)
    page.goto(HTML.as_uri())
    page.wait_for_function('typeof window.__SV === "object"')
    page.evaluate(HELPERS)
    return page


def export_art(page):
    page.wait_for_function('WSPR.img.A.complete && WSPR.img.B.complete')
    page.evaluate('loadStage(1); window.glow = () => {}; window.glowP = () => {};')

    # 地形: 壊れる壁(C)は別レイヤー。横512pxで分割。
    # 以下のevalに渡すのは、このファイル内に書いた固定文字列だけ(外部入力は使わない)。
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
          return out;
        }""", test)
        for i, url in enumerate(chunks):
            if url:
                save_url(f'Art/Stage01/{name}_{i:02d}.png', url)

    for i, url in enumerate(page.evaluate('BG.map(c => c.toDataURL("image/png"))')):
        save_url(f'Art/Stage01/bg_{i}.png', url)

    for name, url in page.evaluate('Object.entries(ICONS).map(([k, c]) => [k, c.toDataURL("image/png")])'):
        save_url(f'Art/Icons/{name}.png', url)

    # スライム: 代表ポーズのみ。伸び縮みは実行時の処理(Phase 2)。
    slime = page.evaluate("""() => {
      const poses = {
        idle: [12, 12, 'slime', {}], blink: [12, 12, 'slime', { blink: true }],
        happy: [12, 12, 'slime', { expr: 'happy' }], wow: [12, 12, 'slime', { expr: 'wow' }],
        sad: [12, 12, 'slime', { expr: 'sad' }], angry: [12, 12, 'slime', { expr: 'angry' }],
        sleep: [12, 12, 'slime', { expr: 'sleep' }], hurt: [12, 12, 'hurt', { expr: 'hurt' }],
        flash: [12, 12, 'flash', { solid: 1 }], seep: [20, 5, 'slime', { eyes: false }],
        chibi: [9, 8, 'chibi', {}] };
      return Object.entries(poses).map(([k, [w, h, pal, o]]) =>
        [k, __render(48, 32, () => drawBlobS(24, 28, Math.round(w * 1.08), Math.round(h), PAL[pal], Object.assign({ t: 0, bub: false, tuft: 1 }, o)))]);
    }""")
    for name, url in slime:
        save_url(f'Art/Slime/{name}.png', url)

    # 敵: 状態ごとに8コマ(animを6tick刻みで採取)。96x96、足元中央が(48,80)。
    for kind in ('rat', 'bat', 'bars', 'ghost', 'knight', 'dummy'):
        for state in ('IDLE', 'PATROL', 'NOTICE', 'APPROACH', 'TELEGRAPH', 'ATTACK', 'RECOVER'):
            # 本体は画面外(x>464)を描かないので、1コマずつ96x96に描いてから横に並べる。
            url = page.evaluate("""([kind, state]) => {
              const sheet = mkC(768, 96), g = sheet.getContext('2d');
              for (let i = 0; i < 8; i++) {
                const frame = mkC(96, 96), saved = [cx, camx, camy];
                cx = frame.getContext('2d'); cx.imageSmoothingEnabled = false; camx = 0; camy = 0;
                const e = mkEnemy(kind, 48, 80);
                Object.assign(e, { x: 48 - e.w / 2, y: 80 - e.h, state, st: 10, anim: i * 6, dir: 1 });
                drawEnemy(e);
                [cx, camx, camy] = saved;
                g.drawImage(frame, i * 96, 0);
              }
              return sheet.toDataURL('image/png');
            }""", [kind, state])
            save_url(f'Art/Enemies/{kind}_{state.lower()}.png', url)

    # ボス: 埋め込みスプライトシートをそのまま取り出す。
    boss = page.evaluate('({ A: WSPR.img.A.src, B: WSPR.img.B.src, mode: WSPR.mode, frames: WSPR.fr })')
    save_url('Art/Boss01/warden_A.png', boss['A'])
    save_url('Art/Boss01/warden_B.png', boss['B'])
    save_text('Data/warden_frames.json', json.dumps({'mode': boss['mode'], 'frames': boss['frames']}, indent=1))

    # 小物とギミック(光はUnity側で付ける)
    page.evaluate("pl = { x: -9999, y: -9999, w: 12, h: 11 }; G.t = 0;")
    for kind in ('candle', 'crate', 'barrel', 'pew', 'bones', 'rubble', 'goddess'):
        url = page.evaluate("""kind => __render(96, 96, () => {
          const saved = DECO; DECO = [{ k: kind, x: 40, y: 80 }]; drawDeco(0); DECO = saved;
        })""", kind)
        save_url(f'Art/Objects/deco_{kind}.png', url)
    objects = {
        'chest_closed': "CHESTS = [{ x: 40, y: 80, open: false, t: 0 }]",
        'chest_open': "CHESTS = [{ x: 40, y: 80, open: true, t: 99 }]",
        'checkpoint_off': "CPS = [{ x: 40, y: 80, id: 99, lit: false }]",
        'checkpoint_on': "CPS = [{ x: 40, y: 80, id: 99, lit: true }]",
        'fountain': "FOUNTS = [{ x: 40, y: 80 }]",
        'plate_off': "PLATES = [{ x: 40, y: 76, on: false }]",
        'plate_on': "PLATES = [{ x: 40, y: 76, on: true }]",
        'lock': "LOCKS = [{ x: 40, y: 64, spin: 0, done: false }]",
        'lift': "LIFTS = [{ x: 24, y: 72, w: 48 }]",
        'exit': "EXITS = [{ x: 40, y: 80 }]",
        'silver': "ITEMS = [{ k: 'silver', x: 48, y: 48, phys: true }]",
        'drop': "ITEMS = [{ k: 'drop', x: 48, y: 48, phys: true }]",
        'sign': "SIGNS = [{ tx: 2.5, text: '' }]",
    }
    for name, setup in objects.items():
        url = page.evaluate("""([setup, isSign]) => {
          const saved = signY; if (isSign) signY = () => 80;
          CHESTS = []; CPS = []; FOUNTS = []; PLATES = []; LOCKS = []; LIFTS = []; EXITS = []; ITEMS.length = 0; SIGNS = [];
          const text = setup.startsWith('ITEMS') ? setup.replace('ITEMS = ', 'ITEMS.push(...') + ')' : setup;
          eval(text);
          const url = __render(96, 96, () => drawObjects(0));
          signY = saved; return url;
        }""", [setup, name == 'sign'])
        save_url(f'Art/Objects/{name}.png', url)

    # 鉄ゲート(1タイル幅x3タイル)と吊りランプ(鎖込み)
    save_url('Art/Objects/gate.png', page.evaluate('''() => __render(16, 48, () => {
      GATES = [{ tx: 0, y0: 0, y1: 2, open: 0, opening: false }]; drawGates(0); })'''))
    save_url('Art/Objects/lamp.png', page.evaluate('''() => __render(32, 64, () => {
      LAMPS = [{ x: 16, y: 40, top: 0, len: 48, ph: 0 }]; drawLamps(0, false); })'''))

    # データ(装飾とランプの配置は本体が計算した結果をそのまま保存)
    page.evaluate('loadStage(1)')
    stage = page.evaluate("""() => { const s = STG[1]; return {
      rows: s.rows(), signs: s.signs(), gifts: s.gifts, arena: s.arena, trialX: s.trialX,
      relics: s.relics, deco: DECO, lamps: LAMPS, tileCodes: TI, chests: s.chests, drops: s.drops, music: s.music, bossMusic: s.bossMusic }; }""")
    save_text('Data/stage01.txt', '\n'.join(stage.pop('rows')) + '\n')
    save_text('Data/stage01.json', json.dumps(stage, ensure_ascii=False, indent=1))


def export_voice(page):
    for name, data in page.evaluate('Object.entries(VOICE_DATA)'):
        path = ASSETS / 'Audio' / 'Voice' / f'{name}.wav'
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(base64.b64decode(data))


def export_bgm(browser, errors, report):
    for name in ('title', 'dungeon', 'boss'):
        # 曲の長さは本体の定義(bpm, len)から読む
        source = HTML.read_text(encoding='utf-8')
        bpm, length = map(int, re.search(rf'^\s*{name}:\{{bpm:(\d+),len:(\d+)', source, re.M).groups())
        loop = length * 60 / bpm / 4
        page = open_page(browser, errors)
        result = page.evaluate("""async ([name, loop]) => {
          window.__DUR = 2 * loop + 1; AUD.unlock(); const ac = window.__oac;
          AUD.music(name); AUD.update();
          for (let t = 0.1; t < 2 * loop; t += 0.1) ac.suspend(t).then(() => { AUD.update(); ac.resume(); });
          const buf = await ac.startRendering();
          // 2周目を切り出す。残響が1周目から持ち越されるのでループがつながる。
          const start = Math.round((0.08 + loop) * 44100), n = Math.round(loop * 44100);
          const cut = new AudioBuffer({ numberOfChannels: 2, length: n, sampleRate: 44100 });
          // 末尾10msを「開始直前の音」へクロスフェードし、継ぎ目の段差をなくす。
          const fade = 441;
          for (let c = 0; c < 2; c++) {
            const src = buf.getChannelData(c), d = src.slice(start, start + n);
            for (let i = 0; i < fade; i++) {
              const w = (i + 1) / fade;
              d[n - fade + i] = d[n - fade + i] * (1 - w) + src[start - fade + i] * w;
            }
            cut.copyToChannel(d, c);
          }
          return __pcm(cut);
        }""", [name, loop])
        save_wav(f'Audio/BGM/{name}.wav', base64.b64decode(result['data']))
        report['bgm'][name] = {'seconds': round(loop, 3), 'peak': round(result['peak'], 3)}
        page.close()


def export_sfx(browser, errors, report):
    source = HTML.read_text(encoding='utf-8')
    block = source[source.index('const S={'):source.index('/* ---- music: step sequencer')]
    names = re.findall(r'^ {4}(\w+):', block, re.M)
    slot = 5.0
    page = open_page(browser, errors)
    data = page.evaluate("""async ([names, slot]) => {
      window.__DUR = names.length * slot; AUD.unlock(); const ac = window.__oac;
      names.forEach((n, i) => { if (i) ac.suspend(i * slot).then(() => { AUD.sfx(n); ac.resume(); }); });
      AUD.sfx(names[0]);
      const buf = await ac.startRendering();
      return __pcm(buf);
    }""", [names, slot])
    pcm = array('h', base64.b64decode(data['data']))
    size = int(slot * RATE) * 2
    for i, name in enumerate(names):
        part = pcm[i * size:(i + 1) * size]
        last = next((k for k in range(len(part) - 1, -1, -1) if abs(part[k]) > 16), -1)
        if last < 0:
            report['silent'].append(name)
            continue
        end = min(len(part), (last // 2 + 1 + RATE // 100) * 2)
        save_wav(f'Audio/SFX/{name}.wav', part[:end].tobytes())
        report['sfx'][name] = {'seconds': round(end / 2 / RATE, 3), 'peak': round(max(map(abs, part)) / 32767, 3)}
    page.close()


def main():
    errors, report = [], {'bgm': {}, 'sfx': {}, 'silent': []}
    # 前回の画像を消さずに残すと、不要になったファイルが混ざるので生成先の画像だけ消す(.metaは残す)。
    for folder in ('Stage01', 'Enemies'):
        for old in (ASSETS / 'Art' / folder).glob('*.png'):
            old.unlink()
    with sync_playwright() as p:
        browser = p.chromium.launch()
        page = open_page(browser, errors)
        export_art(page)
        export_voice(page)
        page.close()
        export_bgm(browser, errors, report)
        export_sfx(browser, errors, report)
        browser.close()
    report['pageErrors'] = errors
    (DAY / 'Tools' / 'export_report.json').write_text(json.dumps(report, indent=1))
    peaks = [v['peak'] for group in ('bgm', 'sfx') for v in report[group].values()]
    print('bgm', report['bgm'])
    print('sfx', len(report['sfx']), 'silent', report['silent'])
    print('max peak', max(peaks), 'min peak', min(peaks))
    print('page errors', errors[:5])


if __name__ == '__main__':
    main()
