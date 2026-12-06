using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SlimeVania
{
    /// <summary>
    /// タイトルとエンディング(HTML版 drawTitle / drawTitleUI / ending.js を土台に)。
    /// 絵は384x216のドット画面に、ステージから離れた場所へ組んでカメラを向ける。文字は高解像度のUIに重ねる。
    /// 座標はHTMLと同じ(左上が0、下がy+)で書き、ここで反転する。
    /// </summary>
    public sealed partial class SlimeScenes : MonoBehaviour
    {
        public enum Mode { None, Title, Ending }

        // HTML版 ending.js の場面(コマ数とせりふ)
        static readonly (int frames, (int at, string text)[] cues)[] EndScenes =
        {
            (600, new[] { (0, "…とき が きしむ おと が する。") }),
            (960, new[] { (0, "つき が やさしい いろ に もどっていく。"), (420, "とまっていた とき が、ふたたび ながれはじめる。") }),
            (1320, new[] { (0, "…ありがとう、ちいさな しずく。"), (360, "あなたは わたしの なみだ。\nかなしみから うまれて、ゆるし を はこんでくれた。"), (960, "いっしょうけんめい だったね。") }),
            (960, new[] { (0, "けがれ は ねむり、かなしみ は とけて、かね は あさ を つげる。"), (540, "つき は あなた を みおくっている。") }),
            (960, Array.Empty<(int, string)>())
        };

        static readonly Vector3 TitleAt = new Vector3(-20000, 0, 0), EndAt = new Vector3(-30000, 0, 0);
        const int W = 384, H = 216;

        public Mode Current { get; private set; }
        public int MenuIndex { get; private set; }
        public static readonly string[] Menu = { "はじめから", "ステージ　◀ 1 ▶", "ふたりであそぶ：オフ" };
        /// <summary>テストプレイ用のステージ番号(1〜7)。</summary>
        public int SelectedStage { get; private set; } = 1;
        public void TurnStage(int step)
        {
            SelectedStage = (SelectedStage - 1 + step + 7) % 7 + 1;
            Menu[1] = "ステージ　◀ " + SelectedStage + " ▶";
        }
        public void SetTwoPlayer(bool on) => Menu[2] = on ? "ふたりであそぶ：オン" : "ふたりであそぶ：オフ";
        public Vector3 CameraCenter => Current == Mode.Ending ? EndAt : TitleAt;
        /// <summary>鐘を鳴らす合図(エンディングの4場面目)。</summary>
        public event Action Bell;

        Material additive;
        Sprite dot, glow, beam;
        Transform titleRoot, endRoot;
        readonly List<(SpriteRenderer r, float speed, float width, int copy)> layers = new List<(SpriteRenderer, float, float, int)>();
        readonly List<(SpriteRenderer r, Vector2 p, float v, float phase)> motes = new List<(SpriteRenderer, Vector2, float, float)>();
        readonly List<(SpriteRenderer r, float offset)> bats = new List<(SpriteRenderer, float)>();
        Sprite[] batSprites;
        SpriteRenderer moonGlow, halo, slimeBody, slimeGlow, fogA, fogB;
        SpriteRenderer[] beams;
        Transform slimeRoot;
        Sprite slimeIdle, slimeBlink, slimeHappy;
        float time, hopY, hopV, squashX = 1, squashY = 1;
        int hopClock;

        // エンディング
        SpriteRenderer moonHalo, milky, farTown, nearTown, haze;
        readonly List<(SpriteRenderer r, int tier, float phase)> stars = new List<(SpriteRenderer, int, float)>();
        readonly List<(SpriteRenderer r, Vector2 p, Vector2 v, float spin)> shards = new List<(SpriteRenderer, Vector2, Vector2, float)>();
        bool burst;
        SpriteRenderer endSkyNight, endSkyDawn, moonRed, moonPale, crack, endGoddess, endGoddessGlow, endSlime, altar, bell;
        readonly List<SpriteRenderer> waves = new List<SpriteRenderer>();
        readonly List<(SpriteRenderer r, Vector2 p, float v)> endMotes = new List<(SpriteRenderer, Vector2, float)>();
        int scene;
        float frame, total, reveal;
        bool rang;

        // UI
        Canvas canvas;
        Text subTitle, logo, logoShade, tagline, quote, hint, credit, chapters, endText, endHint, thanks, staff1, staff2, staff3, theEnd, endLogo, endSub;
        Text[] menuTexts;
        Image menuFrame, barTop, barBottom, endShade;

        public bool Finished { get; private set; }

        public void Create(Sprite[] backgrounds, Sprite goddess, Sprite idle, Sprite blink, Sprite happy, Material light, Sprite calmMoon = null, Sprite bloodMoon = null, Sprite bloodMoonSmall = null)
        {
            this.calmMoon = calmMoon;
            this.bloodMoon = bloodMoon;
            this.bloodMoonSmall = bloodMoonSmall;
            additive = light;
            slimeIdle = idle; slimeBlink = blink; slimeHappy = happy;
            dot = MakeSprite(1, 1, (x, y) => Color.white);
            glow = MakeSprite(64, 64, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(32, 32)) / 32f, a = Mathf.Clamp01(1 - d);
                return new Color(1, 1, 1, Mathf.Floor(a * a * 10) / 10f);
            });
            beam = MakeSprite(16, 128, (x, y) =>
            {
                float side = 1 - Mathf.Abs(x + .5f - 8) / 8f, along = 1 - y / 128f;
                return new Color(1, 1, 1, Mathf.Floor(side * along * 6) / 6f);
            });
            BuildTitle(backgrounds, goddess);
            BuildEnding(goddess);
            BuildUI();
            Show(Mode.None);
        }

        // ── 組み立て ──────────────────────────────

        SpriteRenderer Put(Transform parent, Sprite sprite, float x, float y, int order, Color color, bool light = false)
        {
            var r = new GameObject("s", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            r.transform.SetParent(parent, false);
            r.sprite = sprite;
            r.sortingOrder = order;
            r.color = color;
            if (light) r.sharedMaterial = additive;
            r.transform.localPosition = new Vector3(x - W / 2f, H / 2f - y, 0);
            return r;
        }

        SpriteRenderer Box(Transform parent, float x, float y, float w, float h, Color color, int order, bool light = false)
        {
            var r = Put(parent, dot, x + w / 2, y + h / 2, order, color, light);
            r.transform.localScale = new Vector3(w, h, 1);
            return r;
        }

        void BuildTitle(Sprite[] backgrounds, Sprite goddess)
        {
            titleRoot = new GameObject("TitleScene").transform;
            // UI(Canvas)の子にすると、画面の大きさに合わせて動いてしまうので親は付けない。
            titleRoot.position = TitleAt;
            // 赤い月の夜空
            Put(titleRoot, MakeSprite(W, H, (x, y) =>
            {
                float k = y / (float)H;
                return Color.Lerp(new Color32(0x0c, 0x08, 0x1c, 255), new Color32(0x3a, 0x12, 0x26, 255), Mathf.Floor(k * k * 8) / 8f);
            }), W / 2f, H / 2f, -60, Color.white);
            moonGlow = Put(titleRoot, glow, 300, 58, -58, new Color(1f, .25f, .2f, .5f), true);
            moonGlow.transform.localScale = new Vector3(3.2f, 3.2f, 1);
            Put(titleRoot, bloodMoonSmall != null ? bloodMoonSmall : Moon(28, new Color32(0xd8, 0x3a, 0x3a, 255), new Color32(0x7a, 0x14, 0x22, 255)), 300, 58, -57, Color.white);
            beams = new SpriteRenderer[3];
            for (int i = 0; i < beams.Length; i++)
            {
                beams[i] = Put(titleRoot, beam, 250 - i * 40, 120, -50, new Color(1f, .45f, .4f, .09f), true);
                beams[i].transform.localScale = new Vector3(2.2f + i, 2.1f, 1);
                beams[i].transform.localRotation = Quaternion.Euler(0, 0, -28 - i * 6);
            }
            // 古城のシルエット(奥と手前の2枚をゆっくり流す)
            var far = Castle(768, 150, 11, new Color32(0x1c, 0x0e, 0x1e, 255), false);
            var near = Castle(768, 120, 29, new Color32(0x0c, 0x05, 0x0c, 255), true);
            foreach (var (sprite, speed, order, top) in new[] { (far, .08f, -45, 60f), (near, .22f, -44, 96f) })
                for (int copy = 0; copy < 2; copy++)
                {
                    var r = Put(titleRoot, sprite, 0, top + sprite.rect.height / 2, order, Color.white);
                    layers.Add((r, speed, sprite.rect.width, copy));
                }
            Box(titleRoot, 0, 0, W, H, new Color32(0x08, 0x02, 0x06, 0x78), -38);
            // 霧
            var fog = MakeSprite(128, 32, (x, y) =>
            {
                float n = Mathf.PerlinNoise(x * .06f, y * .15f) * (1 - Mathf.Abs(y - 16) / 16f);
                return new Color(1, 1, 1, Mathf.Floor(n * 5) / 5f);
            });
            fogA = Put(titleRoot, fog, 192, 170, -36, new Color(.55f, .5f, .8f, .16f), true);
            fogA.transform.localScale = new Vector3(4, 1.6f, 1);
            fogB = Put(titleRoot, fog, 192, 190, -35, new Color(.5f, .55f, .85f, .12f), true);
            fogB.transform.localScale = new Vector3(-4, 1.2f, 1);
            // 女神像(左奥)と光の輪
            halo = Put(titleRoot, glow, 70, 22, -33, new Color(1f, .85f, .5f, .35f), true);
            halo.transform.localScale = new Vector3(1.2f, 1.2f, 1);
            var statue = Put(titleRoot, goddess, 70, 200 - goddess.rect.height / 2, -32, new Color(.78f, .8f, .95f, 1));
            Put(titleRoot, goddess, 71, 200 - goddess.rect.height / 2, -31, new Color(1f, .4f, .35f, .18f), true); // 月の赤い照り返し
            // 城の階段
            var steps = MakeSprite(W, 24, (x, y) =>
            {
                int row = y;
                var c = (Color)new Color32(0x1a, 0x1b, 0x2d, 255);
                if (row % 4 == 0) c = row / 4 % 2 == 1 ? new Color32(0x23, 0x25, 0x3a, 255) : new Color32(0x2a, 0x2b, 0x44, 255);
                return c;
            });
            Put(titleRoot, steps, W / 2f, H - 12, -20, Color.white);
            // スライム
            slimeRoot = new GameObject("slime").transform;
            slimeRoot.SetParent(titleRoot, false);
            slimeRoot.localPosition = new Vector3(0, H / 2f - (H - 24), 0);
            slimeGlow = Put(slimeRoot, glow, W / 2f, H / 2f + 6, 9, new Color(.29f, .75f, 1f, .3f), true);
            slimeGlow.transform.localPosition = new Vector3(0, 6, 0);
            slimeGlow.transform.localScale = new Vector3(1.3f, 1.3f, 1);
            slimeBody = Put(slimeRoot, slimeIdle, W / 2f, H / 2f, 10, Color.white);
            slimeBody.transform.localPosition = new Vector3(0, 12, 0);
            // 月をよぎるコウモリ
            var batA = MakeSprite(9, 5, (x, y) => "..#...#..|.###.###.|#########|....#....|.........".Split('|')[y][x] == '#' ? Color.black : Color.clear);
            var batB = MakeSprite(9, 5, (x, y) => ".........|....#....|.#######.|##.....##|#.......#".Split('|')[y][x] == '#' ? Color.black : Color.clear);
            batSprites = new[] { batA, batB };
            for (int i = 0; i < 5; i++) bats.Add((Put(titleRoot, batA, -20, 40, -52, new Color(.05f, .02f, .04f, 1)), i * 2.7f));
            // 四隅の闇
            var dark = MakeSprite(W, H, (x, y) =>
            {
                float dx = (x - W / 2f) / (W / 2f), dy = (y - H / 2f) / (H / 2f);
                float a = Mathf.Clamp01((Mathf.Sqrt(dx * dx * .8f + dy * dy) - .55f) / .6f);
                return new Color(0, 0, 0, Mathf.Floor(a * 8) / 8f * .9f);
            });
            Put(titleRoot, dark, W / 2f, H / 2f, 8, Color.white);
            // 立ちのぼる光の粒
            var rng = new System.Random(7);
            for (int i = 0; i < 44; i++)
            {
                var p = new Vector2((float)rng.NextDouble() * W, (float)rng.NextDouble() * H);
                motes.Add((Put(titleRoot, dot, p.x, p.y, 5, new Color(1f, .9f, .7f, .5f), true), p, .08f + (float)rng.NextDouble() * .25f, (float)rng.NextDouble() * 6));
            }
        }

        void BuildEnding(Sprite goddess)
        {
            endRoot = new GameObject("EndingScene").transform;
            // UI(Canvas)の子にすると、画面の大きさに合わせて動いてしまうので親は付けない。
            endRoot.position = EndAt;
            Box(endRoot, 0, 0, W, H, new Color32(0x05, 0x07, 0x0e, 255), -70);
            Sprite Sky(Color top, Color bottom) => MakeSprite(W, 155, (x, y) =>
            {
                float k = y / 155f;
                return Color.Lerp(top, bottom, Mathf.Floor(k * 12) / 12f);
            });
            endSkyNight = Put(endRoot, Sky(new Color32(0x10, 0x1b, 0x35, 255), new Color32(0x29, 0x43, 0x64, 255)), W / 2f, 22 + 77.5f, -60, Color.white);
            endSkyDawn = Put(endRoot, Sky(new Color32(0x28, 0x36, 0x5b, 255), new Color32(0xc6, 0xa4, 0x75, 255)), W / 2f, 22 + 77.5f, -59, Color.clear);
            // 星空: 天の川の淡い帯と、明るさの違う3段の星(明るい星は十字に光る)
            milky = Put(endRoot, MakeSprite(W, 155, (x, y) =>
            {
                float band = Mathf.Abs((y - 155 * .25f) - (x - W * .5f) * -.35f) / 40f;
                float n = Mathf.PerlinNoise(x * .03f, y * .05f) * Mathf.PerlinNoise(x * .09f + 4, y * .09f);
                float a = Mathf.Clamp01(1 - band) * n * 1.4f;
                return new Color(.75f, .8f, 1f, Mathf.Floor(a * 6) / 6f * .5f);
            }), W / 2f, 22 + 77.5f, -59, Color.clear, true);
            var srng = new System.Random(31);
            var cross = MakeSprite(5, 5, (x, y) => x == 2 || y == 2 ? new Color(1, 1, 1, x == 2 && y == 2 ? 1 : .45f) : new Color(0, 0, 0, 0));
            for (int i = 0; i < 140; i++)
            {
                int tier = i < 8 ? 2 : i < 40 ? 1 : 0;
                float sx = (float)srng.NextDouble() * W, sy = 24 + (float)Math.Pow(srng.NextDouble(), 1.4) * 110;
                var r = Put(endRoot, tier == 2 ? cross : dot, sx, sy, -58, Color.clear, true);
                stars.Add((r, tier, (float)srng.NextDouble() * 6));
            }
            // 遠い街と、手前の街(奥行き)。間に霞
            farTown = Put(endRoot, Castle(W * 2, 60, 53, new Color32(0x1e, 0x2c, 0x48, 255), true), W, 132 - 30 + 20, -53, Color.clear);
            haze = Put(endRoot, MakeSprite(W, 40, (x, y) => new Color(.6f, .7f, .9f, Mathf.Floor((1 - Mathf.Abs(y - 20) / 20f) * 4) / 4f * .35f)), W / 2f, 132, -52, Color.clear, true);
            nearTown = Put(endRoot, Castle(W * 2, 70, 77, new Color32(0x10, 0x18, 0x2c, 255), true), W, 152 - 35 + 22, -51, Color.clear);
            var corona = Put(endRoot, glow, 247, 85, -58, new Color(1f, .8f, .55f, .3f), true);
            corona.transform.localScale = new Vector3(4f, 4f, 1);
            moonRed = Put(endRoot, bloodMoon != null ? bloodMoon : Moon(40, new Color32(0xc8, 0x3c, 0x38, 255), new Color32(0x6a, 0x16, 0x20, 255)), 247, 85, -56, Color.white);
            // 穏やかな本物の月(Codexで作った見本を82ドットに縮めたもの)。無ければ手続きで描く
            moonPale = Put(endRoot, calmMoon != null ? calmMoon : RealMoon(40), 247, 85, -55, Color.clear);
            moonHalo = Put(endRoot, glow, 247, 85, -57, new Color(1f, .97f, .85f, 0), true);
            for (int i = 0; i < 96; i++) shards.Add((Box(endRoot, 247, 85, 2 + i % 3 * 2, 2 + i % 2, Color.clear, -53), Vector2.zero, Vector2.zero, 0f));
            crack = Put(endRoot, Crack(), 247, 85, -54, new Color(1f, .94f, .8f, 0), true);
            // 陸と海(HTMLの丘の形)
            var land = MakeSprite(W, 91, (x, y) =>
            {
                int hy = 125 + y;
                float top = 125 + Mathf.Sin(x * .018f) * 9 + Mathf.Sin(x * .043f) * 4;
                if (hy >= 153) return new Color32(0x14, 0x22, 0x39, 255);
                return hy >= top ? new Color32(0x17, 0x26, 0x3d, 255) : new Color(0, 0, 0, 0);
            });
            Put(endRoot, land, W / 2f, 216 - 45.5f, -50, Color.white);
            for (int i = 0; i < 9; i++) waves.Add(Box(endRoot, 12 + i * 42, 148 + i % 3 * 3, 17, 1, new Color32(0x52, 0x62, 0x7a, 255), -49));
            // 鐘楼と鐘
            // ゴシックの鐘楼: とがった屋根と十字、アーチ窓。月の側(右)の縁だけ明るい
            Put(endRoot, BellTower(), 60, 51 + 52, -48, Color.white);
            bell = Box(endRoot, 58, 94, 5, 7, new Color32(0x9e, 0x96, 0x7f, 255), -46);
            // 祭壇の岩(はじめの2場面)
            altar = Box(endRoot, 145, 136, 1, 1, Color.clear, -47);
            // 女神像とスライム
            endGoddessGlow = Put(endRoot, glow, 105, 100, -45, new Color(1f, .9f, .6f, 0), true);
            endGoddessGlow.transform.localScale = new Vector3(1.6f, 1.6f, 1);
            endGoddess = Put(endRoot, goddess, 105, 155 - goddess.rect.height * .25f, -44, Color.clear);
            endGoddess.transform.localScale = new Vector3(.5f, .5f, 1);
            endSlime = Put(endRoot, slimeHappy, 151, 174 - 16, -40, Color.clear);
            BuildGrand();
            var rng = new System.Random(901);
            for (int i = 0; i < 36; i++)
            {
                var p = new Vector2((float)rng.NextDouble() * W, 28 + (float)rng.NextDouble() * 118);
                endMotes.Add((Put(endRoot, dot, p.x, p.y, -30, new Color(1f, .94f, .76f, 0), true), p, .08f + (float)rng.NextDouble() * .25f));
            }
        }

        void BuildUI()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 12;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(768, 432);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            GameFrame.Fit(gameObject, new Vector2(768, 432));
            var gold = new Color32(0xff, 0xd8, 0x80, 255);
            // 骨のような白い文字に、血の色のにじみ
            subTitle = Label(22, 14, new Color32(0x8a, 0x80, 0x98, 255));
            logoShade = Label(41, 64, new Color32(0x6a, 0x06, 0x10, 255), 3);
            logo = Label(40, 64, new Color32(0xec, 0xe4, 0xd4, 255));
            var bleed = logo.gameObject.AddComponent<Outline>();
            bleed.effectColor = new Color32(0xc8, 0x14, 0x62, 255);
            bleed.effectDistance = new Vector2(2, -2);
            tagline = Label(70, 19, new Color32(0xc8, 0x3c, 0x40, 255));
            quote = Label(88, 14, new Color32(0xa8, 0xa0, 0xb8, 255));
            menuFrame = MakeImage(new Vector2(0, 0), new Vector2(190, 2), new Color32(0x8c, 0xc8, 0xff, 0xff));
            menuTexts = new Text[Menu.Length];
            for (int i = 0; i < Menu.Length; i++) menuTexts[i] = Label(124 + i * 17, 18, Color.white);
            hint = Label(180, 12, new Color32(0x9a, 0xa4, 0xd0, 255));
            credit = Label(206, 11, new Color32(0x6a, 0x63, 0x80, 255));
            credit.alignment = TextAnchor.MiddleLeft;
            credit.rectTransform.anchoredPosition = new Vector2(-380 + 370, credit.rectTransform.anchoredPosition.y);
            chapters = Label(206, 11, new Color32(0x5a, 0x54, 0x70, 255));
            chapters.alignment = TextAnchor.MiddleRight;
            chapters.rectTransform.anchoredPosition = new Vector2(380 - 370, chapters.rectTransform.anchoredPosition.y);

            barTop = MakeImage(new Vector2(0, 216 - 22), new Vector2(2000, 44), Color.black);
            barBottom = MakeImage(new Vector2(0, -216 + 39), new Vector2(2000, 78), Color.black);
            endShade = MakeImage(new Vector2(0, 0), new Vector2(2000, 310), new Color32(0x05, 0x07, 0x0e, 0xcc));
            endText = Label(190, 15, new Color32(0xe4, 0xdf, 0xce, 255));
            endText.alignment = TextAnchor.UpperLeft;
            endText.rectTransform.sizeDelta = new Vector2(680, 70);
            endText.rectTransform.anchoredPosition = new Vector2(0, (108 - 190) * 2 + 4);
            endHint = Label(208, 10, new Color32(0x88, 0x8b, 0x99, 255));
            endLogo = Label(42, 56, gold);
            endLogo.gameObject.AddComponent<Outline>().effectColor = new Color32(0x2a, 0x02, 0x06, 255);
            endSub = Label(66, 16, new Color32(0xc8, 0x3c, 0x40, 255));
            thanks = Label(91, 18, new Color32(0xe4, 0xdf, 0xce, 255));
            staff1 = Label(0, 16, new Color32(0xd2, 0xc3, 0xa2, 255));
            staff2 = Label(0, 14, new Color32(0xb2, 0xb9, 0xc4, 255));
            staff3 = Label(0, 16, new Color32(0xd2, 0xc3, 0xa2, 255));
            theEnd = Label(165, 22, new Color32(0xff, 0xf0, 0xcb, 255));
            BuildTitleDecor();
            BuildTitleArt();
        }

        Sprite calmMoon, bloodMoon, bloodMoonSmall;

        static Font serif;

        /// <summary>ゴシックホラーには明朝。Macのヒラギノ明朝などを使い、無ければ標準。Web版では配布可の明朝を同梱すること。</summary>
        static Font Serif()
        {
            if (serif != null) return serif;
            var installed = new System.Collections.Generic.HashSet<string>(Font.GetOSInstalledFontNames());
            foreach (var name in new[] { "Hiragino Mincho ProN", "ヒラギノ明朝 ProN", "Yu Mincho", "游明朝", "Noto Serif CJK JP", "Noto Serif JP", "MS PMincho" })
                if (installed.Contains(name)) return serif = Font.CreateDynamicFontFromOSFont(name, 32);
            return serif = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        Text Label(float htmlY, int size, Color color, float shadow = 0)
        {
            var text = new GameObject("t", typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(transform, false);
            text.rectTransform.sizeDelta = new Vector2(740, 80);
            text.rectTransform.anchoredPosition = new Vector2(shadow, (108 - htmlY) * 2 - shadow);
            text.font = Serif();
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = color;
            text.raycastTarget = false;
            if (shadow == 0)
            {
                var s = text.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0, 0, 0, .8f);
                s.effectDistance = new Vector2(1.5f, -1.5f);
            }
            return text;
        }

        Image MakeImage(Vector2 at, Vector2 size, Color color)
        {
            var image = new GameObject("i", typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(transform, false);
            image.rectTransform.anchoredPosition = at;
            image.rectTransform.sizeDelta = size;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        // ── 切り替え ──────────────────────────────

        public void Show(Mode mode)
        {
            StopGrandSound();
            Current = mode;
            Finished = false;
            bool title = mode == Mode.Title, ending = mode == Mode.Ending;
            titleRoot.gameObject.SetActive(title);
            endRoot.gameObject.SetActive(ending);
            foreach (var t in new[] { subTitle, logo, logoShade, tagline, quote, hint, credit, chapters }) t.enabled = title;
            foreach (var t in menuTexts) t.enabled = title;
            menuFrame.enabled = title;
            foreach (var t in new[] { endText, endHint, thanks, staff1, staff2, staff3, theEnd, endLogo, endSub }) t.enabled = ending;
            barTop.enabled = barBottom.enabled = endShade.enabled = ending;
            if (title)
            {
                subTitle.text = "";
                logo.text = logoShade.text = "ひかりのしずくⅡ";
                tagline.text = "― あかい つきと とまった とき ―";
                quote.text = "「ちいさな しずく。ときを ほどいて おいで。」";
                credit.text = "VOICEVOX:春日部つむぎ";
                chapters.text = "ぜん ななしょう";
                for (int i = 0; i < Menu.Length; i++) menuTexts[i].text = Menu[i];
                MenuIndex = 0;
            }
            ShowTitleDecor(title);
            if (ending) { scene = 0; frame = 0; total = 0; reveal = 0; rang = false; burst = false; flashLevel = 0; }
        }

        public void MoveMenu(int step) => MenuIndex = (MenuIndex + step + Menu.Length) % Menu.Length;

        /// <summary>描画フレームごと。</summary>
        public void Tick(float delta, bool advance, bool skip)
        {
            if (Current == Mode.None) return;
            time += delta;
            if (Current == Mode.Title) TickTitle(delta);
            else TickEnding(delta, advance, skip);
        }

        void TickTitle(float delta)
        {
            float t = time;
            // 古城をゆっくり流す(HTML: camx = t*.25 / フレーム)
            foreach (var (r, speed, width, copy) in layers)
            {
                float offset = -Mathf.Repeat(t * 15 * speed, width);
                var p = r.transform.localPosition;
                p.x = Mathf.Round(offset + width / 2 - W / 2f + copy * width);
                r.transform.localPosition = p;
            }
            moonGlow.color = new Color(1f, .25f, .2f, .42f + Mathf.Sin(t * 1.3f) * .08f);
            for (int i = 0; i < beams.Length; i++)
                beams[i].color = new Color(1f, .45f, .4f, .06f + Mathf.Sin(t * .7f + i * 1.7f) * .035f);
            var fp = fogA.transform.localPosition; fp.x = Mathf.Round(Mathf.Sin(t * .11f) * 40); fogA.transform.localPosition = fp;
            fp = fogB.transform.localPosition; fp.x = Mathf.Round(Mathf.Sin(t * .08f + 2) * 60); fogB.transform.localPosition = fp;
            halo.color = new Color(1f, .85f, .5f, .28f + Mathf.Sin(t * 1.1f) * .08f);
            // コウモリは12秒ごとに群れで月の前を横切る
            foreach (var (r, offset) in bats)
            {
                float k = Mathf.Repeat(t - offset * .35f, 12) / 4f;
                r.enabled = k < 1;
                if (!r.enabled) continue;
                float bx = Mathf.Lerp(-20, W + 20, k), by = 30 + offset * 4 + Mathf.Sin(k * 9 + offset) * 6;
                r.transform.localPosition = new Vector3(Mathf.Round(bx - W / 2f), Mathf.Round(H / 2f - by), 0);
                r.sprite = batSprites[(int)(t * 10 + offset) & 1];
            }

            // スライム: ゆったり呼吸、ときどき ぴょん(HTMLの数値を秒へ)
            float frames = delta * 60;
            hopClock++;
            if (hopClock % 420 == 300 && hopY == 0) { hopV = -2.6f; squashX = .82f; squashY = 1.18f; }
            if (hopY < 0 || hopV < 0)
            {
                hopV += .12f * frames;
                hopY = Mathf.Min(0, hopY + hopV * frames);
                if (hopY == 0) { hopV = 0; squashX = 1.18f; squashY = .84f; }
            }
            squashX += (1 - squashX) * .05f * frames;
            squashY += (1 - squashY) * .05f * frames;
            float breath = Mathf.Sin(t * 2.1f) * .045f;
            slimeBody.transform.localPosition = new Vector3(0, 12 - Mathf.Round(hopY), 0);
            slimeBody.transform.localScale = new Vector3(squashX * (1 - breath * .6f), squashY * (1 + breath), 1);
            slimeBody.sprite = (time * 60 % 170) < 6 ? slimeBlink : slimeIdle;
            slimeGlow.color = new Color(.29f, .75f, 1f, .26f + Mathf.Sin(t * 2.1f) * .05f);

            for (int i = 0; i < motes.Count; i++)
            {
                var (r, p, v, phase) = motes[i];
                p.y -= v * frames * .6f;
                p.x += Mathf.Sin(t * .7f + phase) * .05f * frames;
                if (p.y < 0) p.y = H;
                motes[i] = (r, p, v, phase);
                r.transform.localPosition = new Vector3(Mathf.Round(p.x - W / 2f), Mathf.Round(H / 2f - p.y), 0);
                r.color = new Color(1f, .9f, .7f, .15f + .4f * (.5f + .5f * Mathf.Sin(t * 1.6f + phase)));
            }

            // UI: 決定中の項目に金の枠。文字は少し明滅
            for (int i = 0; i < Menu.Length; i++)
            {
                bool on = i == MenuIndex;
                menuTexts[i].color = on ? Color.white : (Color)new Color32(0x84, 0x8c, 0xb8, 255);
                menuTexts[i].text = on ? "✦　" + Menu[i] + "　✦" : Menu[i];
            }
            // 選んだ項目の下に、血の色の細い線
            var under = menuTexts[MenuIndex].rectTransform.anchoredPosition;
            menuFrame.rectTransform.anchoredPosition = under + new Vector2(0, -15);
            menuFrame.rectTransform.sizeDelta = new Vector2(150 + Mathf.Sin(t * 3) * 10, 2);
            // ろうそくの灯のように、ときどき文字がゆらぐ
            float flicker = Mathf.PerlinNoise(t * 3.1f, 0) > .78f ? .7f : 1f;
            logo.color = new Color(.93f * flicker, .89f * flicker, .83f * flicker, 1);
            logoShade.color = new Color(.42f, .02f, .06f, .75f + Mathf.Sin(t * 1.2f) * .2f);
            hint.text = ((int)(t * 1.5f) & 1) == 0 ? "↑↓ えらぶ　←→ 面をかえる　Z けってい" : "";
            TickTitleDecor(t);
        }

        void TickEnding(float delta, bool advance, bool skip)
        {
            float frames = delta * 60;
            var (length, cues) = EndScenes[scene];
            string before = Cue(cues);
            frame += frames;
            total += frames;
            reveal += .45f * frames;
            string now = Cue(cues);
            if (now != before) reveal = 0;
            if (scene == 3 && !rang && frame >= 480) { rang = true; Bell?.Invoke(); }

            if (skip)
            {
                if (scene < 4) { scene = 4; frame = 0; reveal = 0; }
                else { Finished = true; return; }
            }
            else if (advance && frame > 20)
            {
                if (scene == 4) { if (frame >= 720) { Finished = true; return; } frame = 720; }
                else if (reveal < now.Length) reveal = now.Length;
                else
                {
                    int next = Array.FindIndex(cues, c => c.at > frame);
                    if (next >= 0) { frame = cues[next].at; reveal = 0; }
                    else { scene++; frame = 0; reveal = 0; }
                }
            }
            if (frame >= EndScenes[scene].frames)
            {
                if (scene == 4) { Finished = true; return; }
                scene++; frame = 0; reveal = 0;
            }
            DrawEnding();
        }

        float flashLevel;

        /// <summary>赤い殻が割れて、花びらのように散る。</summary>
        void Burst()
        {
            burst = true;
            flashLevel = 1;
            Bell?.Invoke();
            var rng = new System.Random(42);
            for (int i = 0; i < shards.Count; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2, speed = .6f + (float)rng.NextDouble() * (i % 4 == 0 ? 3.4f : 1.8f);
                var start = new Vector2(247 + Mathf.Cos(a) * 34, 85 + Mathf.Sin(a) * 34);
                shards[i] = (shards[i].r, start, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed, (float)rng.NextDouble() * 8 - 4);
            }
        }

        void UpdateShards()
        {
            flashLevel = Mathf.Max(0, flashLevel - .02f);
            endShade.enabled = flashLevel > 0 || scene == 4;
            if (flashLevel > 0 && scene != 4) endShade.color = new Color(1f, .95f, .88f, flashLevel * .85f);
            for (int i = 0; i < shards.Count; i++)
            {
                var (r, p, v, spin) = shards[i];
                if (!burst) { r.color = Color.clear; continue; }
                p += v;
                v.y += .015f;
                v *= .99f;
                shards[i] = (r, p, v, spin);
                r.transform.localPosition = new Vector3(Mathf.Round(p.x - W / 2f), Mathf.Round(H / 2f - p.y), 0);
                r.transform.localRotation = Quaternion.Euler(0, 0, total * spin);
                float life = Mathf.Clamp01(1 - (frame - 420) / 300f);
                r.color = scene == 1 ? new Color(.85f, .16f, .2f, life) : Color.clear;
            }
        }

        string Cue((int at, string text)[] cues)
        {
            string text = "";
            foreach (var c in cues) if (c.at <= frame) text = c.text;
            return text;
        }

        void DrawEnding()
        {
            int n = scene;
            float t = frame, length = EndScenes[n].frames;
            float fade = Mathf.Clamp01(Mathf.Min(t / 90, (length - t) / 70));
            float dawn = n == 3 ? Mathf.Clamp01(t / 960) : n == 4 ? 1 : 0;
            // 2場面目: 420コマ目で赤い殻が割れ、60コマで本物の月へ
            float heat = n == 0 ? 1 : n == 1 ? 1 - Mathf.Clamp01((t - 420) / 60) : 0;
            if (n == 1 && t >= 420 && !burst) Burst();
            UpdateShards();
            // カメラ: 月へ寄る(0→400)、割れて引く(440→940)。エンディング全体は endRoot の拡大で撮る
            float push = n == 1 ? Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 400)) * (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 440) / 500))) : 0;
            float zoom = 1 + push * .7f;
            var moonAt = new Vector3(247 - W / 2f, H / 2f - 85, 0);
            endRoot.localScale = new Vector3(zoom, zoom, 1);
            // 月を画面の中央寄りへ運びながら寄る
            var moonOnScreen = Vector3.Lerp(moonAt, moonAt * .35f, push);
            endRoot.position = EndAt + moonOnScreen - moonAt * zoom + new Vector3(0, n == 2 ? -Mathf.SmoothStep(0, 6, Mathf.Clamp01(t / 300)) : 0, 0);
            float shake = n == 1 && t > 380 && t < 440 ? (t % 4 < 2 ? 1 : -1) * (t - 380) / 30f : 0;
            endRoot.position += new Vector3(Mathf.Round(shake), 0, 0);
            moonHalo.color = new Color(1f, .97f, .85f, fade * (1 - heat) * (.18f + (n == 1 ? Mathf.Clamp01(1 - (t - 420) / 120) * .6f : 0)));
            moonHalo.transform.localScale = Vector3.one * (2.6f + (n == 1 ? Mathf.Clamp01((t - 420) / 200) * 1.4f : 1.4f));
            endSkyNight.color = new Color(1, 1, 1, fade);
            endSkyDawn.color = new Color(1, 1, 1, fade * dawn);
            // 星はまたたき、夜明けとともに薄れる。明るい星ほど遅くまで残る
            foreach (var (r, tier, phase) in stars)
            {
                float twinkle = .55f + .45f * Mathf.Sin(total * (.03f + tier * .01f) + phase * 7);
                float keep = Mathf.Clamp01(1 - dawn * (1.3f - tier * .3f));
                r.color = new Color(.92f, .94f, 1f, fade * keep * twinkle * (.35f + tier * .3f));
            }
            milky.color = new Color(1, 1, 1, fade * (1 - dawn) * .9f);
            // 奥行き: 遠い街ほどゆっくり、手前ほど速く流れる(ゆるいカメラの横移動)
            float drift = total * .02f;
            farTown.transform.localPosition = new Vector3(Mathf.Round(W / 2f - Mathf.Repeat(drift * .4f, W)), farTown.transform.localPosition.y, 0);
            nearTown.transform.localPosition = new Vector3(Mathf.Round(W / 2f - Mathf.Repeat(drift, W)), nearTown.transform.localPosition.y, 0);
            farTown.color = new Color(Mathf.Lerp(1, 1.6f, dawn), Mathf.Lerp(1, 1.4f, dawn), Mathf.Lerp(1, 1.2f, dawn), fade);
            nearTown.color = new Color(1, 1, 1, fade);
            haze.color = new Color(1, Mathf.Lerp(1, .9f, dawn), Mathf.Lerp(1, .8f, dawn), fade * (.7f + dawn * .3f));
            moonRed.color = new Color(1, 1, 1, fade * heat);
            moonPale.color = new Color(1, 1, 1, fade * (1 - heat));
            float tremble = n == 1 && t < 420 ? Mathf.Clamp01(t / 400) : 0;
            moonRed.transform.localScale = new Vector3(1 + tremble * .03f * Mathf.Sin(total * .9f), 1 + tremble * .03f * Mathf.Cos(total * .8f), 1);
            float crackLight = n == 0 ? Mathf.Clamp01((t - 120) / 360) * .5f : n == 1 ? (t < 420 ? .5f + .5f * Mathf.Clamp01(t / 400) : heat) : 0;
            crack.color = new Color(1f, .94f, .8f, fade * crackLight * .8f);
            float flow = n == 0 ? 0 : n == 1 ? Mathf.Clamp01(t / 720) : 1;
            for (int i = 0; i < waves.Count; i++)
            {
                var p = waves[i].transform.localPosition;
                p.x = Mathf.Round(12 + i * 42 + 8.5f - W / 2f + Mathf.Sin(total * .012f + i) * 5 * flow);
                waves[i].transform.localPosition = p;
            }
            var b = bell.transform.localPosition;
            b.x = Mathf.Round(60.5f - W / 2f + Mathf.Sin(total * .018f) * 2 * flow);
            bell.transform.localPosition = b;
            altar.color = Color.clear;
            float statue = n == 2 || n == 3 ? fade : 0;
            endGoddess.color = new Color(.85f, .88f, 1f, statue);
            endGoddessGlow.color = new Color(1f, .9f, .6f, statue * (.35f + Mathf.Sin(total * .03f) * .1f));
            endSlime.color = new Color(1, 1, 1, n == 2 || n == 3 ? fade : 0);
            var sp = endSlime.transform.localPosition;
            sp.x = (n == 2 ? 151 : 168) - W / 2f;
            sp.y = H / 2f - 158 + Mathf.Round(Mathf.Abs(Mathf.Sin(total * .05f)) * 1.5f);
            endSlime.transform.localPosition = sp;
            for (int i = 0; i < endMotes.Count; i++)
            {
                var (r, p, v) = endMotes[i];
                p.x = (p.x + v * flow) % W;
                p.y -= v * .18f * flow;
                if (p.y < 28) p.y = 146;
                endMotes[i] = (r, p, v);
                r.transform.localPosition = new Vector3(Mathf.Round(p.x - W / 2f), Mathf.Round(H / 2f - p.y), 0);
                r.color = new Color(1f, .94f, .76f, fade * (.2f + .35f * (.5f + .5f * Mathf.Sin(total * .018f + p.x))));
            }

            DrawGrand(n, t, fade);

            // 文字
            bool roll = n == 4;
            if (roll) endShade.color = new Color32(0x05, 0x07, 0x0e, (byte)(0xcc * fade));
            string cue = Cue(EndScenes[n].cues);
            endText.text = roll ? "" : cue.Substring(0, Mathf.Min(cue.Length, (int)reveal));
            endText.color = new Color(.9f, .87f, .81f, fade);
            float a = roll ? fade : 0;
            endSub.text = "― あかい つきと とまった とき ―"; endSub.color = new Color(.78f, .24f, .26f, a);
            endLogo.text = "ひかりのしずくⅡ"; endLogo.color = new Color(.93f, .89f, .83f, a);
            string thank = "あそんでくれて ありがとう";
            thanks.text = thank.Substring(0, Mathf.Min(thank.Length, (int)(t * .13f)));
            thanks.color = new Color(.9f, .87f, .81f, a);
            float rollK = Mathf.Clamp01((t - 150) / 450), y = 157 - rollK * 39, staffA = a * Mathf.Clamp01((t - 120) / 100);
            Place(staff1, y, "制作：タイタン", staffA);
            Place(staff2, y + 15, "世界観・ドット絵・プログラム", staffA);
            Place(staff3, y + 28, "Claude と Codex", staffA);
            theEnd.text = "THE END";
            theEnd.color = new Color(1f, .94f, .8f, a * Mathf.Clamp01((t - 600) / 120));
            endHint.text = roll ? "Z：タイトルへ" : "Z：つぎへ　P：エンドロールへ";
        }

        static void Place(Text text, float htmlY, string value, float alpha)
        {
            text.text = value;
            text.rectTransform.anchoredPosition = new Vector2(0, (108 - htmlY) * 2);
            var c = text.color; c.a = alpha; text.color = c;
        }

        // ── 絵の部品 ──────────────────────────────

        /// <summary>ドット絵の月。明るい側から影の側へ段に塗り、クレーターを置く。</summary>
        static Sprite Moon(int radius, Color light, Color dark)
        {
            int size = radius * 2 + 2;
            var craters = new[] { (-.35f, -.2f, .22f), (.3f, .25f, .16f), (.1f, -.45f, .12f), (-.15f, .4f, .1f), (.45f, -.1f, .09f) };
            return MakeSprite(size, size, (x, y) =>
            {
                float dx = (x + .5f - size / 2f) / radius, dy = (y + .5f - size / 2f) / radius, d = dx * dx + dy * dy;
                if (d > 1) return new Color(0, 0, 0, 0);
                float shade = Mathf.Clamp01(.65f - dx * .25f - dy * .3f);
                foreach (var (cx, cy, r) in craters)
                    if ((dx - cx) * (dx - cx) + (dy - cy) * (dy - cy) < r * r) shade -= .18f;
                if (d > .86f) shade += .12f;
                return Color.Lerp(dark, light, Mathf.Floor(Mathf.Clamp01(shade) * 6) / 6f);
            });
        }

        /// <summary>ゴシックの城のシルエット。尖塔、とがった屋根、ぽつぽつ灯る窓。左右がつながる。</summary>
        static Sprite Castle(int width, int height, int seed, Color body, bool windows)
        {
            var rng = new System.Random(seed);
            var top = new int[width];
            for (int x = 0; x < width; x++) top[x] = height - 18 - (int)(Mathf.PerlinNoise(x * .02f, seed) * 14);
            var lit = new List<Vector2Int>();
            int at = 0;
            while (at < width)
            {
                int w = 10 + rng.Next(18), h = 30 + rng.Next(height - 50), spire = 8 + rng.Next(22);
                for (int x = at; x < at + w && x < width; x++)
                {
                    int peak = (int)(spire * (1 - Mathf.Abs(x - at - w / 2f) / (w / 2f)));
                    top[x] = Mathf.Min(top[x], height - h - peak);
                    if (rng.Next(9) == 0) top[x] = Mathf.Min(top[x], height - h - peak - 2);
                }
                if (windows && rng.Next(2) == 0) lit.Add(new Vector2Int(at + w / 2, height - h + 6 + rng.Next(10)));
                // 細い尖塔のてっぺんの十字
                if (rng.Next(3) == 0 && at + w / 2 < width) for (int y = 0; y < 5; y++) top[at + w / 2] = Mathf.Min(top[at + w / 2], height - h - spire - 4);
                at += w + rng.Next(14);
            }
            return MakeSprite(width, height, (x, y) =>
            {
                foreach (var l in lit)
                    if (x >= l.x - 1 && x <= l.x && y >= l.y && y <= l.y + 2) return new Color32(0xd8, 0x8a, 0x3a, 255);
                return y >= top[x] ? body : new Color(0, 0, 0, 0);
            });
        }

        static Sprite BellTower()
        {
            Color body = new Color32(0x1c, 0x27, 0x3d, 255), lit = new Color32(0x3a, 0x4a, 0x68, 255), hole = new Color32(0x08, 0x0e, 0x1a, 255);
            return MakeSprite(26, 104, (x, y) =>
            {
                // 十字
                if (y < 8) return (x == 13 && y > 0) || (y == 3 && x >= 11 && x <= 15) ? (Color)lit : Color.clear;
                // とがった屋根
                if (y < 34)
                {
                    float half = (y - 8) / 26f * 11;
                    if (Mathf.Abs(x + .5f - 13) > half + .5f) return Color.clear;
                    return x + .5f > 13 + half - 1.5f ? lit : body;
                }
                if (x < 4 || x > 21) return y >= 34 && y < 37 && x >= 2 && x <= 23 ? (Color)lit : Color.clear;
                // アーチ窓(鐘の部屋)
                bool arch = x >= 8 && x <= 17 && y >= 40 && y <= 58 && (y >= 45 || (x - 12.5f) * (x - 12.5f) + (y - 45) * (y - 45) * 1.2f < 26);
                if (arch) return hole;
                // 細い窓
                if (y >= 70 && y <= 80 && (x == 9 || x == 16)) return new Color32(0xc8, 0x8a, 0x40, 255);
                if (y % 12 == 0) return lit * .8f;
                return x >= 20 ? lit : body;
            });
        }

        /// <summary>月のひび。ギザギザに走る。</summary>
        static Sprite Crack()
        {
            var rng = new System.Random(5);
            int h = 72, x = 6;
            var path = new int[h];
            for (int y = 0; y < h; y++) { if (rng.Next(3) == 0) x = Mathf.Clamp(x + rng.Next(3) - 1, 2, 10); path[y] = x; }
            return MakeSprite(13, h, (px, py) =>
                px == path[py] || (py % 9 == 4 && Mathf.Abs(px - path[py]) == 2 - (py / 9) % 2 * 4 / 2) ? Color.white : new Color(0, 0, 0, 0));
        }

        static Sprite RealMoon(int radius)
        {
            int size = radius * 2 + 2;
            return MakeSprite(size, size, (x, y) =>
            {
                float dx = (x + .5f - size / 2f) / radius, dy = (y + .5f - size / 2f) / radius, d = dx * dx + dy * dy;
                if (d > 1) return new Color(0, 0, 0, 0);
                float z = Mathf.Sqrt(1 - d);
                // 正面からやや左上の光。縁は少し暗い
                float light = Mathf.Clamp01(.35f + .65f * (z * .85f - dx * .2f - dy * .15f));
                // 月の海: 大きくゆるいまだら
                float sea = Mathf.PerlinNoise(dx * 1.6f + 3.1f, dy * 1.6f + 7.7f);
                sea = Mathf.SmoothStep(0, 1, Mathf.Clamp01((sea - .45f) * 3f)) * .28f;
                float fine = (Mathf.PerlinNoise(dx * 9 + 1, dy * 9 + 5) - .5f) * .06f;
                float v = Mathf.Clamp01(light - sea + fine);
                var bright = new Color(.99f, .96f, .88f);
                var shadow = new Color(.55f, .56f, .62f);
                var c = Color.Lerp(shadow, bright, v);
                // 縁は1ドットだけ柔らかく
                c.a = d > .93f ? .75f : 1;
                return c;
            });
        }

        static Sprite MakeSprite(int width, int height, Func<int, int, Color> paint)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = paint(x, height - 1 - y);
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f), 1, 0, SpriteMeshType.FullRect);
        }
    }
}
