using UnityEngine;
using UnityEngine.UI;

namespace SlimeVania
{
    /// <summary>HTML版の drawHUD に合わせた常時表示。座標は384x216(左上が原点、下がy+)。右の枠は Unity版の技。</summary>
    public sealed class HtmlHud : MonoBehaviour
    {
        sealed class Slot { public Image Dim; public Text Wait; }

        StageWorld world;
        SlimeScreens screens;
        SlimeScenes scenes;
        SlimeOpening opening;
        SlimeSelect select;
        SlimeInput input;
        Text padMagic;
        GameObject root;
        Image hp, gauge, floating;
        Text hpText, gaugeText, silver, drops;
        readonly Slot[] slots = new Slot[4];
        readonly Image[] marks = new Image[4], glows = new Image[4];
        readonly Sprite[] icons = new Sprite[7];
        readonly Image[] armIcons = new Image[Progress.Arms], armFlash = new Image[Progress.Arms];
        readonly Text[] armLevels = new Text[Progress.Arms];
        readonly float[] armGlow = new float[Progress.Arms];
        int using_ = -1;
        float usingTime;

        // 波動・炎・雷・氷・必殺・召喚・宝石
        internal static readonly string[][] Art =
        {
            new[] { "..x..x.", "...x..x", "x...x.x", "x...x.x", "x...x.x", "...x..x", "..x..x." },
            new[] { "...x...", "..xx...", "..xxx..", ".xxxxx.", "xxx.xxx", "xx...xx", ".xxxxx." },
            new[] { "....xx.", "...xx..", "..xx...", ".xxxxx.", "...xx..", "..xx...", ".x....." },
            new[] { "x..x..x", ".x.x.x.", "..xxx..", "xxxxxxx", "..xxx..", ".x.x.x.", "x..x..x" },
            new[] { "...x...", "...x...", "..xxx..", "xxxxxxx", "..xxx..", ".xx.xx.", ".x...x." },
            new[] { "..xxx..", ".x...x.", "x..x..x", "x.xxx.x", "x..x..x", ".x...x.", "..xxx.." },
            new[] { "...x...", "..xxx..", ".xxxxx.", "xxxxxxx", ".xxxxx.", "..xxx..", "...x..." }
        };

