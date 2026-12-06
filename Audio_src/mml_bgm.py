#!/usr/bin/env python3
"""MML → ループするBGM。Pyxel風のMML（T O < > L V Q @ R & . [ ]n）を読み、
ゴシックホラー向けの音色（オルガン・鐘・三角ベース）と残響で書き出す。
使い方: python3 mml_bgm.py song.mml out.wav
曲ファイル:  # で始まる行はコメント。 "名前 pan=-0.3:" のあとにMML（複数行可）。"""
import re, sys, numpy as np, wave

SR = 44100
rng = np.random.default_rng(7)

def parse(text):
    tracks = []
    cur = None
    for line in text.splitlines():
        line = line.split('#', 1)[0].strip() if not line.strip().startswith('#!') else ''
        if not line: continue
        m = re.match(r'^(\w+)((?:\s+\w+=[-\d.]+)*)\s*:(.*)$', line)
        if m:
            opts = dict(kv.split('=') for kv in m.group(2).split())
            cur = {'name': m.group(1), 'pan': float(opts.get('pan', 0)), 'mml': m.group(3)}
            tracks.append(cur)
        elif cur: cur['mml'] += ' ' + line
    return tracks

def expand(s):
    # [ ... ]n をくり返し展開
    while '[' in s:
        s = re.sub(r'\[([^\[\]]*)\](\d*)', lambda m: m.group(1) * int(m.group(2) or 2), s)
    return s

NOTE = {'C':0,'D':2,'E':4,'F':5,'G':7,'A':9,'B':11}

def events(mml, tempo=120):
    s = expand(mml.upper().replace(' ', ''))
    i, t = 0, 0.0
    o, L, v, q, tone = 4, 4.0, 100, 7, 0
    out = []
    def num(i):
        m = re.match(r'\d+', s[i:])
        return (int(m.group()), i + len(m.group())) if m else (None, i)
    def length(i, base):
        n, i = num(i)
        beats = 4.0 / n if n else base
        d = beats
        while i < len(s) and s[i] == '.':
            d /= 2; beats += d; i += 1
        return beats, i
    while i < len(s):
        c = s[i]; i += 1
        if c == 'T': tempo, i = num(i)
        elif c == 'O': o, i = num(i)
        elif c == '<': o -= 1
        elif c == '>': o += 1
        elif c == 'L':
            L, i = length(i, L)
        elif c == 'V': v, i = num(i)
        elif c == 'Q': q, i = num(i)
        elif c == '@': tone, i = num(i)
        elif c in NOTE or c == 'R':
            semi = None
            if c != 'R':
                semi = NOTE[c]
                while i < len(s) and s[i] in '+#-':
                    semi += -1 if s[i] == '-' else 1; i += 1
            beats, i = length(i, L)
            while i < len(s) and s[i] == '&':   # タイ：次の音の長さを足す
                i += 1
                j = i + 1
                while j < len(s) and s[j] in '+#-': j += 1
                b2, i = length(j, L); beats += b2
            sec = beats * 60.0 / tempo
            if semi is not None:
                midi = 12 * (o + 1) + semi
                out.append((t, sec, 440 * 2 ** ((midi - 69) / 12), v / 127.0, q / 8.0, tone))
            t += sec
    return out, t

