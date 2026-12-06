using System.Collections.Generic;
using UnityEngine;

namespace SlimeVania
{
    /// <summary>番人の鉄球・がれきと、技の予兆(床の印)。</summary>
    public sealed partial class BossHazardView : MonoBehaviour
    {
        StageWorld world;
        SpriteRenderer vampire;
        Sprite[] poses;
        Sprite dot, ball;
        readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
        int used;

        public void Create(StageWorld stage)
        {
            world = stage;
            dot = Make(1, false);
            ball = Make(16, true);
            // 吸血魔の絵(HTML版の絵をそのまま使う)。x,y,w,h,中心x,中心y,向き
            var data = Resources.Load<TextAsset>("Bosses/vampire");
            var sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            sheet.LoadImage(data.bytes);
            sheet.filterMode = FilterMode.Point;
            poses = new Sprite[Frames.Length];
            for (int i = 0; i < poses.Length; i++)
            {
                var f = Frames[i];
                poses[i] = Sprite.Create(sheet, new Rect(f[0], sheet.height - f[1] - f[3], f[2], f[3]), new Vector2(0, 1), 1, 0, SpriteMeshType.FullRect);
            }
            vampire = new GameObject("vampire", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            vampire.transform.SetParent(transform, false);
            vampire.sortingOrder = 8;
            vampire.enabled = false;
            CreateNew();
        }

        static readonly int[][] Frames =
        {
            new[] { 0, 0, 116, 113, 58, 61, 1 }, new[] { 120, 0, 90, 113, 44, 63, 1 }, new[] { 214, 0, 158, 116, 78, 58, 1 },
            new[] { 376, 0, 120, 113, 58, 50, -1 }, new[] { 500, 0, 121, 115, 63, 51, -1 }
        };

        void DrawVampire()
        {
            var b = world.Boss;
            vampire.enabled = false;
            if (b == null || world.BossIndex != 1) return;
            var state = world.BossState;
            int t = b.Time;
            float alpha = state == BossState.Death ? Mathf.Clamp01(1 - t / 120f)
                : state == BossState.Intro ? Mathf.Clamp01((t - 75) / 60f)
                : state == BossState.Wrap ? Mathf.Clamp01(t < 24 ? 1 - t / 24f : (t - 24) / 20f) : 1;
            if (alpha <= 0 || (b.Flash & 2) != 0) return;
            // 羽ばたき: 打ち下ろし→打ち上げを数回、そのあと滑空
            bool hot = b.Hp < b.MaxHp * .4;
            int period = hot ? 10 : 14, beats = hot ? 4 : 3, tick = b.Anim % (period * beats + 12), u = tick % period;
            bool glide = tick >= period * beats;
            bool flying = state == BossState.Hover || state == BossState.Intro || state == BossState.Summon;
            int pose = flying ? glide ? 2 : u < period * .3f ? 0 : u < period * .5f ? 4 : 2
                : state == BossState.Claw || state == BossState.Bolt ? 2
                : state == BossState.Dive || state == BossState.Swoop ? 3
                : state == BossState.PillarWarn || state == BossState.Pillar ? 4
                : state == BossState.ClawWarn ? 0 : 1;
            var f = Frames[pose];
            bool flip = b.Dir * f[6] < 0;
            float bob = flying && !glide ? Mathf.Round(Mathf.Cos(u / (float)period * Mathf.PI * 2) * 4) : state == BossState.Rest ? 8 : 0;
            float left = Mathf.Round((float)(b.X + b.W / 2)) - (flip ? f[2] - f[4] : f[4]);
            float top = Mathf.Round((float)(b.Y + b.H / 2)) - f[5] + bob;
            vampire.enabled = false;   // 絵は BossPuppet が描く
            vampire.sprite = poses[pose];
            vampire.flipX = flip;
            vampire.transform.position = new Vector3(left + (flip ? f[2] : 0), -top, 0);
            vampire.color = new Color(1, 1, 1, alpha);
            if (state == BossState.DiveWarn)
                for (int i = 1; i < 14; i += 2)
                    Draw(dot, b.X + b.W / 2 + (world.DiveX - b.X - b.W / 2) * i / 14,
                        b.Y + b.H / 2 + (world.DiveY - b.Y - b.H / 2) * i / 14, 3, 3, new Color(1f, .23f, .35f, .7f), 12);
            if (state == BossState.Rest)
                for (int i = 0; i < 3; i++)
                    Draw(dot, b.X + b.W / 2 + Mathf.Cos(b.Anim * .12f + i * 2.1f) * 12, b.Y - 14 + Mathf.Sin(b.Anim * .12f + i * 2.1f) * 3,
                        2, 2, new Color(1f, .88f, .44f), 12);
        }

        static Sprite Make(int size, bool round)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), Vector2.one * size / 2f) / (size / 2f);
                t.SetPixel(x, y, !round || d <= 1 ? Color.white : Color.clear);
            }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 1);
        }

        void Draw(Sprite s, double x, double y, float w, float h, Color color, int order)
        {
            if (used == pool.Count)
            {
                var made = new GameObject("h", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                made.transform.SetParent(transform, false);
                pool.Add(made);
            }
            var r = pool[used++];
            r.enabled = true;
            r.sprite = s;
            r.color = color;
            r.sortingOrder = order;
            r.transform.position = new Vector3(Mathf.Round((float)x), -Mathf.Round((float)y), 0);
            r.transform.localScale = new Vector3(w / s.rect.width, h / s.rect.height, 1);
        }

        public void Refresh()
        {
            used = 0;
            DrawVampire();
            DrawNewBoss();
            DrawPuppet();
            // 敵が落とした回復の玉(赤=HP、青=魔力)
            foreach (var o in world.Pickups)
            {
                if (o.Life < 120 && (o.Life >> 2 & 1) == 0) continue;
                var c = o.Mana ? new Color(.3f, .75f, 1f) : new Color(1f, .35f, .48f);
                Draw(ball, o.X, o.Y, 14, 14, new Color(c.r, c.g, c.b, .3f), 6);
                Draw(ball, o.X, o.Y, 7, 7, c, 7);
                Draw(dot, o.X - 1, o.Y - 1, 2, 2, Color.white, 7);
            }
            var b = world.Boss;
            if (b != null)
            {
                var state = world.BossState;
                double floor = b.Y + b.H;
                bool blink = (b.Time >> 2 & 1) == 0;
                var warn = new Color(1f, .48f, .12f, blink ? .85f : .35f);
                if (state == BossState.FlailWarn) Draw(ball, world.BossAim, floor - 1, 26, 6, warn, 7);
                if (state == BossState.SweepWarn) Draw(dot, world.SweepLeft + 75, floor - 1, 150, 2, warn, 9);
                if (state == BossState.Sweep && b.Time >= 3 && b.Time <= 14)
                {
                    float k = (b.Time - 3) / 11f;
                    double edge = b.Dir > 0 ? world.SweepLeft + 150 * k : world.SweepLeft + 150 - 150 * k;
                    for (int i = 0; i < 5; i++)
                        Draw(ball, edge - b.Dir * i * 8, floor - 7, 18 - i * 3, 12 - i * 2, new Color(1f, .85f - i * .1f, .3f, 1 - i * .18f), 11);
                }
                if (state == BossState.LeapWarn || state == BossState.Leap)
                {
                    Draw(ball, world.BossAim, floor - 1, 60, 10, new Color(1f, .35f, .22f, blink ? .6f : .3f), 6);
                    Draw(ball, world.BossAim, floor - 1, 40, 7, new Color(0, 0, .03f, .6f), 7);
                }
            }
            foreach (var h in world.Hazards)
            {
                var blue = new Color(.54f, .55f, 1f);
                if (h.Kind == HazardKind.Claw)
                {
                    for (int line = -1; line <= 1; line++)
                        for (int i = 0; i < 9; i++)
                            Draw(dot, h.X + h.Back * i * 6, h.Y + line * 12 + i * 2 - 8, 7, 2,
                                new Color(1f, .35f + i * .06f, .5f + i * .05f, 1 - h.Time / 11f), 12);
                    continue;
                }
                if (h.Kind == HazardKind.Scar) { Draw(ball, h.X, h.Y, 20, 4, new Color(blue.r, blue.g, blue.b, 1 - h.Time / 80f), 9); continue; }
                if (h.Kind == HazardKind.Pillar)
                {
                    if (h.Time < h.Delay) { Draw(ball, h.X, h.Floor - 1, 16, 4, new Color(blue.r, blue.g, blue.b, (h.Time >> 2 & 1) == 0 ? .9f : .35f), 9); continue; }
                    Draw(dot, h.X, h.Floor - 48, 14, 96, new Color(blue.r, blue.g, blue.b, .7f), 11);
                    Draw(dot, h.X, h.Floor - 48, 6, 96, new Color(.9f, .94f, 1f, .9f), 12);
                    for (int i = 0; i < 6; i++)
                        Draw(ball, h.X + Mathf.Sin((h.Time + i * 5) * .6f) * 6, h.Floor - 8 - (h.Time * 7 + i * 17) % 90, 8, 12, new Color(.65f, .93f, 1f, .8f), 13);
                    continue;
                }
                if (h.Ball)
                {
                    // 鎖
                    double sx = b == null ? h.X : b.X + b.W / 2 + b.Dir * 20, sy = h.Floor - 60;
                    for (int i = 1; i < 12; i++)
                        Draw(dot, sx + (h.X - sx) * i / 12, sy + (h.Y - sy) * i / 12, 3, 3, new Color32(0x8a, 0x90, 0xab, 255), 10);
                    Draw(ball, h.X, h.Y, 18, 18, new Color32(0x2c, 0x30, 0x44, 255), 11);
                    Draw(ball, h.X - 2, h.Y - 3, 7, 7, new Color32(0xff, 0x9a, 0x50, 255), 12);
                    continue;
                }
                float size = h.Big ? 14 : 10;
                // 落ちる前は天井でぱらぱら点滅
                if (h.Time < h.Delay) { if ((h.Time >> 2 & 1) == 0) Draw(dot, h.X, h.Y + 4, 3, 6, new Color32(0x8a, 0x90, 0xab, 255), 11); continue; }
                Draw(ball, h.X, h.Y, size, size, new Color32(0x45, 0x4a, 0x60, 255), 11);
                Draw(dot, h.X - 1, h.Y - 2, size / 3, size / 4, new Color32(0x8a, 0x90, 0xab, 255), 12);
            }
            for (int i = used; i < pool.Count; i++) pool[i].enabled = false;
        }
    }
}
