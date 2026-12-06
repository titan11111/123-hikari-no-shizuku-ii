using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlimeVania
{
    /// <summary>三面図を元にした7体のボス。横向きのパーツ(胴・翼・脚・武器)を動かす2D絵。
    /// 奥側のパーツを暗くし、逆光のふちと床の影を足して少しだけ立体にする。</summary>
    public sealed partial class BossHazardView
    {
        Transform puppet;
        readonly List<SpriteRenderer> bits = new List<SpriteRenderer>();
        readonly Dictionary<string, Sprite> parts = new Dictionary<string, Sprite>();
        int usedBits, puppetBoss = -9, walkHold;
        float face = 1, walk, puppetAlpha, poseStart;
        string lastPose;
        double lastX;

        static readonly Color Far = new Color(.45f, .4f, .55f);

        Sprite Part(string name, float px, float py)
        {
            if (parts.TryGetValue(name, out var made)) return made;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(Resources.Load<TextAsset>("BossParts/" + name).bytes);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            return parts[name] = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(px, py), 1, 0, SpriteMeshType.FullRect);
        }

        /// <summary>x,y は足元の中心からの位置(右向きが基準、上が+)。</summary>
        void Bit(Sprite s, float x, float y, int order, Color tint, float angle = 0, float sx = 1, float sy = 1)
        {
            if (usedBits == bits.Count)
            {
                var made = new GameObject("bit", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                made.transform.SetParent(puppet, false);
                bits.Add(made);
            }
            var r = bits[usedBits++];
            r.enabled = true;
            r.sprite = s;
            tint.a *= puppetAlpha;
            r.color = tint;
            r.sortingOrder = order;
            r.transform.localPosition = new Vector3(x, y, 0);
            r.transform.localRotation = Quaternion.Euler(0, 0, angle);
            r.transform.localScale = new Vector3(sx, sy, 1);
        }

        /// <summary>胴。後ろに逆光色を1pxずらして重ねる。</summary>
        void Body(Sprite s, float x, float y, Color rim, float angle = 0, float sy = 1)
        {
            Bit(s, x - 1, y + 1, 7, rim, angle, 1, sy);
            Bit(s, x, y, 8, Color.white, angle, 1, sy);
        }

        void Glow(float x, float y, float size, Color c, int order = 10) =>
            Bit(Soft, x, y, order, new Color(c.r, c.g, c.b, Mathf.Min(1, c.a * 1.6f)), 0, size * 1.6f / 64, size * 1.6f / 64);

        void Glint(float x, float y, float size, Color c)
        {
            Bit(dot, x, y, 11, c, 0, size / dot.rect.width, 1 / dot.rect.height);
            Bit(dot, x, y, 11, c, 0, 1 / dot.rect.width, size / dot.rect.height);
        }

        void DrawPuppet()
        {
            if (puppet == null) puppet = new GameObject("puppet").transform;
            puppet.SetParent(transform, false);
            for (int i = 0; i < bits.Count; i++) bits[i].enabled = false;
            usedBits = 0;
            var b = world.Boss;
            if (b == null) { puppetBoss = -9; return; }
            int index = Mathf.Max(0, world.BossIndex);
            var state = world.BossState;
            string move = index >= 2 ? world.BossMove : state.ToString();
            if (puppetBoss != index) { puppetBoss = index; face = b.Dir < 0 ? -1 : 1; lastX = b.X; walk = 0; }

            puppetAlpha = state == BossState.Death ? Mathf.Clamp01(1 - b.Time / 120f)
                : index == 0 && state == BossState.Intro ? Mathf.Clamp01((b.Time - 40) / 70f)
                : index == 1 && state == BossState.Intro ? Mathf.Clamp01((b.Time - 75) / 60f)
                : index == 1 && state == BossState.Wrap ? Mathf.Clamp01(b.Time < 24 ? 1 - b.Time / 24f : (b.Time - 24) / 20f)
                : move == "INTRO" && index >= 5 ? Mathf.Clamp01(b.Time / 100f) : 1;
            if (puppetAlpha <= 0 || (b.Flash & 2) != 0) return;

            bool warn = move.EndsWith("_T") || move.EndsWith("Warn") || move == "WARN" || move == "CROUCH" || move == "TRANSFORM";
            bool calm = move == "INTRO" || move == "Intro" || move == "WALK" || move == "Walk" || move == "FLOAT" || move == "HOVER"
                || move == "Hover" || move == "HOP" || move == "Idle" || move.EndsWith("STUN") || move == "Stun" || move == "REST" || move == "Rest";
            bool attack = !warn && !calm && state != BossState.Death;

            // 歩いた距離で脚を送る(止まれば脚も止まる)
            float moved = (float)Math.Abs(b.X - lastX);
            lastX = b.X;
            if (moved > .01f && moved < 20) { walk += moved * .16f; walkHold = 6; } else if (walkHold > 0) walkHold--;
            bool walking = walkHold > 0;
            face = Mathf.MoveTowards(face, b.Dir < 0 ? -1 : 1, .07f);   // 振り向き: 横 → 三面図の正面 → 反対の横
            float turn = (face < 0 ? -1 : 1) * Mathf.Max(.2f, Mathf.Abs(face));
            DrawPose(index, b, move, warn, attack, walking, turn);
        }

        Sprite soft;
        /// <summary>ふちがなめらかに消える光。</summary>
        Sprite Soft
        {
            get
            {
                if (soft != null) return soft;
                const int n = 64;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(n / 2f, n / 2f)) / (n / 2f));
                    t.SetPixel(x, y, new Color(1, 1, 1, (1 - d) * (1 - d)));
                }
                t.Apply();
                return soft = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 1);
            }
        }

        readonly Dictionary<int, Sprite> moons = new Dictionary<int, Sprite>();
        readonly List<Vector2> trail = new List<Vector2>();

        static float Hash(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177;
            return (h ^ (h >> 16)) / (float)uint.MaxValue;
        }

        /// <summary>HTML版 C7_moonBake: ドットの球、縁の段、海、クレーター、光るひび。heat 0=橙 1=血の赤。</summary>
        Sprite Moon(int r, int heat)
        {
            int key = r * 2 + heat;
            if (moons.TryGetValue(key, out var made)) return made;
            Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
            var face = heat == 1 ? Hex("#bb2947") : Hex("#f0a43a");
            var rimC = heat == 1 ? Hex("#ed2545") : Hex("#ffc850");
            var sea = heat == 1 ? Hex("#5a0f22") : Hex("#c9772a");
            var deep = heat == 1 ? Hex("#5a0f22") : Hex("#b4682a");
            int n = r * 2 + 3, o = r + 1;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color[n * n];
            for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
            {
                float d = Mathf.Sqrt(x * x + y * y) / r;
                if (d > 1) continue;
                float light = Mathf.Clamp01(.48f - x / (float)r * .27f + y / (float)r * .2f);
                var c = d > .98f ? rimC : d > .94f ? Color.Lerp(face, rimC, .5f) : Color.Lerp(deep, face, .48f + light * .5f);
                // 海: なめらかな模様に細かい粒を混ぜる
                float sx = (x + r) / (r * .45f), sy = (y + r) / (r * .38f);
                float patch = Mathf.PerlinNoise(sx + 3.1f, sy + 7.7f) * .8f + Hash(x + 71, y + 97) * .2f;
                if (patch > .52f && d < .93f) c = Color.Lerp(c, Hash(x + 400, y + 400) > .5f ? sea : deep, .55f);
                px[(o + y) * n + o + x] = c;
            }
            for (int i = 0; i < 19; i++)
            {
                int cx = Mathf.RoundToInt((Hash(i, 301) * 1.5f - .75f) * r), cy = Mathf.RoundToInt((Hash(i, 302) * 1.5f - .75f) * r);
                int cr = 2 + (int)(Hash(i, 303) * r * .055f);
                if (Mathf.Sqrt(cx * cx + cy * cy) + cr > r - 4) continue;
                for (int k = 0; k < 24; k++)
                {
                    float q = k * Mathf.PI / 12;
                    int xx = o + Mathf.RoundToInt(cx + Mathf.Cos(q) * cr), yy = o + Mathf.RoundToInt(cy + Mathf.Sin(q) * cr);
                    px[yy * n + xx] = k > 12 ? Color.Lerp(face, Color.white, .25f) : deep;
                }
            }
            for (int i = 0; i < 3; i++)
                for (int k = 0; k < r * .48f; k++)
                {
                    int xx = o + Mathf.RoundToInt(-r * .48f + i * r * .39f + Mathf.Sin(k * .24f + i) * 2 + k * .14f), yy = o + Mathf.RoundToInt(r * .48f - k);
                    px[yy * n + xx] = Color.Lerp(rimC, new Color(.96f, .87f, .73f), .36f);
                }
            tex.SetPixels(px);
            tex.Apply();
            return moons[key] = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 1, 0, SpriteMeshType.FullRect);
        }

        /// <summary>教祖: 空の赤い月(弱るほど赤く)、第二形態の帽子、第三形態の残像、第四形態は自分が赤い月になる。</summary>
        bool DrawCultMoon(Enemy b, float t, bool warn)
        {
            int form = world.BossForm;
            float heat = form >= 4 ? 1 : Mathf.Clamp01((1 - b.Hp / (float)b.MaxHp) / .88f) * .85f + .15f;
            var rimColor = Color.Lerp(new Color(1f, .78f, .31f), new Color(.93f, .15f, .27f), heat);
            // 第三形態: 赤い残像の帯
            if (form == 3)
            {
                if ((int)t % 3 == 0) { trail.Add(new Vector2((float)(b.X + b.W / 2), (float)(b.Y + 30))); if (trail.Count > 16) trail.RemoveAt(0); }
                puppet.localScale = Vector3.one;
                for (int i = 0; i < trail.Count; i++)
                    Draw(dot, trail[i].x, trail[i].y, 4, 2 + 4 * i / (float)trail.Count, new Color(.88f, .32f, .44f, (i + 1) / (float)trail.Count * .3f), 6);
            }
            else trail.Clear();
            // 帽子
            if (world.HatTime >= 0)
                Draw(dot, world.HatX, world.HatY, 10, 14, new Color(.87f, .82f, .7f, 1 - world.HatTime / 115f), 9);
            // 空の月(第一〜第三形態)。第四形態では教祖がこの月になる。
            float mx = (float)world.ArenaMidX, my = (float)world.ArenaCameraY + 58;
            if (form < 4)
            {
                Draw(Soft, mx, my, 190, 190, new Color(rimColor.r, rimColor.g, rimColor.b, .35f), 2);
                Draw(Moon(50, 0), mx, my, 103, 103, new Color(1, 1, 1, 1), 3);
                Draw(Moon(50, 1), mx, my, 103, 103, new Color(1, 1, 1, heat), 4);
                return false;
            }
            float pulse = 1 + .012f * Mathf.Sin(t * .08f);
            float cx = (float)(b.X + 36), cy = (float)(b.Y + 36);
            Draw(Soft, cx, cy, 200, 200, new Color(.93f, .15f, .27f, .5f + .1f * Mathf.Sin(t * .08f)), 6);
            Draw(Moon(36, 1), cx, cy, 75 * pulse, 75 * pulse, new Color(1, 1, 1, puppetAlpha), 8);
            for (int i = 0; i < 64; i++)
            {
                float q = i * Mathf.PI / 32, rr = 65 + Mathf.Sin(t * .09f) * 2;
                Draw(dot, cx + Mathf.Cos(q) * rr, cy + Mathf.Sin(q) * rr, 2, 2, new Color(.94f, .33f, .44f), 9);
            }
            if (warn) Draw(Soft, cx, cy, 110, 110, new Color(1, .9f, .9f, .15f + .15f * Mathf.Sin(t * .5f)), 9);
            return true;
        }

        static readonly string[] PoseNames = { "warden", "vampire", "dino", "seraph", "guardian", "reaper", "cultist" };
        Dictionary<string, float> pivots;

        /// <summary>三面図の正面(Resources/BossFront)。無ければ null。</summary>
        Sprite Front(string name)
        {
            string key = "front_" + name;
            if (parts.TryGetValue(key, out var made)) return made;
            var data = Resources.Load<TextAsset>("BossFront/" + name + "_front");
            if (data == null) return parts[key] = null;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(data.bytes);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            return parts[key] = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, 0), 1, 0, SpriteMeshType.FullRect);
        }

        Sprite Pose(string name)
        {
            if (parts.TryGetValue(name, out var made)) return made;
            if (pivots == null)
            {
                pivots = new Dictionary<string, float>();
                foreach (var line in Resources.Load<TextAsset>("BossPoses/pivot").text.Split('\n'))
                {
                    var w = line.Split(' ');
                    if (w.Length == 2) pivots[w[0]] = float.Parse(w[1], System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(Resources.Load<TextAsset>("BossPoses/" + name).bytes);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            return parts[name] = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(pivots[name], 0), 1, 0, SpriteMeshType.FullRect);
        }

        // 待機 → ため(沈んで力をためる) → 振り抜き(前へ踏みこみ、残像) の3枚を、伸び縮みと移動でつなぐ。
        void DrawPose(int index, Enemy b, string move, bool warn, bool attack, bool walking, float turn)
        {
            float t = b.Anim;
            if (move != lastPose) { lastPose = move; poseStart = t; }
            float age = t - poseStart;
            string pose = warn ? "wind" : attack ? "hit" : "idle";
            if (index == 2 && pose == "idle" && walking && ((int)(walk * .9f) & 1) == 1) pose = "walk";
            // 長い技は、振り抜きと構え直しをくり返して見せる。
            if (attack && age > 24 && ((int)(age - 24) / 16 & 1) == 1) pose = "idle";

            float breathe = Mathf.Sin(t * .06f), x = 0, y = 0, sx = 1, sy = 1 + breathe * .012f, angle = 0;
            if (warn)
            {
                float k = Mathf.Clamp01(age / 14f);
                x = -7 * k; sy = 1 - .07f * k; sx = 1 + .05f * k; angle = 4 * k;
                if ((b.Time & 2) == 0) x += 1;
            }
            else if (pose == "hit")
            {
                float k = Mathf.Clamp01(1 - age / 14f);
                x = 6 + 12 * k; sx = 1 + .14f * k; sy = 1 - .08f * k; angle = -5 * k;
            }
            if (walking && !warn && !attack) y += Mathf.Abs(Mathf.Sin(walk * .9f)) * 3;
            bool grounded = move == "DESCEND" || move == "GWALK" || move.StartsWith("GROUND") || move == "GSTUN";
            if (index == 3 && !grounded) y += breathe * 3;
            if (index == 5 || index == 6 && world.BossForm >= 2) y += 4 + breathe * 3;
            if (index == 1)
            {
                var st = world.BossState;
                bool flying = st == BossState.Hover || st == BossState.Intro || st == BossState.Summon || attack;
                y += -12 + (flying ? breathe * 5 : 0);
            }

            float sink = index == 3 && !grounded ? 72 : 0;
            puppet.position = new Vector3(Mathf.Round((float)(b.X + b.W / 2)) + (world.BossState == BossState.Death && (b.Time & 2) == 0 ? 1 : 0),
                -Mathf.Round((float)(b.Y + b.H) + sink), 0);
            puppet.localScale = new Vector3(turn, 1, 1);
            if (index != 3 && !(index == 6 && world.BossForm >= 4)) Bit(ball, x * .5f, 1, 5, new Color(0, 0, .05f, .45f), 0, (index == 2 ? 104 : 52) / ball.rect.width, 7 / ball.rect.height);

            float pulse = .5f + .5f * Mathf.Sin(t * .12f);
            var gold = new Color(1f, .86f, .2f);
            var rim = index == 1 ? new Color(.2f, .5f, 1f) : index == 5 ? new Color(.4f, .85f, 1f)
                : index == 6 && world.BossForm == 3 ? new Color(.4f, .8f, 1f) : index == 6 && world.BossForm >= 4 ? new Color(1f, .15f, .2f)
                : new Color(1f, .62f, .15f);

            // 翼(吸血魔・熾天使・変身した教祖)。奥は暗く、手前は大きく羽ばたく。
            // 振り向きの途中は三面図の正面絵に差しかえる(平たく潰れて裏返るのを避ける)
            float side = Mathf.Abs(face);
            var front = side < .72f && !attack && index != 2 && !(index == 6 && world.BossForm >= 2) ? Front(PoseNames[index]) : null;
            if (front == null && (index == 1 || index == 3 || index == 6 && world.BossForm >= 2 && world.BossForm < 4))
            {
                bool bat = index == 1;
                var wing = bat ? Part("vampire_wing", .95f, .28f) : Part("seraph_wing", .95f, .38f);
                var tint = index == 6 && !bat ? (world.BossForm == 3 ? new Color(.6f, .85f, 1f) : new Color(1f, .8f, .45f)) : Color.white;
                int pairs = index == 3 ? 3 : 1;
                for (int i = 0; i < pairs; i++)
                {
                    float rest = pairs == 3 ? new[] { -22f, 12f, 48f }[i] : 0, size = pairs == 3 ? new[] { 1.05f, .85f, .68f }[i] : 1.1f;
                    float flap = Mathf.Sin(t * (attack ? .26f : .14f) - i * .7f) * (index == 3 ? 20 : 32) + (warn ? 18 : 0);
                    float root = y + 62 - i * 11;
                    Bit(wing, x + 6, root, 4, tint * Far, -(rest + flap), -size * .9f, size * .9f);
                    Bit(wing, x - 8, root, 6 - (i == 0 ? 0 : 1), tint, rest + flap, size, size);
                }
            }
            if (index == 3 && front == null)
            {
                Glow(x + 2, y + 98, 46 + pulse * 10, new Color(1f, .82f, .1f, .25f + .2f * pulse), 3);
                Bit(Part("seraph_halo", .5f, .5f), x + 2, y + 98, 3, Color.Lerp(Color.white, gold, pulse), t * .6f, 1.15f, 1.15f);
            }

            if (index == 6 && DrawCultMoon(b, t, warn)) return;
            if (front != null)
            {
                // 正面: 横幅が開いていく(回転して正面を向いた感じ)。ふちの光は左右対称に。
                float open = Mathf.Lerp(.62f, 1f, Mathf.Clamp01((.72f - side) / .45f));
                puppet.localScale = Vector3.one;
                Bit(front, x - 1, y + 1, 7, new Color(rim.r, rim.g, rim.b, .45f), 0, open, sy);
                Bit(front, x + 1, y + 1, 7, new Color(rim.r, rim.g, rim.b, .3f), 0, open, sy);
                Bit(front, x, y, 8, Color.white, 0, open, sy);
                if (index == 3) Glow(x, y + front.rect.height - 18, 40 + pulse * 8, new Color(1f, .82f, .1f, .18f + .15f * pulse), 3);
                if (index == 4) Glow(x, y + front.rect.height * .62f, 14 + pulse * 10, new Color(1f, .88f, .05f, .3f + .25f * pulse));
                return;
            }
            var art = Pose(PoseNames[index] + "_" + pose);
            if (pose == "hit" && age < 16)
                for (int i = 3; i >= 1; i--) Bit(art, x - i * 9, y, 7, new Color(rim.r, rim.g, rim.b, .42f - i * .1f), angle, sx, sy);
            Bit(art, x - 1, y + 1, 7, new Color(rim.r, rim.g, rim.b, warn ? .5f + .5f * pulse : .55f), angle, sx, sy);
            Bit(art, x, y, 8, Color.white, angle, sx, sy);

            // 特徴の光: 卵の金色、守護機のコア、刈り手の刃、教祖の宝石。
            if (index == 2) Glow(x - 4, y + art.rect.height - 22, 46 + pulse * 10, new Color(1f, .8f, .1f, .08f + .08f * pulse), 9);
            if (index == 4) Glow(x + 10, y + 62, 16 + pulse * 12 + (warn ? 10 : 0), new Color(1f, .88f, .05f, .3f + .25f * pulse));
            if (index == 5)
            {
                float gx = x + (pose == "hit" ? 50 : pose == "wind" ? 36 : 40), gy = y + (pose == "hit" ? 16 : pose == "wind" ? 98 : 80);
                Glow(gx, gy, 8 + pulse * 6, new Color(.5f, .95f, 1f, .6f), 11);
                Glint(gx, gy, 6 + pulse * 16, Color.white);
            }
            if (index == 6)
                for (int i = 0; i < 4; i++)
                    if (((int)t / 12 + i) % 4 < 2)
                        Glint(x + new[] { 3f, 9f, -8f, 1f }[i], y + new[] { 94f, 58f, 38f, 18f }[i], 5, i % 2 == 0 ? gold : new Color(.3f, 1f, .9f));
            if (warn) Glint(x + 14, y + art.rect.height * .8f, 6 + age % 12 * 2, Color.white);
        }
    }
}
