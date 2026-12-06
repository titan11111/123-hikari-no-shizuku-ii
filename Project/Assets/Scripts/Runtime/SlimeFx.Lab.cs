using System.Collections.Generic;
using UnityEngine;

namespace SlimeVania
{
    /// <summary>
    /// VFX LAB（HTML版 vfx-lab）の演出をUnityへ移したもの。
    /// 三日月の斬撃と残像、命中の多層発光、ダッシュの多重残像、急降下の地面衝撃波、締めの星。
    /// 当たり判定や数値には触らない。見た目だけ。
    /// </summary>
    public sealed partial class SlimeFx
    {
        const int SlashSize = 88;

        sealed class Slash
        {
            public SpriteRenderer R; public Texture2D Tex; public Color32[] Buf;
            public Vector2 Offset; public int Dir, T, Max, Ghosts; public float A0, A1, Radius, Width;
            public Color32[] Cols; public bool On;
        }

        sealed class Ghost { public SpriteRenderer R; public int T, Max; public float Alpha; }

        struct Wave { public float X, Y; public int Dir, T; }

        readonly List<Slash> slashes = new List<Slash>();
        readonly List<Ghost> labGhosts = new List<Ghost>();
        readonly List<Wave> waves = new List<Wave>();
        Sprite star;
        int labTick, ghostStamp = -1;
        Vector2 lastCenter;

        static readonly Color32[] SlashGold = { C(0xffffff), C(0xfff6c0), C(0xffc060), C(0xff7a30) };
        static readonly Color32[] SlashBlue = { C(0xffffff), C(0xd8f0ff), C(0x8fc8ff), C(0x4a7aff) };
        static readonly Color32[] SlashHeavy = { C(0xffffff), C(0xfff2a0), C(0xffb040), C(0xff6a20), C(0xb02a10) };
        static readonly Color HotWhite = new Color32(0xff, 0xff, 0xff, 255), HotPale = new Color32(0xff, 0xf6, 0xc0, 255),
            HotGold = new Color32(0xff, 0xc0, 0x60, 255), HotOrange = new Color32(0xff, 0x7a, 0x30, 255),
            Droplet = new Color32(0x5e, 0xc8, 0xff, 255), Earth = new Color32(0xc8, 0xb0, 0x90, 255);

        static Color32 C(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8 & 255), (byte)(hex & 255), 255);
        static float Rnd(float a, float b) => Random.Range(a, b);

        // ── 呼び出し口 ─────────────────────────────

