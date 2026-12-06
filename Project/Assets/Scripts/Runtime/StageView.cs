using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlimeVania
{
    /// <summary>仕掛け・小物・背景の表示。画像はHTMLから書き出したもので、置き方もHTMLの座標に合わせる。</summary>
    public sealed class StageView : MonoBehaviour
    {
        [Serializable] class Deco { public string k; public float x, y; }
        [Serializable] class Lamp { public float x, y, top, len; }
        [Serializable] class Info { public Deco[] deco; public Lamp[] lamps; }

        // 背景の視差(HTMLのPLX)
        static readonly float[] Parallax = { .08f, .22f, .5f };

        [SerializeField] TextAsset stageInfo;
        [SerializeField] SpriteRenderer[] backgrounds;
        [SerializeField] Sprite[] sprites;

        readonly Dictionary<string, Sprite> byName = new Dictionary<string, Sprite>();
        readonly List<Action> updates = new List<Action>();
        SpriteRenderer chibi;
        StageWorld world;

        public void Bind(TextAsset info, SpriteRenderer[] layers, Sprite[] library)
        {
            stageInfo = info;
            backgrounds = layers;
            sprites = library;
        }

        // ひび割れ壁の絵は地形と別の画像(breakable_NN)。壊れたマスだけ透明にした写しに差し替える。
        readonly Dictionary<SpriteRenderer, Texture2D> editedCracks = new Dictionary<SpriteRenderer, Texture2D>();
        readonly Dictionary<SpriteRenderer, Sprite> originalCracks = new Dictionary<SpriteRenderer, Sprite>();

        /// <summary>(列, 行)のマスを、ひび割れ壁の絵から消す。</summary>
        public void BreakTile(int tx, int ty)
        {
            int chunk = tx * TileMap.Size / 512;
            var root = GameObject.Find("Stage");
            if (root == null) return;
            foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>())
            {
                var sprite = originalCracks.TryGetValue(renderer, out var first) ? first : renderer.sprite;
                if (sprite == null || sprite.name != "breakable_" + chunk.ToString("00")) continue;
                if (!editedCracks.TryGetValue(renderer, out var copy))
                {
                    originalCracks[renderer] = sprite;
                    copy = CopyTexture(sprite.texture);
                    editedCracks[renderer] = copy;
                    renderer.sprite = Sprite.Create(copy, sprite.rect, new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height), sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                }
                int px = tx * TileMap.Size - chunk * 512, py = copy.height - (ty * TileMap.Size + TileMap.Size);
                if (px < 0 || py < 0 || px + TileMap.Size > copy.width) continue;
                copy.SetPixels32(px, py, TileMap.Size, TileMap.Size, new Color32[TileMap.Size * TileMap.Size]);
                copy.Apply(false);
            }
        }

        /// <summary>読み書き不可の画像でも写せるよう、一度描き直して読み出す。</summary>
        static Texture2D CopyTexture(Texture2D source)
        {
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            var previous = RenderTexture.active;
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            copy.Apply(false);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            return copy;
        }

        /// <summary>やり直しなどで地図が元に戻るとき、壁の絵も元に戻す。</summary>
        void RestoreCracks()
        {
            foreach (var pair in originalCracks) if (pair.Key != null) pair.Key.sprite = pair.Value;
            foreach (var copy in editedCracks.Values) if (copy != null) Destroy(copy);
            editedCracks.Clear();
            originalCracks.Clear();
        }

        public void Create(StageWorld stage)
        {
            RestoreCracks();
            world = stage;
            foreach (var sprite in sprites) byName[sprite.name] = sprite;
            // 宝箱はゴシックな描き直し版(Resources/BossParts)があれば差し替える
            foreach (var n in new[] { "chest_closed", "chest_open" })
            {
                var data = Resources.Load<TextAsset>("BossParts/" + n);
                if (data == null) continue;
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                tex.LoadImage(data.bytes);
                // 96x96ドットの枠のまま、中身は高精細(1ドット=tex.width/96 px)
                byName[n] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), tex.width / 96f);
            }
            var info = JsonUtility.FromJson<Info>(stageInfo.text);

            // 小物画像は96x96で、置き場所の原点は画像内の(40,80)。
            foreach (var d in info.deco) Put("deco_" + d.k, d.x, d.y, -3, 40, 80);
            // ランプ画像は32x64で、灯りは(16,48)。
            foreach (var l in info.lamps) Put("lamp", l.x, l.top + l.len, -4, 16, 48, 32, 64);

            foreach (var c in world.Chests) Watch("chest_closed", c.X, c.Y, () => c.Used ? "chest_open" : "chest_closed");
            foreach (var c in world.Checkpoints) Watch("checkpoint_off", c.X, c.Y, () => c.Used ? "checkpoint_on" : "checkpoint_off");
            foreach (var f in world.Fountains) Put("fountain", (float)f.X, (float)f.Y, -2, 40, 80);
            foreach (var e in world.Exits) Put("exit", (float)e.X, (float)e.Y, -2, 40, 80);
            foreach (var p in world.Plates)
            {
                var renderer = Put("plate_off", (float)p.X, (float)p.Y, -1, 40, 76);
                updates.Add(() => renderer.sprite = byName[p.On ? "plate_on" : "plate_off"]);
            }
            foreach (var l in world.Locks) Put("lock", (float)l.X, (float)l.Y, -2, 40, 64);
            foreach (var lift in world.Lifts)
            {
                var renderer = Put("lift", (float)lift.X, (float)lift.Y, 1, 24, 72);
                updates.Add(() => Move(renderer, Mathf.Round((float)lift.X), (float)lift.Y, 24, 72, 96, 96));
            }
            foreach (var item in world.Items)
            {
                // 取得物は画像の中心(48,48)が位置。
                var renderer = Put(item.Silver ? "silver" : "drop", (float)item.X, (float)item.Y, -1, 48, 48);
                updates.Add(() =>
                {
                    renderer.enabled = !item.Dead;
                    if (item.Relic >= 0)
                    {
                        // 隠された遺物: 遠くでは見えない。近づくと金色の雫が浮かびあがる。
                        float near = Mathf.Clamp01(1 - (float)(Math.Abs(world.Player.X + 6 - item.X) + Math.Abs(world.Player.Y + 5 - item.Y) - 30) / 60f);
                        renderer.color = new Color(1f, .82f, .4f, near);
                    }
                    float bob = Mathf.Round(Mathf.Sin(Time.frameCount * .08f + (float)item.X) * 1.5f);
                    Move(renderer, (float)item.X, (float)item.Y + bob, 48, 48, 96, 96);
                });
            }
            foreach (var gate in world.Gates) CreateGate(gate);
            foreach (var sign in SignColumns()) Put("sign", sign.x, sign.y, -2, 40, 80);

            CreateEnemies();
            CreateArms();
            CreateBoss();
            CreateWater();
            chibi = New("chibi", 9);
            chibi.enabled = false;
        }

        /// <summary>武器の見た目: 浮遊鉄球・光の柱・爆発の輪。弾は Shots と同じ所で描く。</summary>
        void CreateArms()
        {
            var ball = Ball(9, new Color(.42f, .44f, .5f), new Color(.85f, .88f, .95f));
            var soft = Ball(16, Color.white, Color.white, true);
            var orbs = new List<SpriteRenderer>();
            var beams = new List<(SpriteRenderer core, SpriteRenderer glow)>();
            var bursts = new List<SpriteRenderer>();
            SpriteRenderer Make(Sprite s, int order)
            {
                var r = new GameObject("arm", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                r.transform.SetParent(transform, false);
                r.sprite = s;
                r.sortingOrder = order;
                return r;
            }
            updates.Add(() =>
            {
                while (orbs.Count < world.Orbs.Count) orbs.Add(Make(ball, 10));
                for (int i = 0; i < orbs.Count; i++)
                {
                    orbs[i].enabled = i < world.Orbs.Count;
                    if (!orbs[i].enabled) continue;
                    var o = world.Orbs[i];
                    orbs[i].transform.position = new Vector3(Mathf.Round((float)o.x), -Mathf.Round((float)o.y), 0);
                    float k = (float)o.r * 2 / 9f;
                    orbs[i].transform.localScale = new Vector3(k, k, 1);
                }
                while (beams.Count < world.Beams.Count) beams.Add((Make(soft, 11), Make(soft, 10)));
                for (int i = 0; i < beams.Count; i++)
                {
                    bool on = i < world.Beams.Count;
                    beams[i].core.enabled = beams[i].glow.enabled = on;
                    if (!on) continue;
                    var b = world.Beams[i];
                    // 最初の8tickは細い予告線、そのあと太い柱
                    float w = b.Time < 8 ? 1.5f : (float)b.Width * (1 - Mathf.Pow(b.Time / (float)b.Life, 3));
                    float top = -(float)world.Player.Y + 260, x = (float)b.X;
                    beams[i].core.transform.position = new Vector3(x, top - 260, 0);
                    beams[i].core.transform.localScale = new Vector3(w / 16f, 640 / 16f, 1);
                    beams[i].core.color = new Color(1f, .98f, .85f, b.Time < 8 ? .6f : .95f);
                    beams[i].glow.transform.position = new Vector3(x, top - 260, 0);
                    beams[i].glow.transform.localScale = new Vector3(w * 3 / 16f, 640 / 16f, 1);
                    beams[i].glow.color = new Color(1f, .85f, .3f, b.Time < 8 ? .1f : .35f);
                }
                while (bursts.Count < world.Bursts.Count) bursts.Add(Make(soft, 11));
                for (int i = 0; i < bursts.Count; i++)
                {
                    bursts[i].enabled = i < world.Bursts.Count;
                    if (!bursts[i].enabled) continue;
                    var b = world.Bursts[i];
                    float k = b.Time / 18f, size = (float)b.R * 2 * (.4f + .6f * k);
                    bursts[i].transform.position = new Vector3((float)b.X, -(float)b.Y, 0);
                    bursts[i].transform.localScale = new Vector3(size / 16f, size / 16f, 1);
                    bursts[i].color = new Color(1f, .55f + .3f * (1 - k), .2f, 1 - k);
                }
            });
        }

        /// <summary>丸。soft なら中心から外へ薄くなる光。そうでなければ左上に光る鉄球。</summary>
        static Sprite Ball(int n, Color body, Color shine, bool soft = false)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = soft ? FilterMode.Bilinear : FilterMode.Point };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                if (soft) { t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1 - d) * Mathf.Clamp01(1 - d))); continue; }
                bool hi = Vector2.Distance(new Vector2(x, y), new Vector2(n * .32f, n * .68f)) < n * .18f;
                t.SetPixel(x, y, d > 1 ? Color.clear : d > .82f ? new Color(.12f, .1f, .14f) : hi ? shine : body);
            }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 1);
        }

        static Sprite shadowSprite;
        /// <summary>足元の影(16x16のぼかし楕円)。</summary>
        static Sprite ShadowSprite
        {
            get
            {
                if (shadowSprite != null) return shadowSprite;
                var t = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(8, 8)) / 8f;
                    t.SetPixel(x, y, new Color(1, 1, 1, d < .7f ? 1 : d < 1 ? .5f : 0));
                }
                t.Apply();
                return shadowSprite = Sprite.Create(t, new Rect(0, 0, 16, 16), new Vector2(.5f, .5f), 1);
            }
        }

        // 敵の画像は96x96の8コマ横並びで、足元が(48,80)。
        void CreateEnemies()
        {
            foreach (var enemy in world.Enemies)
            {
                var e = enemy;
                var renderer = new GameObject("enemy_" + e.Kind, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                renderer.transform.SetParent(transform, false);
                renderer.sortingOrder = 8;
                // 立体感: 逆光のふち(奥に1枚)と、足元の影。振り向きは一瞬で裏返さず、
                // 体を細めながら奥側(暗い面)を見せて回り、影は幅を保つ。
                var rimR = new GameObject("rim", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                rimR.transform.SetParent(renderer.transform, false);
                rimR.sortingOrder = 7;
                var shadow = new GameObject("shadow", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                shadow.transform.SetParent(transform, false);
                shadow.sprite = ShadowSprite;
                shadow.sortingOrder = 6;
                float face = e.Dir < 0 ? -1 : 1;
                double lastEX = e.X;
                updates.Add(() =>
                {
                    renderer.enabled = !e.Dead && (e.Flash & 2) == 0;
                    rimR.enabled = renderer.enabled;
                    shadow.enabled = !e.Dead && e.FallTime <= 0;
                    if (e.Dead) return;
                    var state = e.State == EnemyState.Disappear || e.State == EnemyState.Reappear || e.State == EnemyState.Down
                        ? EnemyState.Recover : e.State;
                    var sprite = Frame(e.Kind, state, e.Anim / 6 % 8);
                    renderer.sprite = sprite;
                    rimR.sprite = sprite;
                    renderer.flipX = false;
                    rimR.flipX = false;
                    face = Mathf.MoveTowards(face, e.Dir < 0 ? -1 : 1, .16f);
                    float side = Mathf.Abs(face);
                    float width = Mathf.Lerp(.18f, 1f, Mathf.SmoothStep(0, 1, side));
                    // 回っている途中は、奥側が見えるので暗く、少し背が伸びる
                    float turning = 1 - side;
                    float shade = 1 - .45f * turning;
                    float a = e.State == EnemyState.Disappear ? Mathf.Max(0, 1 - e.Time / 30f) : e.FallTime > 0 ? .35f : 1;
                    renderer.color = new Color(shade, shade * .96f, shade * 1.04f, a);
                    // 歩くときは進む向きへ少し前のめり
                    float moved = (float)(e.X - lastEX);
                    lastEX = e.X;
                    float lean = Mathf.Clamp(-moved * 3f, -6, 6);
                    float px = Mathf.Round((float)(e.X + e.W / 2)), py = -Mathf.Round((float)(e.Y + e.H));
                    renderer.transform.position = new Vector3(px, py + 32, 0);
                    renderer.transform.localScale = new Vector3((face < 0 ? -1 : 1) * width, 1 + .05f * turning, 1);
                    renderer.transform.localRotation = Quaternion.Euler(0, 0, lean);
                    // ふち: 月の側(左上)からの逆光。回転中は弱める。
                    rimR.transform.localPosition = new Vector3(face < 0 ? 1 : -1, 1, 0);
                    rimR.color = new Color(.95f, .35f, .45f, a * .45f * side);
                    float fw = Mathf.Max(12, (float)e.W + 8);
                    shadow.transform.position = new Vector3(px, py + 1, 0);
                    shadow.transform.localScale = new Vector3(fw / 16f, 4 / 16f, 1);
                    shadow.color = new Color(0, 0, .04f, .42f * a);
                });
            }

            var pool = new List<SpriteRenderer>();
            var texture = new Texture2D(1, 1) { filterMode = FilterMode.Point };
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            var dot = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f), 1);
            updates.Add(() =>
            {
                while (pool.Count < world.Shots.Count)
                {
                    var renderer = new GameObject("shot", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                    renderer.transform.SetParent(transform, false);
                    renderer.sprite = dot;
                    renderer.sortingOrder = 9;
                    pool.Add(renderer);
                }
                for (int i = 0; i < pool.Count; i++)
                {
                    pool[i].enabled = i < world.Shots.Count;
                    if (!pool[i].enabled) continue;
                    var s = world.Shots[i];
                    pool[i].transform.position = new Vector3(Mathf.Round((float)s.X), -Mathf.Round((float)s.Y), 0);
                    pool[i].transform.localScale = new Vector3((float)s.R * 2, (float)s.R * 2, 1);
                    pool[i].color = s.Arm == 1 ? new Color32(0xff, 0xe8, 0x7a, 255) : s.Arm == 3 ? new Color32(0xe8, 0xee, 0xff, 255)
                        : s.Arm == 4 ? new Color32(0xff, 0x7a, 0x30, 255)
                        : s.Friend ? new Color32(0x5f, 0xe0, 0xc8, 255) : s.Tint == 1 ? new Color32(0x5e, 0xc8, 0xff, 255)
                        : s.Tint == 2 ? new Color32(0xc9, 0xa3, 0xff, 255)
                        : s.Tint == 3 ? new Color32(0xff, 0xf0, 0xb0, 255) : s.Tint == 4 ? new Color32(0x3f, 0xe0, 0xb0, 255)
                        : s.Tint == 5 ? new Color32(0x8a, 0x6a, 0x3a, 255) : new Color32(0x7d, 0x84, 0xa0, 255);
                }
            });
        }

        [Serializable] class Pose { public int x, y, w, h, ax, face; }
        [Serializable] class Poses { public Pose[] B; }
        [Serializable] class Warden { public Poses frames; }
        [SerializeField] TextAsset wardenFrames;

        public void BindBoss(TextAsset info) => wardenFrames = info;

        void CreateBoss()
        {
            var poses = JsonUtility.FromJson<Warden>(wardenFrames.text).frames.B;
            var sheet = byName["warden_B"];
            var sprites = new Sprite[poses.Length];
            for (int i = 0; i < poses.Length; i++)
            {
                var f = poses[i];
                var rect = new Rect(f.x, sheet.texture.height - f.y - f.h, f.w, f.h);
                sprites[i] = Sprite.Create(sheet.texture, rect, new Vector2(0, 1), 1, 0, SpriteMeshType.FullRect);
            }
            var renderer = new GameObject("warden", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            renderer.transform.SetParent(transform, false);
            renderer.sortingOrder = 8;
            updates.Add(() =>
            {
                var b = world.Boss;
                var state = world.BossState;
                renderer.enabled = false && b != null && world.BossIndex <= 0 && (b.Flash & 2) == 0 && !(state == BossState.Death && b.Time >= 120);
                if (b == null) return;
                int pose = state switch
                {
                    BossState.ChargeWarn => 1, BossState.Charge => 1, BossState.Shield => 1, BossState.SlamWarn => 2,
                    BossState.Slam => b.Time < 6 ? 2 : 3, BossState.Stun => 4, BossState.Death => 4,
                    BossState.SweepWarn => 1, BossState.FlailWarn => 2, BossState.DebrisWarn => 2, BossState.Leap => 2,
                    BossState.Flail => 3, BossState.Sweep => 3, BossState.Debris => 4, BossState.LeapWarn => 4, _ => 0
                };
                var f = poses[pose];
                bool flip = b.Dir * f.face < 0;
                float ax = flip ? f.w - f.ax : f.ax;
                bool shaking = state == BossState.SweepWarn || state == BossState.LeapWarn || state == BossState.ChargeWarn || state == BossState.SlamWarn || state == BossState.Death;
                float left = Mathf.Round((float)(b.X + b.W / 2)) - ax + (shaking && (b.Time & 2) == 0 ? 1 : 0);
                float top = Mathf.Round((float)(b.Y + b.H)) - f.h + 1;
                renderer.sprite = sprites[pose];
                renderer.flipX = flip;
                // 左上が原点の画像は、反転すると左へ折り返すため幅だけ戻す。
                renderer.transform.position = new Vector3(left + (flip ? f.w : 0), -top, 0);
                var color = state == BossState.Shield ? new Color(1f, .7f, .45f)
                    : state == BossState.ChargeWarn || state == BossState.SlamWarn
                        ? Color.Lerp(Color.white, new Color(1f, .35f, .3f), (b.Time >> 2) & 1)
                        : Color.white;
                color.a = state == BossState.Intro ? Mathf.Clamp01((b.Time - 40) / 70f)
                    : state == BossState.Death ? Mathf.Clamp01(1 - b.Time / 120f) : 1;
                renderer.color = color;
            });
        }

        readonly Dictionary<int, Sprite> frames = new Dictionary<int, Sprite>();

        // 毎描画で文字列を作らないよう、番号で引く。
        /// <summary>召喚した味方の絵に使う。</summary>
        public Sprite KnightFrame(EnemyState state, int index) => Frame(EnemyKind.Knight, state, index);

        Sprite Frame(EnemyKind kind, EnemyState state, int index)
        {
            int id = ((int)kind * 32 + (int)state) * 8 + index;
            if (frames.TryGetValue(id, out var sprite)) return sprite;
            var key = kind.ToString().ToLowerInvariant() + "_" + state.ToString().ToLowerInvariant();
            var sheet = byName.TryGetValue(key, out var found) ? found : byName[key.Split('_')[0] + "_idle"];
            var rect = sheet.rect;
            sprite = Sprite.Create(sheet.texture, new Rect(rect.x + index * 96, rect.y, 96, 96), new Vector2(.5f, .5f), 1,
                0, SpriteMeshType.FullRect);
            return frames[id] = sprite;
        }

        [Serializable] class Sign { public int tx; }
        [Serializable] class Signs { public Sign[] signs; }

        IEnumerable<(float x, float y)> SignColumns()
        {
            // stage01.jsonのsignsは [列, 本文] の配列なので、列番号だけを読む。本文の表示は後のPhase。
            var text = stageInfo.text;
            int start = text.IndexOf("\"signs\"", StringComparison.Ordinal), end = text.IndexOf("\"gifts\"", StringComparison.Ordinal);
            foreach (System.Text.RegularExpressions.Match m in
                     System.Text.RegularExpressions.Regex.Matches(text.Substring(start, end - start), @"\[\s*(\d+),\s*"""))
            {
                int tx = int.Parse(m.Groups[1].Value);
                yield return (tx * 16, SignFloor(tx));
            }
        }

        float SignFloor(int tx)
        {
            int ty = 0;
            while (ty < world.Map.Rows && TileMap.Solid(world.Map.At(tx, ty), false)) ty++;
            while (ty < world.Map.Rows && !TileMap.Solid(world.Map.At(tx, ty), false) && world.Map.At(tx, ty) != Tile.Ledge) ty++;
            return ty * 16;
        }

        // 水はHTMLが実行時に描くため、同じ色の半透明タイルをここで作る。波は静止。
        void CreateWater()
        {
            Sprite surface = WaterSprite(true), deep = WaterSprite(false);
            for (int x = 0; x < world.Map.Columns; x++)
            for (int y = 0; y < world.Map.Rows; y++)
            {
                if (world.Map.At(x, y) != Tile.Water) continue;
                var renderer = new GameObject("water", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                renderer.transform.SetParent(transform, false);
                renderer.transform.position = new Vector3(x * 16 + 8, -(y * 16 + 8), 0);
                renderer.sprite = world.Map.At(x, y - 1) == Tile.Water ? deep : surface;
                renderer.sortingOrder = 11; // スライムより手前
            }
        }

        static Sprite WaterSprite(bool surface)
        {
            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Color32 fill = surface ? new Color32(0x1f, 0x4a, 0x6a, 158) : new Color32(0x16, 0x3a, 0x58, 158);
            var pixels = new Color32[256];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = fill;
            if (surface)
                for (int x = 0; x < 16; x++)
                {
                    int row = 1 + Mathf.RoundToInt(Mathf.Sin(x * .25f * 1.6f) * 1.2f); // 上からの行
                    pixels[(15 - Mathf.Clamp(row, 0, 15)) * 16 + x] =
                        x % 5 != 0 ? new Color32(0x5f, 0xb8, 0xd8, 255) : new Color32(0xa3, 0xe6, 0xf7, 255);
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, 16, 16), new Vector2(.5f, .5f), 1);
        }

        void CreateGate(Gate gate)
        {
            // gate.pngは16x48(3タイル)。上端を固定して縦に縮め、巻き上がるように見せる。
            var parts = new List<(SpriteRenderer renderer, int offset)>();
            int height = (gate.Bottom - gate.Top + 1) * 16;
            for (int offset = 0; offset < height; offset += 48) parts.Add((New("gate", 2), offset));
            updates.Add(() =>
            {
                float rest = 1 - (float)gate.Open;
                foreach (var (renderer, offset) in parts)
                {
                    renderer.enabled = rest > 0;
                    renderer.transform.position =
                        new Vector3(gate.Column * 16 + 8, -(gate.Top * 16 + (offset + 24) * rest), 0);
                    renderer.transform.localScale = new Vector3(1, rest, 1);
                }
            });
        }

        /// <summary>毎描画フレーム。cameraLeft/Topは画面左上のHTML座標。</summary>
        public void Draw(float cameraLeft, float cameraTop)
        {
            for (int i = 0; i < backgrounds.Length; i++)
            {
                var size = backgrounds[i].sprite.rect.size;
                float left = cameraLeft - Mathf.Round(cameraLeft * Parallax[i]);
                float top = cameraTop - Mathf.Round(cameraTop * Parallax[i]);
                backgrounds[i].transform.position = new Vector3(left + size.x / 2, -(top + size.y / 2), 0);
            }
            foreach (var update in updates) update();

            var c = world.Chibi;
            chibi.enabled = c != null;
            if (c == null) return;
            // スライム画像は48x32で足元が(24,28)。
            chibi.transform.position = new Vector3(Mathf.Round((float)(c.X + c.W / 2)), -Mathf.Round((float)(c.Y + c.H)) + 12, 0);
            chibi.flipX = c.Dir < 0;
        }

        SpriteRenderer Put(string name, float x, float y, int order, float anchorX, float anchorY,
            float width = 96, float height = 96)
        {
            var renderer = New(name, order);
            Move(renderer, x, y, anchorX, anchorY, width, height);
            return renderer;
        }

        void Watch(string name, double x, double y, Func<string> current)
        {
            var renderer = Put(name, (float)x, (float)y, -2, 40, 80);
            updates.Add(() => renderer.sprite = byName[current()]);
        }

        static void Move(SpriteRenderer renderer, float x, float y, float anchorX, float anchorY, float width, float height) =>
            renderer.transform.position = new Vector3(x - anchorX + width / 2, -(y - anchorY + height / 2), 0);

        SpriteRenderer New(string name, int order)
        {
            var renderer = new GameObject(name, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            renderer.transform.SetParent(transform, false);
            renderer.sprite = byName[name];
            renderer.sortingOrder = order;
            return renderer;
        }
    }
}