def voice(f, dur, gate, tone):
    hold = dur * gate
    rel = {4: .18, 5: 0, 6: 0, 7: 0}.get(tone, .04)
    tail = {5: 3.2, 6: .35, 7: .2}.get(tone, hold + rel)
    n = int(SR * max(tail, hold + rel))
    tt = np.arange(n) / SR
    vib = 1 + (0.004 * np.sin(2 * np.pi * 5.2 * tt) * np.clip((tt - .25) * 3, 0, 1) if tone in (1, 2) else 0)
    ph = np.cumsum(np.full(n, f / SR) * vib)
    if tone == 0:   w = 4 * np.abs(ph % 1 - .5) - 1
    elif tone == 1: w = np.where(ph % 1 < .5, .6, -.6)
    elif tone == 2: w = np.where(ph % 1 < .25, .6, -.6)
    elif tone == 3:
        step = np.floor(ph * 4).astype(int)
        w = rng.uniform(-1, 1, step.max() + 2)[step] * .7
    elif tone == 4:  # パイプオルガン：倍音＋わずかな揺らぎ
        w = sum(a * np.sin(2 * np.pi * (ph * h + .0015 * h * np.sin(2 * np.pi * .7 * tt)))
                for h, a in ((1, .5), (2, .35), (3, .18), (4, .12), (6, .05)))
    elif tone == 5:  # 鐘：FMで金属的に、長く減衰
        w = np.sin(2 * np.pi * ph + 2.2 * np.exp(-tt * 1.5) * np.sin(2 * np.pi * ph * 3.51)) * np.exp(-tt * 1.3)
        w += .35 * np.sin(2 * np.pi * ph * 2.76) * np.exp(-tt * 2.2)
        return w * .8
    elif tone == 6:  # キック
        fr = 45 + 120 * np.exp(-tt * 28)
        return np.sin(2 * np.pi * np.cumsum(fr) / SR) * np.exp(-tt * 9) * 1.1
    elif tone == 7:  # スネア
        nz = rng.uniform(-1, 1, n)
        return (nz * .7 * np.exp(-tt * 20) + .4 * np.sin(2 * np.pi * 185 * tt) * np.exp(-tt * 30))
    else: w = np.sin(2 * np.pi * ph)
    atk = {4: .05}.get(tone, .004)
    env = np.clip(tt / atk, 0, 1) * np.where(tt < hold, 1, np.clip(1 - (tt - hold) / rel, 0, 1))
    return w * env

def render_track(evs, total, loops=2):
    n = int(SR * total * loops) + SR * 4
    buf = np.zeros(n)
    for lp in range(loops):
        for (t, dur, f, vol, gate, tone) in evs:
            w = voice(f, dur, gate, tone) * vol
            a = int(SR * (t + lp * total))
            b = min(n, a + len(w)); buf[a:b] += w[:b - a]
    return buf

def _fb_delay(x, d, g):
    """b[n] = x[n] + g*b[n-d] をdごとのかたまりで計算（速い）。"""
    n = len(x); b = np.zeros(n)
    for k in range(0, n, d):
        seg = x[k:k + d]
        prev = b[k - d:k - d + len(seg)] if k >= d else 0
        b[k:k + len(seg)] = seg + g * prev
    return b

def _delay(x, d):
    return np.concatenate([np.zeros(d), x[:-d]])

def reverb(x, size=1.0, spread=23):
    # 高音を少し落としてから響かせる（石の広間っぽく暗めに）
    x = np.convolve(x, np.ones(6) / 6, mode='same')
    out = 0
    for d in (1116, 1188, 1277, 1356, 1422, 1491):
        dd = int((d + spread) * size)
        out = out + _delay(_fb_delay(x, dd, .86), dd)
    for d in (556, 441, 341):
        dd = d + spread
        b = _fb_delay(out, dd, .5)
        out = _delay(b, dd) - out
    return out * .09

def main(src, dst):
    text = open(src, encoding='utf-8').read()
    m = re.search(r'#!\s*wet=([\d.]+)', text); wet = float(m.group(1)) if m else .3
    tracks = parse(text)
    tempo = int(re.search(r'T(\d+)', tracks[0]['mml'].upper()).group(1))
    rendered, total = [], 0
    for tr in tracks:
        evs, t = events(tr['mml'], tempo); total = max(total, t)
        rendered.append((tr, evs))
    L = R = 0
    for tr, evs in rendered:
        x = render_track(evs, total)
        pan = tr['pan']
        L = L + x * (1 - max(0, pan)); R = R + x * (1 + min(0, pan))
    # 残響（左右で少し違う長さにして広がりを出す）
    L = L + reverb(L * wet, 1.0, 0); R = R + reverb(R * wet, 1.0, 23)
    a, b = int(SR * total), int(SR * total) * 2   # 2周目を切り出す＝残響まで含めて継ぎ目なし
    k = 2205
    L = L - np.convolve(L, np.ones(k) / k, mode='same')
    R = R - np.convolve(R, np.ones(k) / k, mode='same')
    st = np.stack([L[a:b], R[a:b]], 1)
    st = np.tanh(st / np.abs(st).max() * 1.2) * .89
    with wave.open(dst, 'wb') as w:
        w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((st * 32767).astype('<i2').tobytes())
    print(f'{dst}: {total:.1f}s loop')

if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
