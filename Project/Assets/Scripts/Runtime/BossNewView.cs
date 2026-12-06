using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlimeVania
{
    /// <summary>3〜7面のボスの絵(HTML版の描画を書き出したもの。4コマ×待機・予兆・攻撃)と、技の見た目。</summary>
    public sealed partial class BossHazardView
    {
        SpriteRenderer newBoss;
        readonly Dictionary<string, Sprite[]> sheets = new Dictionary<string, Sprite[]>();

        void CreateNew()
        {
            newBoss = new GameObject("boss", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            newBoss.transform.SetParent(transform, false);
            newBoss.sortingOrder = 8;
            newBoss.enabled = false;
        }

        Sprite[] Sheet(string name, int anchor)
        {
            if (sheets.TryGetValue(name, out var made)) return made;
            var data = Resources.Load<TextAsset>("Bosses/" + name);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(data.bytes);
            texture.filterMode = FilterMode.Point;
            made = new Sprite[12];
            for (int i = 0; i < 12; i++)
                made[i] = Sprite.Create(texture, new Rect(i % 4 * 320, texture.height - (i / 4 + 1) * 256, 320, 256),
                    new Vector2(.5f, 1 - anchor / 256f), 1, 0, SpriteMeshType.FullRect);
            return sheets[name] = made;
        }

        void DrawNewBoss()
        {
            var b = world.Boss;
            newBoss.enabled = false;
            if (b == null || world.BossIndex < 2) return;
            string move = world.BossMove;
            double floor = (world.Boss.Y + world.Boss.H);
            bool blink = (b.Time >> 2 & 1) == 0;
            if (move == "BEAM" && world.BossIndex == 3)
                Draw(dot, world.ArenaCameraX + 192, world.BeamY, 384, b.Time < 46 ? 2 : b.Time < 70 ? 16 : 1,
                    new Color(1f, .96f, .8f, b.Time < 46 ? (blink ? .8f : .3f) : .85f), 11);
            if (move == "BEAM" && world.BossIndex == 4 && (b.Time < 70 || b.Time < 105 && b.Hp < b.MaxHp * .4))
                Draw(dot, b.X + b.W / 2 + b.Dir * 200, world.BeamY, 400, b.Time < 40 ? 1 : 8,
                    new Color(.25f, .9f, .7f, b.Time < 40 ? (blink ? .8f : .3f) : .85f), 11);
            foreach (var o in world.BossAttacks) DrawAttack(o, blink);
        }

        void Beam(double x, double y, double w, double h, Color c) => Draw(dot, x, y, (float)w, (float)h, c, 11);
        void Orb(double x, double y, double size, Color c, int order = 11) => Draw(ball, x, y, (float)size, (float)size, c, order);

        void Ring(double x, double y, double rx, double ry, Color c)
        {
            for (int i = 0; i < 40; i++)
            {
                double a = i / 40.0 * Math.PI * 2;
                Beam(x + Math.Cos(a) * rx, y + Math.Sin(a) * ry, 3, 3, c);
            }
        }

        static readonly Color[] Planets =
        {
            new Color(.72f, .66f, .6f), new Color(.93f, .8f, .5f), new Color(.3f, .6f, .9f), new Color(.85f, .35f, .25f),
            new Color(.85f, .65f, .45f), new Color(.9f, .8f, .55f), new Color(.55f, .85f, .85f), new Color(.35f, .45f, .9f)
        };

        void DrawAttack(BossAttack o, bool blink)
        {
            int age = o.Time - o.Delay;
            var warn = new Color(1f, .3f, .35f, blink ? .85f : .35f);
            var gold = new Color(1f, .9f, .55f);
            var paper = new Color(.94f, .9f, .8f);
            var fire = new Color(1f, .5f, .18f);
            switch (o.Kind)
            {
                case "smoke": Orb(o.X, o.Y, o.R * 2, new Color(.2f, .16f, .18f, .55f), 12); break;
                case "flame": Orb(o.X, o.Y, 6 + o.Time, new Color(1f, .75f - o.Time * .03f, .2f, .85f)); break;
                case "crawl": Orb(o.X, o.Y - 6, 12, fire); Orb(o.X, o.Y - 9, 6, gold, 12); break;
                case "wall": Beam(o.X, o.Flag ? o.Y - 8 : o.Y - 45, 5, o.Flag ? 16 : 34, new Color(.55f, .7f, 1f)); break;
                case "wave":
                case "rwave": Orb(o.X, o.Y - 6, 16, o.Kind == "wave" ? fire : paper); Beam(o.X, o.Y - 12, 4, 18, paper); break;
                case "ring": Ring(o.X, o.Y, o.R, o.R, gold); break;
                case "spike": Beam(o.X, o.Y - o.R / 2, 7, o.R, Color.white); break;
                case "lance":
                    for (int i = 0; i < 8; i++)
                        Beam(o.X - Math.Cos(o.Angle) * i * 5, o.Y - Math.Sin(o.Angle) * i * 5, 5, 5, i == 0 ? Color.white : gold);
                    break;
                case "feather": Beam(o.X, o.Y, 4, 9, Color.white); break;
                case "halo": Ring(o.X, o.Y, o.R, o.R * .35, gold); break;
                case "steam":
                    if (age <= 0) Beam(o.X, o.Y - 1, 14, 3, warn);
                    else Beam(o.X, o.Y - 30, 12, 60, new Color(.9f, .97f, .96f, .7f));
                    break;
                case "wheel": if (age >= 0) { Ring(o.X, o.Y, o.R, o.R, new Color(.85f, .72f, .44f)); Orb(o.X, o.Y, 8, new Color(.25f, .88f, .69f)); } break;
                case "orb": Orb(o.X, o.Y, 18, new Color(.6f, 1f, .88f)); break;
                case "moth": Orb(o.X - 4, o.Y, 7, paper); Orb(o.X + 4, o.Y, 7, paper); break;
                case "paper": Beam(o.X, o.Y, 8, 5, paper); break;
                case "branch": Beam(o.X, o.Y, 32, 6, new Color(.55f, .42f, .26f)); break;
                case "arc":
                    for (int i = 0; i < 18; i++)
                    {
                        double a = -1.1 + i * .13;
                        Orb(o.X + o.Dir * Math.Cos(a) * o.R * .8, o.Y + Math.Sin(a) * o.R * .6, 6, new Color(1f, .96f, .88f, 1 - o.Time / 16f), 12);
                    }
                    break;
                case "planet": Orb(o.X, o.Y, o.R * 2, Planets[o.Id]); Orb(o.X - o.R * .3, o.Y - o.R * .3, o.R * .6, paper, 12); break;
                case "tide": if (age > 0) { Orb(o.X, o.Y - 10, 22, new Color(.25f, .6f, .8f)); Orb(o.X, o.Y - 19, 10, new Color(.75f, .93f, 1f), 12); } else Beam(o.X, o.Y - 1, 18, 3, warn); break;
                case "thunder":
                    if (age <= 0) Beam(o.X, o.Y - 1, 14, 3, warn);
                    else if (age < 22) { Beam(o.X, o.Y - 150, 10, 300, new Color(.9f, .2f, .32f, .8f)); Beam(o.X, o.Y - 150, 3, 300, Color.white); }
                    break;
                case "ice":
                    if (age <= 0) Beam(o.X, o.Y + 4, 5, 10, blink ? Color.white : new Color(.5f, .75f, .85f));
                    else Beam(o.X, o.Y - 8, 10, 30, new Color(.85f, .96f, 1f));
                    break;
                case "shard": Beam(o.X, o.Y, 8, 5, new Color(.8f, .93f, 1f)); break;
                case "storm":
                    if (age <= 0) Beam(o.X, o.Y + 20, 30, 3, warn);
                    else for (int i = 0; i < 10; i++)
                        Orb(o.X + Math.Cos(age * .35 + i * .63) * 24, o.Y + Math.Sin(age * .35 + i * .63) * 14, 8, new Color(.82f, .69f, .55f));
                    break;
            }
        }
    }
}