        void LabMove(MoveEvent kind, Vector2 at, int dir)
        {
            switch (kind)
            {
                case MoveEvent.Combo1:
                    AddSlash(at, dir, -1.4f, .9f, 20, 5, 12, 3, SlashGold);
                    Flare(at + new Vector2(dir * 10, 0), new Color(1, 1, 1, .7f), .35f, 5);
                    break;
                case MoveEvent.Combo2:
                    AddSlash(at, dir, 1.2f, -1f, 21, 5, 12, 3, SlashGold);
                    break;
                case MoveEvent.Combo3:
                    // 交差斬り：金の三日月と青の三日月を重ねる
                    Converge(at + new Vector2(dir * 8, 0), 14, 20, HotPale);
                    AddSlash(at, dir, -1.5f, 1.5f, 26, 7, 13, 3, SlashGold);
                    AddSlash(at, dir, 1.5f, -1.5f, 23, 6, 14, 3, SlashBlue);
                    flashAlpha = Mathf.Max(flashAlpha, .06f);
                    break;
                case MoveEvent.Dash:
                    for (int i = 0; i < 10; i++)
                        if (Spawn(at + new Vector2(Rnd(-20, 30), Rnd(2, 22)), new Vector2(-dir * Rnd(6, 10), 0), new Color(.85f, .95f, 1f), 6, 1, 0, true) is Particle p)
                        { p.Streak = true; p.R.transform.rotation = Quaternion.Euler(0, 0, dir > 0 ? 180 : 0); }
                    break;
                case MoveEvent.Plunge:
                    Converge(at, 12, 18, HotPale);
                    break;
                case MoveEvent.PlungeLand:
                case MoveEvent.GiantStomp:
                    bool giant = kind == MoveEvent.GiantStomp;
                    FlatRing(at, HotPale, giant ? 4.2f : 2.6f, 20);
                    Ring(at + new Vector2(0, 4), new Color(1, 1, 1, .9f), giant ? 1.6f : .9f, 12);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        for (int i = 0; i < 10; i++)
                        {
                            var c = i % 3 == 0 ? HotWhite : i % 3 == 1 ? HotPale : Earth;
                            if (Spawn(at + new Vector2(s * Rnd(4, 16), 1), new Vector2(s * Rnd(1.5f, 4.5f), Rnd(.5f, 2.6f)), c, (int)Rnd(18, 30), 2, .16f, i % 3 != 2) is Particle p) p.Heavy = true;
                        }
                        waves.Add(new Wave { X = at.x, Y = at.y, Dir = s, T = 0 });
                    }
                    break;
                case MoveEvent.Slash:
                    // 乗っ取った騎士の剣は「強攻撃」の見た目：大きな三日月と床の衝撃波と破片
                    AddSlash(at - new Vector2(dir * 18, 0), dir, -1.6f, 1.4f, 30, 8, 16, 4, SlashHeavy);
                    FlatRing(at + new Vector2(0, -16), HotPale, 2.2f, 20);
                    for (int i = 0; i < 12; i++)
                        if (Spawn(at + new Vector2(0, -16), new Vector2(Rnd(-2.4f, 2.4f), Rnd(1.2f, 3.4f)), Earth, 40, 2, .2f, false) is Particle p) p.Heavy = true;
                    break;
            }
        }

        /// <summary>命中したときだけ：白い芯、向きのある火花、輪、スライムのしずく。</summary>
        void LabImpact(Vector2 at, int dir, int amount)
        {
            Flare(at, new Color(1, 1, 1, .9f), .55f, 6);
            Flare(at, new Color(1, .95f, .7f, .7f), .35f, 8);
            for (int i = 0; i < 14; i++)
            {
                float a = (dir >= 0 ? 0 : Mathf.PI) + Rnd(-.95f, .95f);
                var c = i % 4 == 0 ? HotWhite : i % 4 == 1 ? HotPale : i % 4 == 2 ? HotGold : HotOrange;
                if (Spawn(at, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Rnd(1.6f, 4.5f), c, 14, 1, 0, true) is Particle p)
                { p.Streak = true; p.R.transform.rotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg); }
            }
            for (int i = 0; i < 4; i++)
                if (Spawn(at, new Vector2(Rnd(-1.4f, 1.4f), Rnd(1f, 2.4f)), Droplet, 24, 2, .16f, false) is Particle p) p.Heavy = true;
            Ring(at, new Color(1, .9f, .6f, .9f), .4f + amount * .02f, 10);
            if (amount >= 18) Stars(at, 10);
        }

        void LabTick(SlimeMotor motor)
        {
            labTick++;
            lastCenter = Center(motor);

            foreach (var s in slashes)
            {
                if (!s.On) continue;
                s.T++;
                if (s.T >= s.Max) { s.On = false; s.R.enabled = false; continue; }
                s.R.transform.position = new Vector3(Mathf.Round(lastCenter.x + s.Offset.x), Mathf.Round(lastCenter.y + s.Offset.y), 0);
                Paint(s);
            }

            for (int i = waves.Count - 1; i >= 0; i--)
            {
                var w = waves[i];
                w.T++; w.X += w.Dir * 5;
                if (w.T % 2 == 0)
                {
                    var at = new Vector2(w.X, w.Y);
                    float k = 1 - w.T / 18f;
                    Spawn(at + new Vector2(0, Rnd(0, 4)), new Vector2(0, Rnd(.6f, 1.8f) * k), HotPale, 12, 2, .05f, true);
                    Spawn(at, new Vector2(w.Dir * Rnd(.2f, .8f), Rnd(.1f, .6f)), new Color(.7f, .66f, .6f), 18, 3, -.01f, false);
                }
                if (w.T >= 18) waves.RemoveAt(i); else waves[i] = w;
            }

            foreach (var g in labGhosts)
            {
                if (!g.R.enabled) continue;
                g.T++;
                if (g.T >= g.Max) { g.R.enabled = false; continue; }
                var c = g.R.color; c.a = g.Alpha * (1 - g.T / (float)g.Max); g.R.color = c;
            }
        }

        void LabDraw(Sprite pose, Vector3 slime, SlimeMotor motor)
        {
            if (ghostStamp == labTick || pose == null || motor.InMachine) return;
            if (world.DashTime > 0)
            {
                ghostStamp = labTick;
                AddGhost(pose, slime, motor.Dir, labTick % 2 == 0 ? new Color32(0x7a, 0xd8, 0xff, 255) : new Color32(0xc8, 0xf0, 0xff, 255), 1.35f, .78f, 14, .6f);
                if (labTick % 3 == 0) Dust((Vector2)slime, 2, 1.4f);
            }
            else if (world.Plunging)
            {
                ghostStamp = labTick;
                AddGhost(pose, slime, motor.Dir, new Color32(0xff, 0xe0, 0x70, 255), .8f, 1.3f, 8, .5f);
            }
        }

        // ── 部品 ─────────────────────────────

        void AddSlash(Vector2 at, int dir, float a0, float a1, float radius, float width, int life, int ghostCount, Color32[] cols)
        {
            Slash s = null;
            foreach (var x in slashes) if (!x.On) { s = x; break; }
            if (s == null)
            {
                if (slashes.Count >= 8) return;
                s = new Slash();
                s.Tex = new Texture2D(SlashSize, SlashSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                s.Buf = new Color32[SlashSize * SlashSize];
                s.R = New(Sprite.Create(s.Tex, new Rect(0, 0, SlashSize, SlashSize), new Vector2(.5f, .5f), 1, 0, SpriteMeshType.FullRect), 15, Color.white, true);
                slashes.Add(s);
            }
            s.On = true; s.R.enabled = true; s.T = 0; s.Max = life; s.Ghosts = ghostCount;
            s.Dir = dir; s.A0 = a0; s.A1 = a1; s.Radius = radius; s.Width = width; s.Cols = cols;
            s.Offset = at - lastCenter;
            s.R.transform.position = new Vector3(Mathf.Round(at.x), Mathf.Round(at.y), 0);
            Paint(s);
        }

        /// <summary>三日月を1枚の小さな絵に描く。外側の縁が白、内へ黄→橙。遅れて追う残像つき。</summary>
        void Paint(Slash s)
        {
            var buf = s.Buf;
            System.Array.Clear(buf, 0, buf.Length);
            float u = s.T / (float)s.Max, half = SlashSize / 2f;
            for (int gh = s.Ghosts; gh >= 0; gh--)
            {
                float uu = Mathf.Max(0, u - gh * .08f), sweep = Mathf.Min(1, uu / .35f), fade = uu < .35f ? 1 : 1 - (uu - .35f) / .65f;
                if (fade <= 0 || sweep <= 0) continue;
                float alpha = fade * (gh == 0 ? 1 : .35f / gh), wMax = s.Width * (gh == 0 ? 1 : .7f) * (uu < .35f ? 1 : fade);
                float a1 = s.A0 + (s.A1 - s.A0) * sweep;
                int steps = Mathf.Max(12, Mathf.RoundToInt(Mathf.Abs(a1 - s.A0) * s.Radius * 1.6f));
                for (int i = 0; i <= steps; i++)
                {
                    float f = i / (float)steps, a = s.A0 + (a1 - s.A0) * f;
                    // 先端が太く、根元へ細くなる
                    float th = Mathf.Max(1, wMax * (.2f + .8f * Mathf.Sin(Mathf.PI * Mathf.Lerp(.15f, .62f, f))));
                    float ca = Mathf.Cos(a) * s.Dir, sa = -Mathf.Sin(a);
                    for (float d = 0; d < th; d += .6f)
                    {
                        float r = s.Radius - d;
                        int x = Mathf.RoundToInt(half + ca * r), y = Mathf.RoundToInt(half + sa * r);
                        if (x < 0 || y < 0 || x >= SlashSize || y >= SlashSize) continue;
                        int band = Mathf.Min(s.Cols.Length - 1, (int)(d / th * s.Cols.Length));
                        var c = s.Cols[band];
                        byte al = (byte)(255 * alpha);
                        ref var dst = ref buf[y * SlashSize + x];
                        if (al >= dst.a) dst = new Color32(c.r, c.g, c.b, al);
                    }
                }
            }
            s.Tex.SetPixels32(buf);
            s.Tex.Apply(false);
        }

        void AddGhost(Sprite pose, Vector3 at, int dir, Color color, float sx, float sy, int life, float alpha)
        {
            Ghost g = null;
            foreach (var x in labGhosts) if (!x.R.enabled) { g = x; break; }
            if (g == null)
            {
                if (labGhosts.Count >= 24) return;
                g = new Ghost { R = New(null, 9, Color.clear, true) };
                labGhosts.Add(g);
            }
            g.R.enabled = true; g.R.sprite = pose; g.R.flipX = dir < 0;
            g.R.transform.position = at + new Vector3(0, 12 * sy, 0);
            g.R.transform.localScale = new Vector3(sx, sy, 1);
            color.a = alpha; g.R.color = color; g.Alpha = alpha; g.T = 0; g.Max = life;
        }

        /// <summary>まわりから光が集まる（ため）。</summary>
        void Converge(Vector2 at, int count, float radius, Color color)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Rnd(0, Mathf.PI * 2), r = radius * Rnd(.6f, 1f);
                var from = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                Spawn(from, (at - from) / 8.5f, color, 10, 1, 0, true);
            }
        }

        /// <summary>地面に沿って広がる、つぶれた輪。</summary>
        void FlatRing(Vector2 at, Color color, float scale, int life)
        {
            if (Spawn(at, Vector2.zero, color, life, .1f, 0, true, ring) is Particle p) { p.Grow = scale; p.Squash = .2f; }
        }

        /// <summary>締めの一撃：きらっと星が散る。</summary>
        void Stars(Vector2 at, int count)
        {
            if (star == null)
                star = MakeSprite(5, 5, (x, y) => (x == 2 || y == 2) ? Color.white : Color.clear);
            flashAlpha = Mathf.Max(flashAlpha, .1f);
            for (int i = 0; i < count; i++)
            {
                float a = Rnd(0, Mathf.PI * 2);
                var c = i % 3 == 0 ? HotWhite : i % 3 == 1 ? new Color(1, .88f, .44f) : new Color(1, .7f, .13f);
                if (Spawn(at, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Rnd(1f, 3f), c, 30, 1, -.03f, true, star) is Particle p) p.Heavy = true;
            }
        }
    }
}
