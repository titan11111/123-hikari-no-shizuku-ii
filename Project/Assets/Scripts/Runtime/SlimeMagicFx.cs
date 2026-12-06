using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlimeVania
{
    /// <summary>魔法と2P(黄色いしずく)の見た目と音。ドットは実行時に作る。</summary>
    public sealed partial class SlimeMagicFx : MonoBehaviour
    {
        sealed class Bit { public SpriteRenderer R; public Vector2 P, V, A; public float Life, Max, Drag = 1, Spin; public Color C; public Color[] Cols; public Vector2 Size, Size1; public bool Shrink; public float Grow, Angle; public Sprite S; }

        StageWorld world;
        Material additive, normal;
        Action<string> play;
        StageView view;
        Vector2 circleAt;
        float circle;
        Sprite dot, ball, ring, blob;
        readonly List<Bit> bits = new List<Bit>();
        readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
        int used;
        float clock;

        public void Create(StageWorld stage, Material light, Action<string> sound, StageView stageView)
        {
            view = stageView;
            world = stage;
            additive = light;
            play = sound;
            dot = Make(1, 1, (x, y) => Color.white);
            ball = Make(16, 16, (x, y) => { float d = Vector2.Distance(new Vector2(x, y), new Vector2(7.5f, 7.5f)) / 8f; return new Color(1, 1, 1, d < .4f ? 1 : d < .7f ? .6f : d < 1 ? .25f : 0); });
            ring = Make(48, 48, (x, y) => { float d = Vector2.Distance(new Vector2(x, y), new Vector2(23.5f, 23.5f)); return new Color(1, 1, 1, d > 21 && d < 23.5f ? 1 : d > 18 && d <= 21 ? .35f : 0); });
            // 黄色いしずく 12x11
            string[] map = { "     oo     ", "    ollo    ", "   obbbbo   ", "  oblbbbbo  ", " oblbbbbbbo ", " obbobbobbo ", "obbbobbobbbo", "obbbbbbbbbbo", "osbbbbbbbbso", " ossssssss o", "  oooooooo  " };
            blob = Make(12, 11, (x, y) =>
            {
                char c = map[y][x];
                return c == 'o' ? new Color32(0x55, 0x49, 0x2c, 255) : c == 'b' ? new Color32(0xcb, 0xb9, 0x52, 255)
                    : c == 'l' ? new Color32(0xf0, 0xe5, 0xac, 255) : c == 's' ? new Color32(0x9c, 0x85, 0x3e, 255) : (Color)new Color(0, 0, 0, 0);
            });
            world.Cast += OnCast;
            world.Summoning += OnSummon;
        }

        static Sprite Make(int w, int h, Func<int, int, Color> paint)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) t.SetPixel(x, h - 1 - y, paint(x, y));
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(.5f, .5f), 1);
        }

        void Add(Sprite s, Vector2 p, Vector2 v, Vector2 size, Color c, float life, float grow = 0, float angle = 0) =>
            bits.Add(new Bit { S = s, P = p, V = v, Size = size, C = c, Life = life, Max = life, Grow = grow, Angle = angle });

        void Burst(Vector2 at, Color c, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                float a = i * 2.39996f, s = speed * (.3f + i % 5 * .18f);
                Add(dot, at, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * s, Vector2.one * (1 + i % 3), c, 22 + i % 14);
            }
        }

        void OnCast(SpellKind kind, double x, double y, double tx, double ty, int dir)
        {
            var a = new Vector2((float)x, -(float)y);
            var b = new Vector2((float)tx, -(float)ty);
            if (LabCast(kind, a, b, dir)) return;
            switch (kind)
            {
                case SpellKind.Wave:
                    play("cast");
                    Add(ring, a + new Vector2(dir * 10, 0), Vector2.zero, new Vector2(.15f, .45f), new Color(.5f, .85f, 1f), 14, .06f);
                    break;
                case SpellKind.Fire:
                    play("fire");
                    Burst(a + new Vector2(dir * 10, 0), new Color(1f, .55f, .15f), 16, 1.6f);
                    break;
                case SpellKind.Thunder:
                    play("thunder");
                    var from = b + new Vector2(0, 90);
                    var prev = from;
                    for (int i = 1; i <= 8; i++)
                    {
                        var next = Vector2.Lerp(from, b, i / 8f) + new Vector2(i == 8 ? 0 : (i % 2 == 0 ? 7 : -7), 0);
                        var d = next - prev;
                        float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                        Add(dot, (prev + next) / 2, Vector2.zero, new Vector2(d.magnitude + 2, 5), new Color(.55f, .6f, 1f, .6f), 14, 0, angle);
                        Add(dot, (prev + next) / 2, Vector2.zero, new Vector2(d.magnitude + 2, 2), Color.white, 14, 0, angle);
                        prev = next;
                    }
                    Add(ball, b, Vector2.zero, Vector2.one * 2.6f, new Color(.8f, .85f, 1f), 16);
                    Burst(b, new Color(1f, 1f, .6f), 18, 2.2f);
                    break;
                case SpellKind.Ice:
                    play("freeze");
                    for (int i = 0; i < 26; i++)
                        Add(dot, a + new Vector2(dir * (8 + i * 2.2f), (i * 7 % 29) - 14), new Vector2(dir * .5f, .12f), new Vector2(i % 3 + 4, 2),
                            i % 2 == 0 ? new Color(.65f, .9f, 1f) : Color.white, 26 + i % 10, 0, i * 47);
                    break;
                case SpellKind.Special:
                    play("laser");
                    var mid = (a + b) / 2;
                    Add(dot, mid, Vector2.zero, new Vector2(180, 26), new Color(.3f, .6f, 1f, .45f), 24);
                    Add(dot, mid, Vector2.zero, new Vector2(180, 14), new Color(.6f, .9f, 1f, .8f), 24);
                    Add(dot, mid, Vector2.zero, new Vector2(180, 5), Color.white, 24);
                    Add(ball, a, Vector2.zero, Vector2.one * 3.2f, new Color(.7f, .9f, 1f), 24);
                    Burst(b, new Color(.7f, .9f, 1f), 30, 2.6f);
                    break;
                case SpellKind.Ultimate:
                    play("meteor");
                    play("bell");
                    Add(dot, a, Vector2.zero, new Vector2(800, 500), new Color(1f, .9f, .7f, .4f), 16);
                    for (int i = 0; i < 4; i++) Add(ring, a, Vector2.zero, Vector2.one * (.4f + i * .5f), i % 2 == 0 ? new Color(1f, .85f, .4f) : Color.white, 40 + i * 6, .22f);
                    for (int i = 0; i < 12; i++) Add(dot, a, Vector2.zero, new Vector2(440, i % 3 == 0 ? 6 : 2), new Color(1f, .9f, .6f, .8f), 34, 0, i * 15);
                    Burst(a, new Color(1f, .85f, .4f), 90, 4.5f);
                    break;
                case SpellKind.Blast:
                    play("crumble");
                    Add(ring, a, Vector2.zero, Vector2.one * .3f, new Color(1f, .9f, .55f), 18, .06f);
                    Burst(a, new Color(1f, .85f, .4f), 16, 1.8f);
                    break;
            }
        }

        void OnSummon(bool arrive, double x, double foot)
        {
            var at = new Vector2((float)x, -(float)foot);
            var violet = new Color(.75f, .45f, 1f);
            if (!arrive) { play("tele"); Burst(at + new Vector2(0, 20), violet, 40, 2.4f); return; }
            play("charm");
            play("bell");
            circleAt = at;
            circle = Length;
        }

        const float Length = 160, CircleOpen = 80;

        /// <summary>足元の大きな魔法陣。二重の輪、逆回りの六芒星、回る文字、光の柱。</summary>
        void DrawCircle(float step)
        {
            if (circle <= 0) return;
            float before = circle;
            circle -= step;
            float age = Length - circle, open = Mathf.Clamp01(age / 22f), fade = Mathf.Clamp01(circle / 24f);
            float radius = 62 * open;
            int Depth(float y) => y > circleAt.y + .5f ? 21 : 28;
            var violet = new Color(.75f, .45f, 1f, fade);
            var gold = new Color(1f, .85f, .45f, fade);
            Vector2 Point(float angle, float r) => circleAt + new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r * .32f);
            void Line(Vector2 a, Vector2 b, Color c, float width)
            {
                var d = b - a;
                int order = Depth((a.y + b.y) / 2);
                if (order == 21) { c.a *= .6f; width = 1; } else width += 1;
                Next(dot, (a + b) / 2, new Vector2(d.magnitude + 1, width), c, true, order, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
            for (int i = 0; i < 40; i++)
            {
                float a = i * Mathf.PI / 20, b = (i + 1) * Mathf.PI / 20;
                Line(Point(a, radius), Point(b, radius), violet, 2);
                Line(Point(a, radius * .78f), Point(b, radius * .78f), gold, 1);
            }
            for (int i = 0; i < 6; i++)
            {
                float a = age * .045f + i * Mathf.PI / 3;
                Line(Point(a, radius * .78f), Point(a + Mathf.PI * 2 / 3, radius * .78f), violet, 1);
                float r = -age * .03f + i * Mathf.PI / 3;
                var rune = Point(r, radius * .89f);
                Next(dot, rune, new Vector2(3, 5), gold, true, Depth(rune.y));
                var orb = Point(r + .5f, radius);
                Next(ball, orb, Vector2.one * (orb.y > circleAt.y ? .45f : .8f), violet, true, Depth(orb.y));
            }
            // 光の柱と立ちのぼる粒
            float beam = Mathf.Clamp01((age - 20) / 20f) * fade;
            Next(dot, circleAt + new Vector2(0, 70), new Vector2(46 * beam, 140), new Color(.65f, .35f, 1f, .28f * beam), true, 21);
            Next(dot, circleAt + new Vector2(0, 70), new Vector2(18 * beam, 140), new Color(1f, .9f, 1f, .35f * beam), true, 21);
            for (int i = 0; i < 24; i++)
            {
                float rise = (age * (1.2f + i % 4 * .35f) + i * 17) % 90;
                Next(dot, circleAt + new Vector2((i * 29 % 100) - 50, rise), new Vector2(1, 3), new Color(1f, .8f, 1f, fade * (1 - rise / 90)), true, i % 2 == 0 ? 21 : 33);
            }
            // 魔法陣が開ききったら、激しい蒸気が噴き出す。蒸気が薄れる中からモンスターが現れる
            float puffing = Mathf.Clamp01((age - 38) / 10f) * Mathf.Clamp01((125 - age) / 30f);
            if (puffing > 0)
                for (int i = 0; i < 70; i++)
                {
                    float k = ((age - 38) * (.022f + i % 5 * .004f) + i * .137f) % 1f;
                    float side = (i * 37 % 100 - 50) / 50f;
                    var at = circleAt + new Vector2(side * (14 + k * 60) + Mathf.Sin(age * .2f + i) * 3, k * (20 + i % 7 * 11));
                    float shade = .78f + i % 3 * .1f;
                    Next(ball, at, Vector2.one * (.7f + k * 2.2f + i % 3 * .25f),
                        new Color(shade, shade * .96f, 1f, puffing * (1 - k) * .75f), false, i % 4 == 0 ? 22 : 27);
                }
            if (before > Length - 38 && circle <= Length - 38)
            {
                play("crumble");
                play("fire");
                Add(dot, circleAt + new Vector2(0, 60), Vector2.zero, new Vector2(800, 500), new Color(.9f, .85f, 1f, .35f), 14);
            }
            if (before > Length - CircleOpen && circle <= Length - CircleOpen)
            {
                play("hitBig");
                Add(ring, circleAt + new Vector2(0, 20), Vector2.zero, Vector2.one * .5f, new Color(.85f, .6f, 1f), 24, .14f);
                Burst(circleAt + new Vector2(0, 20), new Color(1f, .8f, 1f), 50, 3f);
            }
        }

        void DrawAlly()
        {
            var a = world.Summoned;
            if (a == null || a.Time < 80) return;
            var state = a.Attack > 25 ? EnemyState.Attack : a.Moving ? EnemyState.Patrol : EnemyState.Idle;
            float appear = Mathf.Clamp01((a.Time - 80) / 24f);
            // 帰る直前は点滅
            if (a.Life < 120 && ((int)clock >> 2 & 1) == 1) return;
            var r = Next(view.KnightFrame(state, a.Anim / 6 % 8), new Vector2((float)(a.X + a.W / 2), -(float)(a.Y + a.H) + 32), Vector2.one,
                new Color(.82f, .68f, 1f, appear), false, 23);
            r.flipX = a.Dir < 0;
        }

        SpriteRenderer Next(Sprite s, Vector2 p, Vector2 scale, Color c, bool light, int order, float angle = 0)
        {
            if (used == pool.Count)
            {
                var made = new GameObject("m", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                made.transform.SetParent(transform, false);
                if (normal == null) normal = made.sharedMaterial;
                pool.Add(made);
            }
            var r = pool[used++];
            r.enabled = true;
            r.flipX = false;
            r.sprite = s;
            r.sharedMaterial = light ? additive : normal;
            r.color = c;
            r.sortingOrder = order;
            r.transform.position = new Vector3(Mathf.Round(p.x), Mathf.Round(p.y), 0);
            r.transform.localScale = new Vector3(scale.x, scale.y, 1);
            r.transform.localRotation = Quaternion.Euler(0, 0, angle);
            return r;
        }

        /// <summary>撮影用: 残っている演出を消す。</summary>
        public void Clear() { bits.Clear(); circle = 0; }

        public void Draw(Vector3 camera)
        {
            float step = Time.deltaTime > 0 ? Mathf.Min(3, Time.deltaTime * 60) : 1;
            clock += step;
            used = 0;
            LabTick(step);
            foreach (var s in world.Spells)
            {
                var p = new Vector2((float)s.X, -(float)s.Y);
                float pulse = 1 + Mathf.Sin(clock * .5f) * .15f;
                if (s.Kind == SpellKind.Wave)
                {
                    for (int i = 0; i < 3; i++)
                        Next(ring, p - new Vector2(s.Dir * i * 7, 0), new Vector2(.22f, .5f - i * .09f), new Color(.55f, .88f, 1f, 1 - i * .3f), true, 30);
                    Next(ball, p, Vector2.one * pulse, new Color(.7f, .95f, 1f), true, 31);
                }
                else if (s.Kind == SpellKind.Fire)
                {
                    for (int i = 0; i < 5; i++)
                        Next(ball, p - new Vector2(s.Dir * i * 6, Mathf.Sin(clock * .7f + i) * 2), Vector2.one * (1.5f - i * .24f) * pulse,
                            new Color(1f, .7f - i * .12f, .15f, 1 - i * .17f), true, 30);
                    Next(ball, p, Vector2.one * .6f, Color.white, true, 31);
                }
                else
                {
                    Next(ball, p, Vector2.one * .55f, new Color32(0xb5, 0xa3, 0x62, 255), false, 30);
                    Next(dot, p + new Vector2(0, 4), Vector2.one * 2, new Color(1f, .8f, .3f, pulse - .4f), true, 31);
                }
            }
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                b.Life -= step;
                if (b.Life <= 0) { bits.RemoveAt(i); continue; }
                b.V = (b.V + b.A * step) * Mathf.Pow(b.Drag, step);
                b.P += b.V * step;
                b.Angle += b.Spin * step;
                b.Size += Vector2.one * b.Grow * step;
                float u = 1 - b.Life / b.Max;
                var c = b.Cols != null ? b.Cols[Mathf.Min(b.Cols.Length - 1, (int)(u * b.Cols.Length))] : b.C;
                c.a *= Mathf.Clamp01(b.Life / b.Max * 1.5f);
                var size = b.Shrink ? Vector2.Lerp(b.Size, b.Size1, u) : b.Size;
                Next(b.S, b.P, size, c, true, 32, b.Angle);
            }
            foreach (var e in world.Enemies)
                if (e.Frozen > 0 && !e.Dead)
                    Next(dot, new Vector2((float)(e.X + e.W / 2), -(float)(e.Y + e.H / 2)), new Vector2((float)e.W + 4, (float)e.H + 4), new Color(.5f, .8f, 1f, .35f), true, 29);
            DrawSecond();
            DrawCircle(step);
            DrawAlly();
            if (world.Charge > 0)
            {
                var p = new Vector2((float)(world.Player.X + 6), -(float)(world.Player.Y + 5));
                Next(ring, p, Vector2.one * (1.4f - (float)world.Charge), new Color(1f, .85f, .4f), true, 33);
            }
            for (int i = used; i < pool.Count; i++) pool[i].enabled = false;
        }

        void DrawSecond()
        {
            if (!world.SecondActive) return;
            var b = world.Second;
            var foot = new Vector2((float)(b.X + b.W / 2), -(float)(b.Y + b.H));
            Next(dot, foot + new Vector2(0, 28), new Vector2(14, 3), new Color32(0x28, 0x26, 0x36, 255), false, 24);
            float hp = world.SecondHp / 60f;
            Next(dot, foot + new Vector2(-6 + hp * 6, 28), new Vector2(12 * hp, 1), new Color32(0xcb, 0xb9, 0x52, 255), false, 25);
            if (world.SecondInvincible > 0 && ((int)clock >> 2 & 1) == 1) return;
            if (!world.SecondHuman)
            {
                float charge = world.SecondCharge * .012f;
                Next(blob, foot + new Vector2(0, 5.5f * (1 - charge)), new Vector2((float)b.SquashX * (1 + charge) * b.Dir, (float)b.SquashY * (1 - charge)), Color.white, false, 24);
                return;
            }
            var body = new Color32(0xcd, 0xbb, 0x61, 255);
            int walk = Mathf.Abs((float)b.Vx) > .2f ? Mathf.RoundToInt(Mathf.Sin(clock * .35f) * 2) : 0;
            Next(dot, foot + new Vector2(0, 19), new Vector2(6, 5), body, false, 24);
            Next(dot, foot + new Vector2(0, 12), new Vector2(8, 8), body, false, 24);
            Next(dot, foot + new Vector2(-2.5f, 4 - walk / 2f), new Vector2(3, 8 + walk), body, false, 24);
            Next(dot, foot + new Vector2(2.5f, 4 + walk / 2f), new Vector2(3, 8 - walk), body, false, 24);
            Next(dot, foot + new Vector2(b.Dir, 19), new Vector2(1, 2), new Color32(0x55, 0x49, 0x2c, 255), false, 26);
            if (world.SecondAttack > 0)
            {
                float ext = Mathf.Sin(Mathf.Clamp01(world.SecondAttack / (world.SecondKick ? 23f : 11f)) * Mathf.PI) * (world.SecondKick ? 17 : 11);
                Next(dot, foot + new Vector2(b.Dir * (4 + ext / 2), world.SecondKick ? 6 : 12), new Vector2(3 + ext, 3), body, false, 25);
            }
        }
    }
}