        internal static Sprite Icon(string[] rows)
        {
            var t = new Texture2D(7, 7, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < 7; y++) for (int x = 0; x < 7; x++) t.SetPixel(x, 6 - y, rows[y][x] == 'x' ? Color.white : Color.clear);
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, 7, 7), new Vector2(.5f, .5f), 1);
        }

        static Color C(int rgb, float a = 1) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a);

        public void Create(StageWorld stage, SlimeScreens s, SlimeScenes t, SlimeOpening o, SlimeSelect sel = null, SlimeInput inp = null)
        {
            world = stage; screens = s; scenes = t; opening = o; select = sel; input = inp;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 8;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(384, 216);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            GameFrame.Fit(gameObject, new Vector2(384, 216)); // ゲーム画面の四角に合わせる(スマホでは上70%の中)
            // ゲーム画面(384x216の中央)に合わせる
            var area = new GameObject("area", typeof(RectTransform)).GetComponent<RectTransform>();
            area.SetParent(transform, false);
            area.sizeDelta = new Vector2(384, 216);
            root = area.gameObject;
            for (int i = 0; i < icons.Length; i++) icons[i] = Icon(Art[i]);
            world.Cast += (kind, x, y, tx, ty, dir) =>
            {
                int slot = kind == SpellKind.Wave ? 0 : kind == SpellKind.Fire || kind == SpellKind.Thunder || kind == SpellKind.Ice ? 1
                    : kind == SpellKind.Special || kind == SpellKind.Ultimate ? 2 : -1;
                if (slot >= 0) { using_ = slot; usingTime = 1.2f; }
            };
            world.Summoning += (arrive, x, foot) => { if (arrive) { using_ = 3; usingTime = 1.8f; } };

            hp = GoldBar(16, 3, 0xc0405a);
            Crest(9, 8, 0xd0304a);
            Label(18, 3, "HP", 0xfff0c0, 6);
            hpText = Label(108, 3, "", 0xe9e3cf);
            gauge = GoldBar(16, 15, 0x2f7fd0);
            Crest(9, 20, 0x3fa0ff);
            Label(18, 15, "技", 0xfff0c0, 6);
            gaugeText = Label(108, 15, "", 0xa6ecff);
            floating = Box(18, 27, 80, 2, C(0xa6ecff));

            Box(338, 6, 6, 6, C(0xe2ebf2));
            silver = Label(348, 4, "", 0xe2ebf2);
            Box(340, 18, 4, 6, C(0x3fb7ff));
            drops = Label(348, 16, "", 0xa6ecff);

            // 武器(HTML版 HUD の装備武器アイコン+Lv)。持っている分だけ、技の枠の下に並ぶ。
            world.ArmFired += id => armGlow[id] = .25f;
            for (int i = 0; i < Progress.Arms; i++)
            {
                float x = 5 + i * 19, y = 70;
                armFlash[i] = Box(x - 1, y - 1, 16, 16, C(0xfff0a0));
                Box(x, y, 14, 14, C(0x2a2010));
                Box(x + 1, y + 1, 12, 12, C(0x1b1626));
                armIcons[i] = Box(x + 1, y + 1, 12, 12, Color.white);
                var data = Resources.Load<TextAsset>("Icons/W0" + (i + 1));
                if (data != null)
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                    tex.LoadImage(data.bytes);
                    armIcons[i].sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 1);
                }
                armLevels[i] = Label(x + 9, y + 8, "", 0xffe070, 6);
            }

            string[] key = { "A", "S", "D", "F" }, name = { "波動", "属性", "必殺", "召喚" };
            for (int i = 0; i < 4; i++)
            {
                float x = 5 + i * 24, y = 40;
                Label(x, y - 8, key[i], 0xe6cf8f);
                glows[i] = Box(x - 2, y - 2, 25, 25, C(0xfff0a0));
                Frame(x, y, 21, 21);
                Spike(x + 10.5f, y, 4);
                marks[i] = Box(x + 7, y + 3, 7, 7, C(0xffffff));
                marks[i].sprite = icons[i == 0 ? 0 : i == 1 ? 1 : i == 2 ? 4 : 5];
                Label(x + 3, y + 11, name[i], 0xf2eadc, 7);
                var dim = Box(x + 3, y + 3, 15, 15, C(0x000000, .65f));
                slots[i] = new Slot { Dim = dim, Wait = Label(x + 6, y + 6, "", 0xffe070, 7) };
            }
            // コントローラーのとき、いま ZR で出る魔法を出しておく(−で えらびなおせる)
            padMagic = Label(5, 62, "", 0xffe070, 6);
        }

        Image Box(float x, float y, float w, float h, Color color)
        {
            var image = new GameObject("b", typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(root.transform, false);
            var r = image.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>金の額縁。外から 黒・明るい金・金・黒、角に飾り。</summary>
        void Frame(float x, float y, float w, float h)
        {
            Box(x, y, w, h, C(0x2a2010));
            Box(x + 1, y + 1, w - 2, h - 2, C(0xe6cf8f));
            Box(x + 2, y + 2, w - 3, h - 3, C(0x79643c));
            Box(x + 2, y + 2, w - 4, h - 4, C(0xb59a55));
            Box(x + 3, y + 3, w - 6, h - 6, C(0x1b1626));
            foreach (var cx in new[] { x - 1, x + w - 2 })
            foreach (var cy in new[] { y - 1, y + h - 2 })
                Box(cx, cy, 3, 3, C(0xe6cf8f));
        }

        /// <summary>45度に傾けた四角(ひし形)。中心の座標で置く。</summary>
        Image Diamond(float cx, float cy, float size, Color color)
        {
            var image = Box(cx, cy, size, size, color);
            image.rectTransform.pivot = new Vector2(.5f, .5f);
            image.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            return image;
        }

        /// <summary>ゴシックの尖塔飾り。</summary>
        void Spike(float cx, float y, float size)
        {
            Diamond(cx, y, size + 1, C(0x2a2010));
            Diamond(cx, y, size, C(0xe6cf8f));
            Box(cx - .5f, y - size, 1, size, C(0xe6cf8f));
        }

        /// <summary>左端の紋章。金の尖った台座に宝石。</summary>
        void Crest(float cx, float cy, int gem)
        {
            Diamond(cx, cy, 11, C(0x2a2010));
            Diamond(cx, cy, 10, C(0xe6cf8f));
            Diamond(cx, cy, 8, C(0x79643c));
            Diamond(cx, cy, 5, C(gem));
            Box(cx - 1.5f, cy - 2, 1, 1, C(0xffffff));
            Box(cx - .5f, cy - 9, 1, 3, C(0xe6cf8f));
            Box(cx - .5f, cy + 6, 1, 3, C(0xe6cf8f));
            Box(cx - 9, cy - .5f, 3, 1, C(0xe6cf8f));
        }

        Image GoldBar(float x, float y, int color)
        {
            Frame(x, y, 84, 10);
            // 上下の唐草と、右端の剣先
            Spike(x + 42, y, 3);
            Box(x + 30, y - 1, 24, 1, C(0xb59a55));
            Diamond(x + 85, y + 5, 7, C(0x2a2010));
            Diamond(x + 85, y + 5, 6, C(0xe6cf8f));
            Box(x + 88, y + 4.5f, 4, 1, C(0xe6cf8f));
            return Box(x + 3, y + 3, 78, 4, C(color));
        }

        Text Label(float x, float y, string value, int color, int size = 7)
        {
            var text = new GameObject("t", typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(root.transform, false);
            var r = text.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(60, 10);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.color = C(color);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        void LateUpdate()
        {
            if (world == null) return;
            bool show = scenes.Current == SlimeScenes.Mode.None && !opening.Playing && screens.Current == SlimeScreens.Page.None && !(select != null && select.Open);
            root.SetActive(show);
            if (!show) return;
            var p = world.Player;
            hp.rectTransform.sizeDelta = new Vector2(Mathf.Round(78f * p.Hp / SlimeMotor.MaxHp), 4);
            hpText.text = p.Hp + "/" + SlimeMotor.MaxHp;
            gauge.rectTransform.sizeDelta = new Vector2(Mathf.Round(78f * world.Gauge / StageWorld.GaugeMax), 4);
            gaugeText.text = world.Gauge >= StageWorld.GaugeMax ? "MAX" : world.Gauge + "/" + StageWorld.GaugeMax;
            floating.enabled = p.FloatGauge < SlimeMotor.FloatMax;
            floating.rectTransform.sizeDelta = new Vector2(Mathf.Round(80f * (float)(p.FloatGauge / SlimeMotor.FloatMax)), 2);
            if (input != null && padMagic != null)
            {
                bool pad = input.FirstPad != null;
                padMagic.enabled = pad;
                if (pad) padMagic.text = "ZR " + SlimeInput.MagicNames[input.MagicSlot] + "　ZL かえる　− えらぶ";
            }
            silver.text = world.Silver.ToString();
            int got = 0, all = 0;
            foreach (var item in world.Items)
                if (!item.Silver) { all++; if (item.Dead) got++; }
            drops.text = got + "/" + all;
            usingTime -= Time.unscaledDeltaTime;
            for (int i = 0; i < 4; i++)
            {
                bool on = using_ == i && usingTime > 0;
                glows[i].enabled = on;
                marks[i].color = on ? C(0xfff27a) : C(0xcfd8ee);
            }
            int aim = world.ElementAim;
            marks[1].sprite = icons[aim == 1 ? 2 : aim == 2 ? 3 : 1];
            if (!(using_ == 1 && usingTime > 0)) marks[1].color = C(aim == 1 ? 0xffe05a : aim == 2 ? 0x9fe8ff : 0xff9a40);
            Set(slots[0], world.WaveWait, true);
            Set(slots[1], world.ElementWait, true);
            Set(slots[2], world.SpecialWait, true);
            Set(slots[3], world.SummonWait, world.CanSummon);
            // 持っている武器だけを左から詰めて並べる
            int shown = 0;
            for (int i = 0; i < Progress.Arms; i++)
            {
                int lv = Progress.Arm(i);
                armGlow[i] -= Time.unscaledDeltaTime;
                bool on = lv > 0;
                armIcons[i].enabled = on;
                armLevels[i].enabled = on;
                armFlash[i].enabled = on && armGlow[i] > 0;
                if (!on) { Place(i, -100); continue; }
                Place(i, 5 + shown * 19);
                armLevels[i].text = lv.ToString();
                shown++;
            }
        }

        /// <summary>武器の枠を横に並べ直す(持っていないものは画面外へ)。</summary>
        void Place(int i, float x)
        {
            // 枠は Box(x-1)・Box(x)・Box(x+1)・アイコン の順に作ったので、アイコンの前後で動かす
            var icon = armIcons[i].rectTransform;
            float dx = x + 1 - icon.anchoredPosition.x;
            if (Mathf.Abs(dx) < .01f) return;
            int index = icon.GetSiblingIndex();
            for (int k = index - 3; k <= index; k++)
            {
                var r = (RectTransform)icon.parent.GetChild(k);
                r.anchoredPosition += new Vector2(dx, 0);
            }
            armLevels[i].rectTransform.anchoredPosition += new Vector2(dx, 0);
        }

        static void Set(Slot slot, int wait, bool learned)
        {
            slot.Dim.enabled = wait > 0 || !learned;
            // 長い待ち時間だけ秒を出す
            slot.Wait.text = !learned ? "？" : wait > 60 ? (wait / 60 + 1).ToString() : "";
        }
    }
}
