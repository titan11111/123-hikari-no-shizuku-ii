using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlimeVania
{
    /// <summary>
    /// VFX LAB(HTML版 vfx-lab)の技の演出を、さらに派手にして移したもの。
    /// 予備動作(光が集まる) → 発動 → 余韻。色は 白→黄→橙 などの多層。
    /// </summary>
    public sealed partial class SlimeMagicFx
    {
        public SlimeFx Screen;
        readonly List<(float at, Action run)> later = new List<(float, Action)>();
        float labClock;
        System.Random rng = new System.Random(7);

        static Color H(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8 & 255), (byte)(hex & 255), 255);
        static readonly Color[] Gold = { H(0xffffff), H(0xfff6c0), H(0xffc060), H(0xff7a30) };
        static readonly Color[] WaveC = { H(0xffffff), H(0xbff8ff), H(0x49c8ff), H(0x2a5aff) };
        static readonly Color[] FireC = { H(0xffffff), H(0xfff2a0), H(0xffb040), H(0xff6a20), H(0xc8281a) };
        static readonly Color[] Elec = { H(0xffffff), H(0xbfe8ff), H(0x5aa8ff), H(0x5a7aff) };
        static readonly Color[] IceC = { H(0xffffff), H(0xd8f6ff), H(0x8fd8ff), H(0x4a8ad8) };
        static readonly Color[] Smoke = { H(0x5a4a4a), H(0x3a3036) };

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        void P(Vector2 at, Vector2 v, Color[] cols, float life, float size, float size1 = -1, Vector2 acc = default, float drag = 1, Sprite s = null, float spin = 0) =>
            bits.Add(new Bit { S = s ?? dot, P = at, V = v, A = acc, Drag = drag, Cols = cols, C = cols[0], Life = life, Max = life,
                Size = Vector2.one * size, Size1 = Vector2.one * (size1 < 0 ? size : size1), Shrink = size1 >= 0, Spin = spin });

        void Spray(Vector2 at, int n, float dir, float spread, float speed, Color[] cols, float life, float size, Vector2 acc = default, float drag = .96f)
        {
            for (int i = 0; i < n; i++)
            {
                float a = dir + R(-spread, spread) * .5f, s = speed * R(.35f, 1);
                P(at, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * s, cols, life * R(.6f, 1), size, 0, acc, drag);
            }
        }

        /// <summary>光が手元へ集まる(ため)。</summary>
        void Converge(Vector2 at, int n, float radius, Color[] cols)
        {
            for (int i = 0; i < n; i++)
            {
                float a = R(0, 6.28f), r = radius * R(.6f, 1);
                var from = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                P(from, (at - from) / 12f, cols, 12, 2, 1);
            }
        }

        void RingAt(Vector2 at, Color c, float size, float grow, float life, float squash = 1) =>
            bits.Add(new Bit { S = ring, P = at, V = Vector2.zero, C = c, Life = life, Max = life, Size = new Vector2(size, size * squash), Grow = grow, Drag = 1 });

        void Glow(Vector2 at, Color c, float size, float life) =>
            bits.Add(new Bit { S = ball, P = at, C = c, Life = life, Max = life, Size = Vector2.one * size, Size1 = Vector2.one * size * .3f, Shrink = true, Drag = 1 });

        void Later(float ticks, Action run) => later.Add((labClock + ticks, run));

        void Line(Vector2 a, Vector2 b, Color c, float width, float life)
        {
            var d = b - a;
            bits.Add(new Bit { S = dot, P = (a + b) / 2, C = c, Life = life, Max = life, Size = new Vector2(d.magnitude + 1, width), Angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, Drag = 1 });
        }

        /// <summary>ギザギザの稲妻と枝分かれ。</summary>
        void Bolt(Vector2 from, Vector2 to, float jag, float life, float width)
        {
            int n = Mathf.Max(4, (int)(Vector2.Distance(from, to) / 7));
            var prev = from;
            for (int i = 1; i <= n; i++)
            {
                float u = i / (float)n;
                var next = Vector2.Lerp(from, to, u) + (i == n ? Vector2.zero : new Vector2(R(-.5f, .5f) * jag, R(-1, 1)));
                Line(prev, next, new Color(.35f, .55f, 1f, .7f), width + 3, life);
                Line(prev, next, Color.white, width, life);
                if (i > 1 && i < n - 1 && rng.NextDouble() < .3)
                {
                    float a = Mathf.Atan2(to.y - from.y, to.x - from.x) + (rng.NextDouble() < .5 ? -1 : 1) * R(.5f, 1.2f), L = R(8, 20);
                    var mid = next + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * L * .5f + new Vector2(R(-2, 2), 0);
                    var end = next + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * L;
                    Line(next, mid, Elec[1], 1, life * .8f);
                    Line(mid, end, Elec[2], 1, life * .8f);
                }
                prev = next;
            }
        }

        /// <summary>床から生える氷の結晶。しばらくして砕ける。</summary>
        void Crystal(Vector2 foot, float height, float width, float lean, float life)
        {
            for (int i = 0; i < height; i += 2)
            {
                float u = i / height, w = Mathf.Max(1, width * (1 - u));
                var at = foot + new Vector2(lean * i, i);
                float delay = u * 6;
                Later(delay, () =>
                {
                    bits.Add(new Bit { S = dot, P = at, C = IceC[3], Life = life - delay, Max = life - delay, Size = new Vector2(w * 2, 2), Drag = 1 });
                    bits.Add(new Bit { S = dot, P = at + new Vector2(.5f, 0), C = IceC[2], Life = life - delay, Max = life - delay, Size = new Vector2(Mathf.Max(1, w - 1), 2), Drag = 1 });
                });
            }
            Later(life, () =>
            {
                for (int i = 0; i < 16; i++)
                    P(foot + new Vector2(R(-width, width), R(0, height)), new Vector2(R(-1.6f, 1.6f), R(1, 4)), IceC, 30, R(2, 4), 1, new Vector2(0, -.18f), .98f, null, R(-20, 20));
                for (int i = 0; i < 6; i++) P(foot + new Vector2(0, height / 2), new Vector2(R(-.5f, .5f), R(.2f, .8f)), new[] { H(0xe8fbff), H(0xa6ecff) }, 26, 3, 8);
            });
        }

        void LabTick(float step)
        {
            labClock += step;
            for (int i = later.Count - 1; i >= 0; i--)
            {
                if (later[i].at > labClock) continue;
                var run = later[i].run;
                later.RemoveAt(i);
                run();
            }
            // 飛んでいる魔法の光の軌跡
            foreach (var s in world.Spells)
            {
                var p = new Vector2((float)s.X, -(float)s.Y);
                if (s.Kind == SpellKind.Wave)
                {
                    P(p, new Vector2(-s.Dir * R(.5f, 1.5f), R(-.4f, .4f)), WaveC, 14, 3, 0);
                    if (rng.NextDouble() < .5) P(p + new Vector2(0, R(-6, 6)), new Vector2(-s.Dir * R(2, 4), 0), WaveC, 8, 1);
                }
                else if (s.Kind == SpellKind.Fire)
                {
                    for (int i = 0; i < 2; i++) P(p + new Vector2(R(-3, 3), R(-3, 3)), new Vector2(-s.Dir * R(.3f, 1), R(.4f, 1.2f)), FireC, R(12, 20), R(3, 5), 1, new Vector2(0, .05f), .95f);
                    if (rng.NextDouble() < .3) P(p, new Vector2(R(-.5f, .5f), R(.8f, 1.6f)), new[] { H(0xffe070), H(0xff8a30) }, 30, 1);
                }
            }
        }

        /// <summary>派手版。true なら元の演出は出さない。</summary>
        bool LabCast(SpellKind kind, Vector2 a, Vector2 b, int dir)
        {
            var hand = a + new Vector2(dir * 8, -2);
            switch (kind)
            {
                case SpellKind.Wave:
                    play("cast");
                    Converge(hand, 14, 24, WaveC);
                    Glow(hand, WaveC[1], 2.4f, 10);
                    RingAt(hand, WaveC[2], .25f, .05f, 12);
                    RingAt(hand, Color.white, .15f, .03f, 8);
                    Spray(hand, 10, dir > 0 ? 0 : Mathf.PI, 1.2f, 3.5f, WaveC, 12, 2, default, .9f);
                    Screen?.Kick(.25f, .06f);
                    return true;
                case SpellKind.Fire:
                    play("fire");
                    for (int t = 0; t < 22; t += 2)
                    {
                        int tt = t;
                        Later(tt, () =>
                        {
                            for (int i = 0; i < 4; i++)
                                P(hand + new Vector2(0, R(-3, 3)), new Vector2(dir * R(2.6f, 4.6f), R(-.4f, 1.1f)), FireC, R(16, 26), R(3, 6), 1, new Vector2(0, .06f), .95f);
                            if (tt % 4 == 0) P(hand + new Vector2(dir * R(10, 50), R(-4, 6)), new Vector2(dir * R(.2f, 1), R(.8f, 1.8f)), new[] { H(0xffe070), H(0xff8a30) }, R(24, 40), 1, -1, new Vector2(0, .02f));
                        });
                    }
                    Later(20, () => { for (int i = 0; i < 6; i++) P(hand + new Vector2(dir * R(0, 40), R(0, 8)), new Vector2(0, .5f), Smoke, 30, 3, 9); });
                    Glow(hand, FireC[2], 3, 14);
                    Screen?.Kick(.3f, .05f);
                    return true;
                case SpellKind.Thunder:
                    play("thunder");
                    for (int i = 0; i < 6; i++) Line(hand, hand + new Vector2(R(-8, 8), R(6, 14)), Elec[1], 1, 3);
                    for (int k = 0; k < 3; k++)
                    {
                        int kk = k;
                        Later(4 + k * 6, () =>
                        {
                            var top = b + new Vector2(R(-20, 20), 120);
                            Bolt(top, b + new Vector2(R(-3, 3), 0), 16, 10, 2);
                            Glow(b, Elec[1], 4, 12);
                            RingAt(b + new Vector2(0, -10), Elec[1], .3f, .08f, 12, .3f);
                            for (int i = 0; i < 12; i++) { float an = R(0, 6.28f); P(b + new Vector2(Mathf.Cos(an) * 8, Mathf.Sin(an) * 12), new Vector2(R(-1.6f, 1.6f), R(-1.6f, 1.6f)), Elec, R(6, 12), 2); }
                            Screen?.Kick(.6f, .18f, kk == 0 ? 3 : 0);
                        });
                    }
                    return true;
                case SpellKind.Ice:
                    play("freeze");
                    Converge(hand, 10, 16, IceC);
                    for (int i = 0; i < 5; i++)
                    {
                        int ii = i;
                        Later(i * 5, () =>
                        {
                            var foot = new Vector2(a.x + dir * (20 + ii * 16), a.y - 6);
                            Crystal(foot, 18 + ii * 6, 4 + ii, dir * .15f * (ii % 2 == 0 ? 1 : -1), 34 - ii * 3);
                            RingAt(foot, IceC[1], .25f + ii * .05f, .05f, 10, .3f);
                            Spray(foot, 6, Mathf.PI / 2, 2, 1.8f, IceC, 14, 1);
                            Screen?.Kick(.2f, 0);
                        });
                    }
                    return true;
                case SpellKind.Special:
                    play("laser");
                    Converge(hand, 30, 36, new[] { H(0xffffff), H(0xbff8ff), H(0x49c8ff), H(0x7a5aff) });
                    Screen?.Kick(.4f, .3f, 4);
                    float len = 300 * (b.x - a.x >= 0 ? 1 : -1);
                    var mid = hand + new Vector2(len / 2, 0);
                    for (int t = 0; t < 30; t += 2)
                    {
                        int tt = t;
                        Later(tt, () =>
                        {
                            float k = tt < 4 ? tt / 4f : tt > 22 ? (30 - tt) / 8f : 1, w = 9 * k * (1 + .12f * Mathf.Sin(tt * 1.7f));
                            for (int i = 0; i < 4; i++)
                                bits.Add(new Bit { S = dot, P = mid, C = i == 3 ? Color.white : WaveC[3 - i] * new Color(1, 1, 1, .55f), Life = 3, Max = 3, Size = new Vector2(Mathf.Abs(len), Mathf.Max(1, w * 2 * (1 - i / 4f))), Drag = 1 });
                            for (int i = 0; i < 5; i++) P(hand + new Vector2(dir * R(0, 280), R(-12, 12)), new Vector2(dir * R(3, 7), R(-.6f, .6f)), WaveC, R(8, 16), 2);
                            Glow(hand, WaveC[1], 3.5f, 4);
                            Screen?.Kick(.35f, 0);
                        });
                    }
                    RingAt(hand, WaveC[1], .3f, .1f, 14);
                    return true;
                case SpellKind.Ultimate:
                    play("meteor");
                    play("bell");
                    // 暗転 → 大きな円から光が集まる → 大爆発
                    bits.Add(new Bit { S = dot, P = a, C = new Color(0, 0, .02f, .7f), Life = 30, Max = 30, Size = new Vector2(900, 600), Drag = 1 });
                    for (int t = 0; t < 26; t += 2)
                        Later(t, () => { for (int i = 0; i < 6; i++) { float an = R(0, 6.28f), r = R(140, 200); var from = a + new Vector2(Mathf.Cos(an), Mathf.Sin(an)) * r; P(from, (a - from) / 16f, Gold, 16, 2); } });
                    Later(28, () =>
                    {
                        Screen?.Kick(1f, .9f, 6);
                        RingAt(a, Color.white, .4f, .32f, 26);
                        RingAt(a, Gold[2], .2f, .22f, 20);
                        RingAt(a - new Vector2(0, 20), Gold[1], .5f, .4f, 28, .16f);
                        Glow(a, Gold[1], 12, 18);
                        Spray(a, 60, 0, 6.28f, 6, FireC, 34, 2, new Vector2(0, -.15f), .97f);
                        for (int i = 0; i < 14; i++) P(a + new Vector2(R(-40, 40), R(-10, 30)), new Vector2(R(-1, 1), R(.3f, 1)), new[] { H(0xffe070), H(0xff8a30), H(0x5a3a3a) }, 50, 4, 14, new Vector2(0, .03f), .95f);
                        for (int i = 0; i < 12; i++) Line(a, a + new Vector2(Mathf.Cos(i * .52f), Mathf.Sin(i * .52f)) * 220, new Color(1f, .9f, .6f, .7f), i % 3 == 0 ? 5 : 2, 20);
                    });
                    return true;
            }
            return false;
        }
    }
}
