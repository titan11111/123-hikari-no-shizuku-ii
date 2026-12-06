#!/usr/bin/env python3
"""第6面(黒き森)の絵を、和紙のペーパークラフト(切り絵のジオラマ)にする。

元の絵は Backup_papercraft/Art/ にある。何度流しても、いつも元の絵から作り直す(冪等)。
  背景 bg_0..2 : ゼロから描く(重なる切り紙の森・霧の紙帯・提灯・小さな家)
  地形/飾り/敵 : 元の絵を和紙の色・繊維・切り口(縁取り)・影に変換する
使い方: python3 Tools/papercraft_stage6.py [preview]
"""
import math
import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / 'Project/Assets/Art'
SRC = ROOT / 'Backup_papercraft/Art'
ENEMY_KINDS = ['gargoyle', 'inugami', 'totem', 'treant']

# ── 和紙の色 ─────────────────────────────
def rgb(h):
    h = h.lstrip('#')
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], dtype=np.float32)

INK = rgb('#0b1620')        # 影・いちばん暗い紙
NIGHT = rgb('#10242c')
DEEP = rgb('#16363a')
JADE_D = rgb('#1f4a43')
JADE = rgb('#2f6b57')
JADE_L = rgb('#4f9170')
MINT = rgb('#9fcfa0')
CREAM = rgb('#f1e8cf')      # 切り口の和紙の白
AMBER = rgb('#f2b95a')      # 提灯・窓の灯り
RED = rgb('#c4503f')        # 赤い紙(きのこ・屋根・とげ)
BARK = rgb('#4a3428')


# ── 紙の質感 ─────────────────────────────
def paper_texture(h, w, seed):
    """-1..1 のむら＋繊維。1px単位(ドット絵の解像度)。"""
    rng = np.random.default_rng(seed)
    low = rng.normal(size=(h // 6 + 3, w // 6 + 3)).astype(np.float32)
    low = np.asarray(Image.fromarray(low).resize((w, h), Image.BICUBIC), dtype=np.float32)
    fine = rng.normal(size=(h, w)).astype(np.float32)
    fib = Image.new('L', (w, h), 0)
    d = ImageDraw.Draw(fib)
    for _ in range(max(40, int(w * h / 420))):
        x, y = rng.uniform(0, w), rng.uniform(0, h)
        ln, an = rng.uniform(4, 16), rng.uniform(0, math.pi)
        d.line([(x, y), (x + math.cos(an) * ln, y + math.sin(an) * ln * .45)], fill=int(rng.integers(40, 150)))
    fib = np.asarray(fib, dtype=np.float32) / 255
    return np.clip(.55 * low + .25 * fine, -2, 2), fib


class Canvas:
    """RGBA(float)のキャンバス。紙を1枚ずつ重ねる。"""

    def __init__(self, w, h, seed=1, base=None):
        self.w, self.h = w, h
        self.c = np.zeros((h, w, 4), np.float32)
        if base is not None:
            self.c[..., :3] = base
            self.c[..., 3] = 1
        self.low, self.fib = paper_texture(h, w, seed)

    def over(self, x0, y0, color, alpha):
        """color: (h,w,3) 0..255 / alpha: (h,w) 0..1 を、位置(x0,y0)に重ねる。範囲外は切る。"""
        h, w = alpha.shape
        xa, ya = max(0, x0), max(0, y0)
        xb, yb = min(self.w, x0 + w), min(self.h, y0 + h)
        if xa >= xb or ya >= yb:
            return
        a = alpha[ya - y0:yb - y0, xa - x0:xb - x0, None]
        col = color[ya - y0:yb - y0, xa - x0:xb - x0]
        dst = self.c[ya:yb, xa:xb]
        out_a = a + dst[..., 3:4] * (1 - a)
        safe = np.maximum(out_a, 1e-6)
        dst[..., :3] = (col * a + dst[..., :3] * dst[..., 3:4] * (1 - a)) / safe
        dst[..., 3:4] = out_a

    def shape(self, mask, x0, y0, color, shade=.16, shadow=(3, 3, .42), edge=.8, grain=.07, dark_edge=.28):
        """切り紙1枚。mask: 0/1のL画像。影→紙→左上の白い切り口→右下の暗い縁、の順。"""
        m = (np.asarray(mask, dtype=np.float32) > 127).astype(np.float32)
        h, w = m.shape
        if shadow:
            dx, dy, sa = shadow
            pad = np.pad(m, ((dy, 0), (dx, 0)))[:h + 0, :w + 0] if dy >= 0 and dx >= 0 else m
            sh = np.zeros((h + dy, w + dx), np.float32)
            sh[dy:dy + h, dx:dx + w] = m
            full = np.zeros_like(sh)
            full[:h, :w] = m
            outside = np.clip(sh - full, 0, 1)
            self.over(x0, y0, np.broadcast_to(INK, outside.shape + (3,)).copy(), outside * sa)
        ys = np.linspace(0, 1, h, dtype=np.float32)[:, None]
        col = np.broadcast_to(color, (h, w, 3)).astype(np.float32).copy()
        col *= (1 + shade * (.5 - ys))[..., None]
        xa, ya = max(0, x0), max(0, y0)
        xb, yb = min(self.w, x0 + w), min(self.h, y0 + h)
        if xa < xb and ya < yb:
            low = self.low[ya:yb, xa:xb]
            fib = self.fib[ya:yb, xa:xb]
            sl = (slice(ya - y0, yb - y0), slice(xa - x0, xb - x0))
            col[sl] *= (1 + grain * low)[..., None]
            col[sl] += (fib * 26)[..., None] * (col[sl].mean(axis=2, keepdims=True) / 255 + .25)
        # 切り口: 上と左は和紙の白、下と右は少し暗く
        up = np.zeros_like(m); up[1:, 1:] = m[:-1, :-1]
        dn = np.zeros_like(m); dn[:-1, :-1] = m[1:, 1:]
        hi = (m > 0) & (up == 0)
        lo = (m > 0) & (dn == 0) & ~hi
        e = hi[..., None] * edge
        col = col * (1 - e) + CREAM * e
        col = col * (1 - lo[..., None] * dark_edge)
        self.over(x0, y0, np.clip(col, 0, 255), m)

    def poly(self, pts, color, **kw):
        xs = [p[0] for p in pts]; ys = [p[1] for p in pts]
        x0, y0 = int(math.floor(min(xs))) - 1, int(math.floor(min(ys))) - 1
        w, h = int(math.ceil(max(xs))) - x0 + 2, int(math.ceil(max(ys))) - y0 + 2
        im = Image.new('L', (w, h), 0)
        ImageDraw.Draw(im).polygon([(x - x0, y - y0) for x, y in pts], fill=255)
        self.shape(im, x0, y0, color, **kw)

    def ellipse(self, cx, cy, rx, ry, color, **kw):
        x0, y0 = int(cx - rx) - 1, int(cy - ry) - 1
        w, h = int(2 * rx) + 3, int(2 * ry) + 3
        im = Image.new('L', (w, h), 0)
        ImageDraw.Draw(im).ellipse([cx - rx - x0, cy - ry - y0, cx + rx - x0, cy + ry - y0], fill=255)
        self.shape(im, x0, y0, color, **kw)

    def rect(self, x, y, w, h, color, **kw):
        self.poly([(x, y), (x + w, y), (x + w, y + h), (x, y + h)], color, **kw)

    def glow(self, cx, cy, r, color, strength=.5):
        """灯りのにじみ。重ねる光(紙の上に光が漏れる)。"""
        n = int(r * 2) + 1
        yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
        d = np.sqrt((xx - r) ** 2 + (yy - r) ** 2) / r
        a = np.clip(1 - d, 0, 1) ** 2 * strength
        a = np.floor(a * 5) / 5  # 段にして、ドット絵の段階に
        self.over(int(cx - r), int(cy - r), np.broadcast_to(color, (n, n, 3)).copy(), a)

    def image(self):
        out = self.c.copy()
        out[..., 3] *= 255
        return Image.fromarray(np.clip(out, 0, 255).round().astype(np.uint8), 'RGBA')


# ── 森の部品 ─────────────────────────────
def scallop_bottom(x0, x1, y, depth, teeth):
    """切り紙のぎざぎざの裾(右から左へ)。"""
    pts = []
    for i in range(teeth * 2 + 1):
        t = i / (teeth * 2)
        pts.append((x1 - (x1 - x0) * t, y - (depth if i % 2 else 0)))
    return pts


def fir(cv, x, base, height, width, tiers, cols, trunk=True, rng=None, shadow=(3, 3, .42), edge=.8):
    """段になった切り紙のモミ。下の段から重ねて、上の段ほど明るい紙。"""
    if trunk:
        tw = max(3, int(width * .1))
        cv.rect(x - tw // 2, base - height * .2, tw, height * .24, BARK * .7 + cols[0] * .3, shadow=(2, 2, .35), edge=.4)
    th = height * (.34 if tiers <= 4 else .28)
    step = (height - th) / max(1, tiers - 1)
    for i in range(tiers - 1, -1, -1):
        frac = (i + 1) / tiers
        bw = width * (.34 + .66 * frac)
        top = base - height + i * step
        bot = top + th
        pts = [(x, top)] + scallop_bottom(x - bw / 2, x + bw / 2, bot, 3, max(2, int(bw / 8)))
        c = cols[i % len(cols)] * (1.14 - .26 * frac)
        cv.poly(pts, c, shadow=shadow, edge=edge)


def puff_tree(cv, x, base, height, width, col, rng):
    """丸い切り紙の広葉樹(おとぎ話の木)。"""
    tw = max(4, int(width * .14))
    cv.rect(x - tw // 2, base - height * .5, tw, height * .52, BARK, shadow=(2, 2, .35), edge=.45)
    r = width / 2
    cx, cy = x, base - height + r * .9
    cv.ellipse(cx, cy, r, r * .92, col)
    for k in range(5):
        a = rng.uniform(0, math.tau)
        cv.ellipse(cx + math.cos(a) * r * .55, cy + math.sin(a) * r * .45, r * .55, r * .5, col * (.9 + .2 * rng.random()), shadow=(2, 2, .3))


def toadstool(cv, x, base, size):
    cv.rect(x - size * .16, base - size * .55, size * .32, size * .56, CREAM * .9, shadow=(2, 2, .35), edge=.5)
    cv.ellipse(x, base - size * .55, size * .62, size * .42, RED, shadow=(2, 2, .35))
    for dx, dy, r in ((-.28, -.62, .08), (.12, -.74, .1), (.3, -.55, .07)):
        cv.ellipse(x + size * dx, base + size * dy * .8, size * r, size * r * .8, CREAM, shadow=None, edge=0, shade=0)


def cottage(cv, x, base, s):
    """窓に灯りのともる、小さな紙の家。"""
    w, h = 26 * s, 17 * s
    cv.glow(x, base - h * .6, 26 * s, AMBER, .35)
    cv.rect(x - w / 2, base - h, w, h, rgb('#5a4a3a'))
    cv.poly([(x - w / 2 - 4 * s, base - h + 1), (x, base - h - 14 * s), (x + w / 2 + 4 * s, base - h + 1)], rgb('#7a3a32'))
    cv.rect(x + w * .18, base - h - 16 * s, 4 * s, 9 * s, rgb('#4a3a34'), shadow=(1, 1, .3))
    cv.rect(x - 4 * s, base - h * .75, 8 * s, 8 * s, AMBER, shadow=None, edge=.3, shade=.3)
    cv.rect(x - 1, base - h * .75, 2, 8 * s, rgb('#7a4a2a'), shadow=None, edge=0, shade=0)


def lantern(cv, x, y, drop, s=1.0):
    ImageDraw.Draw  # noqa
    cv.glow(x, y + drop, 20 * s, AMBER, .5)
    cv.rect(x, y, 1, drop, CREAM * .55, shadow=None, edge=0, shade=0)
    cv.ellipse(x, y + drop + 5 * s, 4 * s, 6 * s, AMBER, shadow=(1, 2, .25), edge=.5)
    cv.rect(x - 2 * s, y + drop - 1, 4 * s, 2, BARK, shadow=None, edge=0, shade=0)


def garland(cv, x0, x1, y, sag, n, s=1.0, seed=0):
    """木と木のあいだに渡した縄と、ぶら下がる紙の提灯。"""
    rng = np.random.default_rng(seed)
    pts = []
    for i in range(int(x1 - x0) + 1):
        t = i / max(1, x1 - x0)
        pts.append((x0 + i, y + sag * 4 * t * (1 - t)))
    w, h = int(x1 - x0) + 3, int(sag + 4)
    im = Image.new('L', (w, h), 0)
    d = ImageDraw.Draw(im)
    for px, py in pts:
        d.point((int(px - x0), int(py - y)), fill=255)
    a = (np.asarray(im, dtype=np.float32) / 255) * .75
    cv.over(int(x0), int(y), np.broadcast_to(CREAM * .7, a.shape + (3,)).copy(), a)
    for k in range(n):
        t = (k + .5) / n + rng.uniform(-.05, .05)
        px = x0 + (x1 - x0) * t
        py = y + sag * 4 * t * (1 - t)
        lantern(cv, int(px), int(py), int(rng.uniform(4, 10)), s)


def mist(cv, y, amp, color, alpha, seed, period=120):
    """紙の霧の帯。波打つ切り口。"""
    rng = np.random.default_rng(seed)
    ph1, ph2 = rng.uniform(0, 6.3, 2)
    xs = np.arange(cv.w)
    top = y + amp * np.sin(xs / period * 6.283 + ph1) + amp * .5 * np.sin(xs / (period * .43) + ph2)
    top = np.round(top / 2) * 2  # 2dotの段(切り紙の刻み)
    yy = np.arange(cv.h)[:, None]
    m = (yy >= top[None, :]).astype(np.float32)
    fade = np.clip((yy - top[None, :]) / 26, 0, 1)
    a = m * (alpha * (1 - fade * .6))
    edge = ((yy >= top[None, :]) & (yy < top[None, :] + 1)).astype(np.float32)
    col = np.broadcast_to(color, (cv.h, cv.w, 3)).copy()
    cv.over(0, 0, col, np.clip(a, 0, 1))
    cv.over(0, 0, np.broadcast_to(CREAM, (cv.h, cv.w, 3)).copy(), edge * alpha * 1.4)


def sparkles(cv, n, seed, y0, y1, color=AMBER):
    rng = np.random.default_rng(seed)
    for _ in range(n):
        x, y = int(rng.uniform(0, cv.w)), int(rng.uniform(y0, y1))
        s = int(rng.choice([1, 1, 2]))
        a = np.zeros((2 * s + 1, 2 * s + 1), np.float32); a[s, :] = .85; a[:, s] = .85; a[s, s] = 1
        cv.over(x - s, y - s, np.broadcast_to(color, a.shape + (3,)).copy(), a)


def beams(cv, seed, alpha=.07):
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:cv.h, 0:cv.w].astype(np.float32)
    acc = np.zeros((cv.h, cv.w), np.float32)
    for _ in range(max(3, cv.w // 220)):
        x = rng.uniform(0, cv.w); wd = rng.uniform(26, 60)
        d = (xx - (x + yy * .32))
        acc += ((d > 0) & (d < wd)).astype(np.float32)
    cv.over(0, 0, np.broadcast_to(MINT, (cv.h, cv.w, 3)).copy(), np.clip(acc, 0, 1) * alpha)


# ── 背景3層 ─────────────────────────────
def gradient(h, w, stops):
    ys = np.linspace(0, 1, h, dtype=np.float32)
    out = np.zeros((h, w, 3), np.float32)
    for c in range(3):
        out[..., c] = np.interp(ys, [s[0] for s in stops], [s[1][c] for s in stops])[:, None]
    # 段(紙を何枚も重ねたように、色を12段にする)
    return np.floor(out / 255 * 14) / 14 * 255


def bg_far(size):
    w, h = size
    rng = np.random.default_rng(10)
    cv = Canvas(w, h, 100, gradient(h, w, [(0, rgb('#1a4350')), (.5, rgb('#25666a')), (.85, rgb('#4a9c88')), (1, rgb('#6bb99a'))]))
    beams(cv, 11, .08)
    # 遠いモミ(淡い切り紙)
    for row, (col, hh, alpha_shadow) in enumerate(((rgb('#3f8478'), 110, .22), (rgb('#4a9484'), 88, .26))):
        x = -20 + row * 25
        while x < w + 40:
            fir(cv, x, h - 20 - row * 40, hh * rng.uniform(.8, 1.2), hh * .4, 6, [col, col * 1.1], rng=rng,
                shadow=(2, 2, alpha_shadow), edge=.45)
            x += rng.uniform(26, 50)
    mist(cv, h * .62, 10, CREAM * .85, .15, 1)
    sparkles(cv, int(w / 36), 12, h * .1, h * .7)
    return cv.image()


def bg_mid(size):
    w, h = size
    rng = np.random.default_rng(20)
    cv = Canvas(w, h, 200)
    x = -10
    while x < w + 30:   # 後列
        hh = rng.uniform(120, 175)
        fir(cv, x, h - 6, hh, hh * .42, 6, [rgb('#2f7264'), rgb('#37806f')], rng=rng)
        x += rng.uniform(40, 80)
    mist(cv, h * .70, 8, CREAM * .9, .17, 2)
    for cx in (w * .22, w * .66):
        cottage(cv, cx, h - 8, 1.0)
    x = 20
    while x < w + 30:   # 前列
        r = rng.random()
        hh = rng.uniform(90, 150)
        if r < .72:
            fir(cv, x, h + 2, hh, hh * .46, 5 + int(rng.integers(0, 2)), [JADE * 1.05, JADE_L * .95, JADE * 1.25], rng=rng)
        else:
            puff_tree(cv, x, h + 2, hh * .9, hh * .55, JADE * 1.05, rng)
        x += rng.uniform(60, 110)
    for _ in range(int(w / 140)):
        toadstool(cv, rng.uniform(10, w - 10), h - 2, rng.uniform(14, 24))
    sparkles(cv, int(w / 55), 21, h * .2, h * .85)
    for k in range(int(w / 420) + 1):
        x0 = 30 + k * 420 + rng.uniform(0, 80)
        garland(cv, x0, x0 + rng.uniform(150, 230), h * rng.uniform(.46, .56), 14, int(rng.integers(3, 5)), 1.0, 40 + k)
    return cv.image()


def bg_near(size):
    w, h = size
    rng = np.random.default_rng(30)
    cv = Canvas(w, h, 300)
    x = 10
    while x < w:
        hh = rng.uniform(190, 290)
        if rng.random() < .8:
            fir(cv, x, h + 4, hh, hh * .5, 6, [DEEP * 1.0, JADE_D * 1.0, DEEP * 1.15], rng=rng, shadow=(4, 4, .5), edge=.6)
        else:
            puff_tree(cv, x, h + 4, hh * .8, hh * .5, DEEP * 1.05, rng)
        x += rng.uniform(130, 220)
    # 手前の太い幹(縦の紙帯)
    for _ in range(int(w / 400)):
        tx = rng.uniform(30, w - 30); tw = rng.uniform(14, 24)
        cv.rect(tx, 0, tw, h, BARK * .62, shadow=(4, 0, .5), edge=.5, shade=.1)
        for k in range(int(h / 34)):
            ky = rng.uniform(0, h)
            cv.rect(tx + 2 + rng.uniform(0, tw - 8), ky, 2, rng.uniform(6, 14), BARK * .4, shadow=None, edge=0, shade=0)
    mist(cv, h * .8, 6, CREAM * .85, .14, 3, 160)
    sparkles(cv, int(w / 70), 31, h * .25, h * .9)
    for k in range(int(w / 520) + 1):
        x0 = 60 + k * 520 + rng.uniform(0, 120)
        garland(cv, x0, x0 + rng.uniform(220, 320), h * rng.uniform(.38, .5), 22, int(rng.integers(3, 6)), 1.25, 60 + k)
    return cv.image()


# ── 既存の絵を和紙にする ─────────────────────────────
def stone_layers(mask, seed):
    """石の塊を、外側から内側へ色の違う紙を重ねた等高線のような層にする。mask: bool(h,w) → RGBA(float)"""
    h, w = mask.shape
    m = mask.copy()
    depth = np.zeros((h, w), np.float32)
    cur = m.copy()
    for d in range(1, 70):
        er = cur.copy()
        er[1:, :] &= cur[:-1, :]; er[:-1, :] &= cur[1:, :]
        er[:, 1:] &= cur[:, :-1]; er[:, :-1] &= cur[:, 1:]
        depth[cur & ~er] = d
        cur = er
        if not cur.any():
            break
    depth[cur] = 70
    # はさみで切ったような、少しのゆらぎ
    low, fib = paper_texture(h, w, seed)
    depth = depth + np.round(low * .9)
    bands = np.zeros((h, w), np.int32)
    cuts = [1, 3, 8, 14, 22, 30, 38, 46, 54, 62]   # 縁から何ドット目で紙が替わるか
    for k, c in enumerate(cuts):
        bands += (depth >= c).astype(np.int32)
    deep_a, deep_b = rgb('#2c5a4e'), rgb('#234a41')
    palette = [CREAM * .96, MINT * .95, JADE_L * .9, JADE * .95, deep_a, deep_b, deep_a * .93, deep_b * .93,
               deep_a * .86, deep_b * .86, deep_a * .8]
    col = np.zeros((h, w, 3), np.float32)
    for k, c in enumerate(palette):
        col[bands == k] = c
    # 紙の重なりの影: 層の境目の内側1ドットを暗く
    for c in cuts[1:]:
        edge = (depth >= c) & (depth < c + 1)
        col[edge] *= .72
    col *= (1 + .05 * low)[..., None]
    col += (fib * 26)[..., None]
    # 上に面した縁は、苔の紙(ぎざぎざの縁)
    above = np.zeros_like(mask); above[1:, :] = mask[:-1, :]
    top_exposed = mask & ~above
    for x in range(w):
        ys = np.where(top_exposed[:, x])[0]
        for y0 in ys:
            depth_m = 3 + (2 if (x // 2) % 2 == 0 else 0) + (1 if (x // 7) % 3 == 0 else 0)
            for dy in range(depth_m):
                if y0 + dy < h and mask[y0 + dy, x]:
                    shade = .85 + .15 * (1 - dy / depth_m)
                    col[y0 + dy, x] = np.array([96, 168, 104], np.float32) * shade
            col[y0, x] = CREAM
    out = np.zeros((h, w, 4), np.float32)
    out[..., :3] = np.clip(col, 0, 255)
    out[..., 3] = mask * 255
    return out


def paper_filter(src, seed, remap=True, outline=True, shadow=True, strength=1.0, keep_hue=False):
    """元の絵(RGBA)を、和紙の色・繊維・白い切り口・足元の影にする。"""
    im = np.asarray(src.convert('RGBA'), dtype=np.float32)
    a = im[..., 3] / 255
    h, w = a.shape
    col = im[..., :3].copy()
    lum = (col[..., 0] * .2126 + col[..., 1] * .7152 + col[..., 2] * .0722) / 255
    if remap:
        r, g, b = col[..., 0], col[..., 1], col[..., 2]
        red = (r > g * 1.35) & (r > b * 1.2) & (r > 90)       # とげ・きのこなど赤い紙は残す
        t = np.clip(lum, 0, 1)
        stops = [(0, INK), (.30, DEEP), (.50, JADE), (.68, JADE_L), (.85, MINT), (1, CREAM)]
        mapped = np.zeros_like(col)
        for c in range(3):
            mapped[..., c] = np.interp(t, [s[0] for s in stops], [s[1][c] for s in stops])
        # 赤い紙は、少し朱に寄せる(読めるよう明るさは元のまま)
        redpaper = np.clip(np.stack([60 + 195 * t, 28 + 90 * t, 24 + 70 * t], axis=-1), 0, 255)
        mapped = np.where(red[..., None], redpaper, mapped)
        # 段(紙の枚数)にそろえる
        mapped = np.floor(mapped / 255 * 16 + .5) / 16 * 255
        col = col * (1 - strength) + mapped * strength
    low, fib = paper_texture(h, w, seed)
    col *= (1 + .05 * low)[..., None]
    col += (fib * 30)[..., None] * (a[..., None] > 0)
    m = (a > .5).astype(np.float32)
    if outline:
        up = np.zeros_like(m); up[1:, 1:] = m[:-1, :-1]
        dn = np.zeros_like(m); dn[:-1, :-1] = m[1:, 1:]
        hi = (m > 0) & (up == 0)
        lo = (m > 0) & (dn == 0) & ~hi
        col = np.where(hi[..., None], col * .35 + CREAM * .65, col)
        col = np.where(lo[..., None], col * .72, col)
    out = np.zeros((h, w, 4), np.float32)
    out[..., :3] = np.clip(col, 0, 255)
    out[..., 3] = a * 255
    if shadow:
        sh = np.zeros_like(m); sh[2:, 2:] = m[:-2, :-2]
        sa = np.clip(sh - m, 0, 1) * .38
        fill = sa > out[..., 3] / 255
        out[..., :3] = np.where(fill[..., None], INK, out[..., :3])
        out[..., 3] = np.where(fill, sa * 255, out[..., 3])
    return Image.fromarray(np.clip(out, 0, 255).round().astype(np.uint8), 'RGBA')


def enemy_filter(src, seed):
    """敵は色を保つ(見分けが大事)。切り口・繊維・影だけ紙にする。"""
    im = np.asarray(src.convert('RGBA'), dtype=np.float32)
    a = im[..., 3] / 255
    h, w = a.shape
    col = im[..., :3]
    # 少しなじませる: 暖かい和紙の色を3割まぜて、彩度の強い色を少しやわらげる
    grey = col.mean(axis=2, keepdims=True)
    col = col * .82 + grey * .18
    col = col * .88 + CREAM * .12
    col = np.floor(col / 255 * 20 + .5) / 20 * 255
    low, fib = paper_texture(h, w, seed)
    col = col * (1 + .04 * low)[..., None] + (fib * 22)[..., None]
    m = (a > .5).astype(np.float32)
    up = np.zeros_like(m); up[1:, 1:] = m[:-1, :-1]
    dn = np.zeros_like(m); dn[:-1, :-1] = m[1:, 1:]
    hi = (m > 0) & (up == 0)
    lo = (m > 0) & (dn == 0) & ~hi
    col = np.where(hi[..., None], col * .45 + CREAM * .55, col)
    col = np.where(lo[..., None], col * .7, col)
    out = np.zeros((h, w, 4), np.float32)
    out[..., :3] = np.clip(col, 0, 255); out[..., 3] = a * 255
    sh = np.zeros_like(m); sh[2:, 2:] = m[:-2, :-2]
    sa = np.clip(sh - m, 0, 1) * .45
    fill = sa > out[..., 3] / 255
    out[..., :3] = np.where(fill[..., None], INK, out[..., :3])
    out[..., 3] = np.where(fill, sa * 255, out[..., 3])
    return Image.fromarray(np.clip(out, 0, 255).round().astype(np.uint8), 'RGBA')


def run(preview=False):
    out = Path('/tmp/papercraft_preview') if preview else ART
    (out / 'Stage06').mkdir(parents=True, exist_ok=True)
    (out / 'Enemies').mkdir(parents=True, exist_ok=True)
    # 背景(サイズは元の絵と同じ)
    for name, fn in (('bg_0', bg_far), ('bg_1', bg_mid), ('bg_2', bg_near)):
        size = Image.open(SRC / 'Stage06' / f'{name}.png').size
        fn(size).save(out / 'Stage06' / f'{name}.png')
        print(name, size)
    # 地形・壊れる壁・飾り
    rows = (ROOT / 'Project/Assets/Data/stage06.txt').read_text(encoding='utf-8').rstrip('\n').split('\n')

    def tile(tx, ty):
        return rows[ty][tx] if 0 <= ty < len(rows) and 0 <= tx < len(rows[ty]) else '.'

    def px(mask_tiles):
        return np.kron(mask_tiles.astype(np.uint8), np.ones((16, 16), np.uint8)).astype(bool)

    for f in sorted((SRC / 'Stage06').glob('terrain_*.png')):
        i = int(f.stem.split('_')[1])
        orig = Image.open(f).convert('RGBA')
        w, h = orig.size
        cols, rws = w // 16, h // 16
        stone = np.array([[tile(i * 32 + x, y) in '#o' for x in range(cols)] for y in range(rws)])
        cracked = np.array([[tile(i * 32 + x, y) == 'C' for x in range(cols)] for y in range(rws)])
        sp = px(stone)
        arr = np.asarray(orig).copy()
        clear = sp.copy()
        # 石の上下に飛び出した苔・しずくは、新しい縁取りと重なるので消す
        for y in range(rws):
            for x in range(cols):
                if tile(i * 32 + x, y) in '.C':
                    if tile(i * 32 + x, y - 1) in '#o':
                        clear[y * 16:y * 16 + 6, x * 16:x * 16 + 16] = True
                    if tile(i * 32 + x, y + 1) in '#o':
                        clear[y * 16 + 13:y * 16 + 16, x * 16:x * 16 + 16] = True
        arr[clear] = 0
        filt = np.asarray(paper_filter(Image.fromarray(arr, 'RGBA'), 400 + i, shadow=False)).copy()
        layers = stone_layers(sp, 500 + i)
        filt = np.where(sp[..., None], layers.round().astype(np.uint8), filt)
        # 石のかたまりと、そのほかの紙(足場・とげ)の足もとの影
        solid = (filt[..., 3] > 127).astype(np.float32)
        sh = np.zeros_like(solid); sh[2:, 2:] = solid[:-2, :-2]
        sa = np.clip(sh - solid, 0, 1) * .4
        fill = (sa > 0) & (filt[..., 3] == 0)
        filt[fill] = np.concatenate([INK, [0]]).astype(np.uint8)
        filt[fill, 3] = (sa[fill] * 255).astype(np.uint8)
        Image.fromarray(filt, 'RGBA').save(out / 'Stage06' / f.name)
    for f in sorted((SRC / 'Stage06').glob('breakable_*.png')):
        i = int(f.stem.split('_')[1])
        orig = Image.open(f).convert('RGBA')
        w, h = orig.size
        cols, rws = w // 16, h // 16
        cr = px(np.array([[tile(i * 32 + x, y) == 'C' for x in range(cols)] for y in range(rws)]))
        lay = stone_layers(cr, 700 + i)
        lay[..., :3] = lay[..., :3] * .55 + CREAM * .45          # ひびの入った紙は、まわりより白っぽい
        rng = np.random.default_rng(900 + i)
        img = Image.fromarray(np.clip(lay, 0, 255).astype(np.uint8), 'RGBA')
        d = ImageDraw.Draw(img)
        for y in range(rws):
            for x in range(cols):
                if tile(i * 32 + x, y) != 'C':
                    continue
                X, Y = x * 16, y * 16
                pts = [(X + rng.integers(3, 8), Y + 1)]
                for _ in range(3):
                    pts.append((pts[-1][0] + int(rng.integers(-3, 5)), pts[-1][1] + int(rng.integers(3, 6))))
                d.line(pts, fill=(34, 24, 28, 255), width=1)
                bx, by = pts[1]
                d.line([(bx, by), (bx + int(rng.integers(3, 7)), by + int(rng.integers(1, 4)))], fill=(34, 24, 28, 255), width=1)
        img.save(out / 'Stage06' / f.name)
    for f in sorted((SRC / 'Stage06').glob('deco_*.png')):
        paper_filter(Image.open(f), 600, remap=False, strength=0).save(out / 'Stage06' / f.name)
    # 敵4種(第6面だけの敵)。1枚が96x96を8コマ並べた絵なので、コマごとに処理して継ぎ目をはみ出さない
    for f in sorted((SRC / 'Enemies').glob('*.png')):
        sheet = Image.open(f).convert('RGBA')
        res = Image.new('RGBA', sheet.size, (0, 0, 0, 0))
        for k in range(sheet.width // 96):
            cell = sheet.crop((k * 96, 0, k * 96 + 96, sheet.height))
            res.paste(enemy_filter(cell, 800 + k), (k * 96, 0))
        res.save(out / 'Enemies' / f.name)
    print('done ->', out)


if __name__ == '__main__':
    run(preview=len(sys.argv) > 1 and sys.argv[1] == 'preview')
