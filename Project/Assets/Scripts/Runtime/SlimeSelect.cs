using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SlimeVania
{
    /// <summary>
    /// SELECT(−) / I で開く「まほう・わざ」画面。HTML版のもちもの(MAGIC)に合わせ、
    /// まほうを えらんで そうびでき、どのボタンで出るかをコントローラーの絵で光らせて教える。
    /// 座標は384x216(左上が原点、下がy+)。
    /// </summary>
    public sealed class SlimeSelect : MonoBehaviour
    {
        sealed class Entry
        {
            public string Name, Pad, Key, Desc, Stats;
            public int Icon;
            public string[] Main, Sub;
        }

        sealed class PadPart
        {
            public Image Glow, Face;
            public Text Label, Caption;
            public bool Round;
        }

        const int Rows = 9;
        const int Gold = 0xffe070, Dark = 0x1b1626, Plain = 0xf2eadc;

        public bool Open { get; private set; }
        /// <summary>音を鳴らす(menu / ok / cancel)。</summary>
        public Action<string> Sfx;

        StageWorld world;
        SlimeInput input;
        GameObject root;
        readonly Sprite[] icons = new Sprite[6];
        Sprite circle;
        int tab, cursor, scroll;
        bool lastUp, lastDown, lastLeft, lastRight;
        float flash;
        bool touch;
        string action;
        int lastSlot;

        Image[] rowBar = new Image[Rows], rowIcon = new Image[Rows];
        Text[] rowCursor = new Text[Rows], rowName = new Text[Rows], rowMark = new Text[Rows];
        Text[] tabText = new Text[2];
        Image tabLine;
        Text detailName, detailDesc, detailStats, padLine, keyLine, noteLine, scrollUp, scrollDown;
        readonly Dictionary<string, PadPart> parts = new Dictionary<string, PadPart>();

        static Entry E(string name, int icon, string pad, string key, string[] main, string[] sub, string desc, string stats = "") =>
            new Entry { Name = name, Icon = icon, Pad = pad, Key = key, Main = main, Sub = sub, Desc = desc, Stats = stats };

        static readonly Entry[][] Pages =
        {
            new[]
            {
                E("波動", 0, "ZR", "A", new[] { "ZR" }, new[] { "ZL" }, "まっすぐ飛ぶ光の弾。\nいちばん早く、つづけて撃てる。", "いりょく 10　つぎまで 0.4秒"),
                E("炎", 1, "ZR", "S", new[] { "ZR" }, new[] { "ZL" }, "つらぬく炎。\n並んだ敵に まとめて当たる。", "いりょく 14　つぎまで 0.7秒"),
                E("雷", 2, "ZR", "↑ + S", new[] { "ZR" }, new[] { "ZL" }, "いちばん近い敵に、いなずまが落ちる。\nねらわなくても当たる。", "いりょく 16　つぎまで 0.9秒"),
                E("氷", 3, "ZR", "↓ + S", new[] { "ZR" }, new[] { "ZL" }, "前をこおらせる。\n当たった敵は 2秒 うごけない。", "いりょく 10　つぎまで 1.2秒")
            },
            new[]
            {
                E("必殺", 4, "L3 (左スティック押し込み)\nまたは ZR を長押し(ゲージ MAX)", "D", new[] { "L3", "ZR" }, new string[0], "前に大きな衝撃波。すぐ使える。\nゲージ MAX で長押し → 超必殺！", "いりょく 30 / 超必殺 60　つぎまで 2.5秒"),
                E("召喚", 5, "R3 (右スティック押し込み)", "F", new[] { "R3" }, new string[0], "乗っ取った騎士を呼んで、15秒 戦ってもらう。\n一度 乗っ取ると おぼえる。", ""),
                E("ぱくっ / のっとり", -1, "B", "Z", new[] { "B" }, new string[0], "舌をのばして すいこむ。連打で3だん。\n弱った敵に当てると 乗っ取れる。", ""),
                E("空中 下こうげき", -1, "↓ + B (空中で)", "↓ + Z", new[] { "DOWN", "B" }, new string[0], "そらで 下を押しながら ぱくっ。\n下の敵を ふみつける。", ""),
                E("体当たり", -1, "R", "→ →", new[] { "R" }, new string[0], "すばやく つっこむ。", ""),
                E("バックステップ", -1, "L", "V", new[] { "L" }, new string[0], "うしろへ とびのく。", ""),
                E("ぶんれつ / がったい", -1, "Y", "C", new[] { "Y" }, new string[0], "ふたつに わかれる。もういちど押すと がったい。", ""),
                E("ふわり", -1, "X (長押し)", "X", new[] { "X" }, new string[0], "からだを ひろげて、ゆっくり おりる。", ""),
                E("ジャンプ", -1, "A  または 十字↑", "↑ / Space", new[] { "A", "UP" }, new string[0], "ボタンを長く押すほど 高くとぶ。", ""),
                E("しゃがむ / しみこむ", -1, "十字↓ / スティック↓ (長押し)", "↓", new[] { "DOWN" }, new string[0], "しゃがむ。長押しで 地面に しみこむ。", ""),
                E("ポーズ", -1, "+ (プラス)", "P / Esc", new[] { "PLUS" }, new string[0], "ひとやすみ。操作や ようすを 見られる。", ""),
                E("まほう・わざ画面", -1, "− (マイナス)", "I", new[] { "MINUS" }, new string[0], "この画面。まほうを えらべる。", "")
            }
        };
        // スマホ(画面のスーパーファミコン風パッド)のとき: 名前 → (操作の文, 光らせるボタン, 補助のボタン)
        static readonly Dictionary<string, (string pad, string[] main, string[] sub)> Touch = new Dictionary<string, (string, string[], string[])>
        {
            { "必殺", ("R を長押し(ゲージ MAX)\nまたは この画面で A", new[] { "R" }, new[] { "MINUS" }) },
            { "召喚", ("SELECT でこの画面 → A", new[] { "MINUS" }, new string[0]) },
            { "ぱくっ / のっとり", ("B", new[] { "B" }, new string[0]) },
            { "空中 下こうげき", ("十字↓ + B (空中で)", new[] { "DOWN", "B" }, new string[0]) },
            { "体当たり", ("十字 → → (同じ向きをすばやく2回)", new[] { "RIGHT", "LEFT" }, new string[0]) },
            { "バックステップ", ("スマホでは ありません", new string[0], new string[0]) },
            { "ぶんれつ / がったい", ("Y", new[] { "Y" }, new string[0]) },
            { "ふわり", ("X (長押し)", new[] { "X" }, new string[0]) },
            { "ジャンプ", ("A  または 十字↑", new[] { "A", "UP" }, new string[0]) },
            { "しゃがむ / しみこむ", ("十字↓ (長押し)", new[] { "DOWN" }, new string[0]) },
            { "ポーズ", ("START", new[] { "PLUS" }, new string[0]) },
            { "まほう・わざ画面", ("SELECT", new[] { "MINUS" }, new string[0]) },
        };
        static readonly string[] TouchOnly = { "ZL", "ZR", "L3", "R3" };
        static readonly string[] TabNames = { "まほう", "わざ" };

        static Color C(int rgb, float a = 1) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a);

        public void Create(StageWorld stage, SlimeInput source)
        {
            world = stage; input = source;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(384, 216);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            GameFrame.Fit(gameObject, new Vector2(384, 216)); // スマホでは、ゲーム画面の四角の中に収める
            var area = new GameObject("area", typeof(RectTransform)).GetComponent<RectTransform>();
            area.SetParent(transform, false);
            area.sizeDelta = new Vector2(384, 216);
            root = area.gameObject;
            for (int i = 0; i < icons.Length; i++) icons[i] = HtmlHud.Icon(HtmlHud.Art[i]);
            circle = MakeCircle();
            Build();
            root.SetActive(false);
        }

        static Sprite MakeCircle()
        {
            const int n = 16;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - (n - 1) / 2f, dy = y - (n - 1) / 2f;
                    t.SetPixel(x, y, dx * dx + dy * dy <= 7.6f * 7.6f ? Color.white : Color.clear);
                }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 1);
        }

        // ---------- 部品 ----------
        Image Box(float x, float y, float w, float h, Color color, Sprite sprite = null)
        {
            var image = new GameObject("b", typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(root.transform, false);
            var r = image.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        Text Label(float x, float y, string value, int color, int size = 7, float w = 120, float h = 10, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            var text = new GameObject("t", typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(root.transform, false);
            var r = text.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.color = C(color);
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        void Frame(float x, float y, float w, float h)
        {
            Box(x, y, w, h, C(0x2a2010));
            Box(x + 1, y + 1, w - 2, h - 2, C(0xe6cf8f));
            Box(x + 2, y + 2, w - 3, h - 3, C(0x79643c));
            Box(x + 2, y + 2, w - 4, h - 4, C(0xb59a55));
            Box(x + 3, y + 3, w - 6, h - 6, C(Dark));
            foreach (var cx in new[] { x - 1, x + w - 2 })
                foreach (var cy in new[] { y - 1, y + h - 2 })
                    Box(cx, cy, 3, 3, C(0xe6cf8f));
        }

        void Build()
        {
            Box(0, 0, 384, 216, C(0x000000, .86f));
            Frame(5, 5, 374, 206);
            Label(14, 11, "もちもの　まほう・わざ", 0xe6cf8f, 9, 200, 12);
            Label(240, 12, "SELECT(−)でとじる", 0xa89a74, 6, 130, 8, TextAnchor.UpperRight);
            for (int i = 0; i < 2; i++) tabText[i] = Label(16 + i * 62, 26, TabNames[i], Plain, 8, 56, 10);
            tabLine = Box(14, 37, 54, 1, C(Gold));
            Box(12, 38, 168, 1, C(0x79643c));
            for (int i = 0; i < Rows; i++)
            {
                float y = 41 + i * 13;
                rowBar[i] = Box(13, y, 166, 12, C(0x3a2a0a));
                rowCursor[i] = Label(16, y + 2, "▶", Gold, 7, 10, 10);
                rowIcon[i] = Box(27, y + 2.5f, 7, 7, Color.white);
                rowName[i] = Label(38, y + 2, "", Plain, 7, 100, 10);
                rowMark[i] = Label(176 - 74, y + 2, "", Gold, 6, 72, 10, TextAnchor.UpperRight);
            }
            scrollUp = Label(160, 38, "▲", 0xa89a74, 6, 10, 8);
            scrollDown = Label(160, 41 + Rows * 13 - 1, "▼", 0xa89a74, 6, 10, 8);
            Box(184, 26, 1, 168, C(0x79643c));

            detailName = Label(192, 28, "", Gold, 9, 180, 12);
            detailDesc = Label(192, 43, "", Plain, 7, 180, 28);
            detailStats = Label(192, 71, "", 0xa6ecff, 6, 180, 8);
            BuildPad(196, 90);
            padLine = Label(192, 172, "", Gold, 7, 184, 20);
            keyLine = Label(192, 190, "", 0xcfd8ee, 6, 184, 8);
            noteLine = Label(14, 199, "", 0xa89a74, 6, 360, 8);
        }

        // ---------- コントローラーの絵(Nintendo配置) ----------
        void Part(string id, bool round, float x, float y, float w, float h, string text, int textSize = 5)
        {
            var p = new PadPart { Round = round };
            p.Glow = Box(x - 2, y - 2, w + 4, h + 4, C(Gold, .5f), round ? circle : null);
            p.Face = Box(x, y, w, h, C(0x59607a), round ? circle : null);
            p.Label = Label(x, y + (h - 6) / 2f, text, Plain, textSize, w, 8, TextAnchor.UpperCenter);
            parts[id] = p;
        }

        void Caption(string id, float x, float y, string text, TextAnchor anchor = TextAnchor.UpperLeft, float w = 30)
        {
            parts[id].Caption = Label(x, y, text, 0x8a90a8, 5, w, 7, anchor);
        }

        void BuildPad(float ox, float oy)
        {
            // 本体
            var body = C(0x2b2f45);
            Box(ox + 14, oy + 16, 142, 48, body);
            Box(ox + 8, oy + 24, 8, 40, body);
            Box(ox + 154, oy + 24, 8, 40, body);
            Box(ox + 10, oy + 44, 36, 36, body);
            Box(ox + 124, oy + 44, 36, 36, body);
            Box(ox + 14, oy + 16, 142, 1, C(0x59607a));
            // 肩のボタン
            Part("ZL", false, ox + 20, oy + 0, 40, 7, "ZL きりかえ");
            Part("L", false, ox + 20, oy + 9, 40, 7, "L バック");
            Part("ZR", false, ox + 110, oy + 0, 40, 7, "ZR まほう");
            Part("R", false, ox + 110, oy + 9, 40, 7, "R たいあたり");
            // − / +
            Part("MINUS", false, ox + 70, oy + 27, 10, 4, "");
            Part("PLUS", false, ox + 92, oy + 27, 10, 4, "");
            Caption("MINUS", ox + 62, oy + 19, "えらぶ", TextAnchor.UpperCenter, 26);
            Caption("PLUS", ox + 84, oy + 19, "ポーズ", TextAnchor.UpperCenter, 26);
            // 左スティック(L3)と十字キー
            Part("L3", true, ox + 32, oy + 26, 16, 16, "L3");
            Caption("L3", ox + 18, oy + 44, "いどう・L3 必殺", TextAnchor.UpperCenter, 44);
            Part("UP", false, ox + 60, oy + 46, 4, 5, "");
            Part("DOWN", false, ox + 60, oy + 55, 4, 5, "");
            Part("LEFT", false, ox + 55, oy + 51, 5, 4, "");
            Part("RIGHT", false, ox + 64, oy + 51, 5, 4, "");
            Box(ox + 60, oy + 51, 4, 4, C(0x59607a));
            // 右スティック(R3)
            Part("R3", true, ox + 102, oy + 46, 16, 16, "R3");
            Caption("R3", ox + 90, oy + 64, "R3 召喚", TextAnchor.UpperCenter, 40);
            // ABXY(Nintendo配置: Aが右、Bが下、Xが上、Yが左)
            Part("X", true, ox + 130, oy + 20, 9, 9, "X");
            Part("B", true, ox + 130, oy + 40, 9, 9, "B");
            Part("Y", true, ox + 120, oy + 30, 9, 9, "Y");
            Part("A", true, ox + 140, oy + 30, 9, 9, "A");
            Caption("X", ox + 141, oy + 20, "ふわり");
            Caption("Y", ox + 91, oy + 33, "ぶんれつ", TextAnchor.UpperRight, 28);
            Caption("A", ox + 150, oy + 32, "ジャンプ", TextAnchor.UpperLeft, 24);
            Caption("B", ox + 141, oy + 42, "ぱくっ");
        }

        // ---------- 状態 ----------
        Entry[] Page => Pages[tab];

        public void Show()
        {
            Open = true;
            tab = 0;
            touch = TouchScheme();
            cursor = lastSlot = input.MagicSlot;
            scroll = 0;
            lastUp = lastDown = lastLeft = lastRight = true; // 開く瞬間のボタンは動かしたことにしない
            root.SetActive(true);
            Refresh();
        }

        bool TouchScheme() => input.FirstPad == null && ScreenLayout.PadShown;

        /// <summary>閉じたあとにゲーム側でしてほしいこと("special" / "summon")。一度読むと消える。</summary>
        public string TakeAction() { var a = action; action = null; return a; }

        public void Close()
        {
            Open = false;
            root.SetActive(false);
        }

        void SwitchTab(int step)
        {
            tab = (tab + step + Pages.Length) % Pages.Length;
            cursor = tab == 0 ? input.MagicSlot : 0;
            scroll = 0;
            Sfx?.Invoke("menu");
        }

        /// <summary>開いている間、毎フレーム呼ぶ。</summary>
        public void Tick(in SlimeButtons b, bool pause, bool select)
        {
            if (pause || select || b.AttackHit) { Close(); Sfx?.Invoke("cancel"); return; }
            flash += Time.unscaledDeltaTime;
            int count = Page.Length;
            if (b.Down && !lastDown) { cursor = (cursor + 1) % count; Sfx?.Invoke("menu"); }
            if (b.Up && !lastUp) { cursor = (cursor - 1 + count) % count; Sfx?.Invoke("menu"); }
            if (b.Right && !lastRight) SwitchTab(1);
            else if (b.Left && !lastLeft) SwitchTab(-1);
            if (b.DashHit) SwitchTab(1);
            else if (b.BackHit) SwitchTab(-1);
            lastUp = b.Up; lastDown = b.Down; lastLeft = b.Left; lastRight = b.Right;
            // 十字↑はジャンプでもあるので、決定は ↑を押していないAだけ
            if (b.JumpHit && !b.Up)
            {
                if (tab == 0)
                {
                    input.SelectMagic(cursor);
                    lastSlot = input.MagicSlot;
                    Sfx?.Invoke("ok");
                }
                else
                {
                    var now = Page[Mathf.Clamp(cursor, 0, Page.Length - 1)];
                    if (now.Name == "必殺" || now.Name == "召喚")
                    {
                        action = now.Name == "必殺" ? "special" : "summon";
                        Close();
                        Sfx?.Invoke("ok");
                        return;
                    }
                    Sfx?.Invoke("menu");
                }
            }
            // ZL(まほうきりかえ)は、この画面でも効く。そうび中の印が動く。
            if (input.MagicSlot != lastSlot) { lastSlot = input.MagicSlot; if (tab == 0) cursor = lastSlot; }
            count = Page.Length;
            if (cursor < scroll) scroll = cursor;
            if (cursor >= scroll + Rows) scroll = cursor - Rows + 1;
            Refresh();
        }

        void Refresh()
        {
            touch = TouchScheme();
            var page = Page;
            for (int i = 0; i < 2; i++) tabText[i].color = C(i == tab ? Gold : 0x8a90a8);
            tabLine.rectTransform.anchoredPosition = new Vector2(14 + tab * 62, -37);
            for (int i = 0; i < Rows; i++)
            {
                int index = scroll + i;
                bool on = index < page.Length;
                rowBar[i].enabled = rowCursor[i].enabled = rowIcon[i].enabled = rowName[i].enabled = rowMark[i].enabled = on;
                if (!on) continue;
                var e = page[index];
                bool sel = index == cursor;
                bool equipped = tab == 0 && index == input.MagicSlot;
                rowBar[i].color = sel ? C(0x5a4210) : C(0x241a30);
                rowCursor[i].enabled = sel;
                rowIcon[i].enabled = e.Icon >= 0;
                if (e.Icon >= 0) { rowIcon[i].sprite = icons[e.Icon]; rowIcon[i].color = C(sel ? Gold : 0xcfd8ee); }
                rowName[i].text = e.Name;
                rowName[i].color = C(sel ? Gold : Plain);
                rowName[i].rectTransform.anchoredPosition = new Vector2(e.Icon >= 0 ? 38 : 28, rowName[i].rectTransform.anchoredPosition.y);
                if (tab == 0)
                {
                    rowMark[i].text = equipped ? (touch ? "Rで出る ◀そうび中" : "ZRで出る ◀そうび中") : "A でそうび";
                    rowMark[i].color = C(equipped ? Gold : 0x8a90a8);
                }
                else
                {
                    rowMark[i].text = e.Name == "必殺" || e.Name == "召喚" ? "A でつかう" : touch ? ShortTouch(e) : ShortPad(e);
                    rowMark[i].color = C(sel ? Gold : 0xcfd8ee);
                }
            }
            scrollUp.enabled = scroll > 0;
            scrollDown.enabled = scroll + Rows < page.Length;

            var cur = page[Mathf.Clamp(cursor, 0, page.Length - 1)];
            detailName.text = cur.Name;
            detailDesc.text = cur.Desc;
            detailStats.text = cur.Stats + Extra(cur);
            bool eq = tab == 0 && cursor == input.MagicSlot;
            string fire = touch ? "R" : "ZR", swap = touch ? "L" : "ZL";
            string[] mainIds = cur.Main, subIds = cur.Sub;
            string padText = cur.Pad;
            if (touch)
            {
                if (tab == 0) { mainIds = new[] { "R" }; subIds = new[] { "L" }; }
                else if (Touch.TryGetValue(cur.Name, out var t)) { padText = t.pad; mainIds = t.main; subIds = t.sub; }
            }
            padLine.text = tab == 0
                ? (eq ? "いま " + fire + " で出るのは これ！\n(" + swap + " で つぎの まほうに かわる)" : "A で そうび。そうびすると " + fire + " で出る。\n(" + swap + " で じゅんばんに かえられる)")
                : (touch ? "がめんボタン　" : "パッド　") + padText;
            keyLine.text = touch ? "" : "キーボード　" + cur.Key;
            string pages = touch ? "← →" : "← → / L R";
            noteLine.text = tab == 0
                ? "↑↓ えらぶ　A そうび　" + pages + " ページ　B / " + (touch ? "SELECT" : "−") + " もどる"
                : "↑↓ えらぶ　" + pages + " ページ　B もどる　光っているボタンが これ(必殺・召喚は A で すぐ)";
            // コントローラーの絵
            foreach (var kv in parts)
            {
                var p = kv.Value;
                bool only = Array.IndexOf(TouchOnly, kv.Key) >= 0; // ZL ZR L3 R3 は、スマホのパッドには無い
                bool hide = touch && only;
                bool main = Array.IndexOf(mainIds, kv.Key) >= 0;
                bool sub = !main && Array.IndexOf(subIds, kv.Key) >= 0;
                p.Face.enabled = p.Label.enabled = !hide;
                if (p.Caption != null) p.Caption.enabled = !hide;
                if (kv.Key == "L") p.Label.text = touch ? "L かえる" : "L バック";
                if (kv.Key == "R") p.Label.text = touch ? "R まほう" : "R たいあたり";
                float pulse = .5f + .5f * Mathf.Sin(flash * 7f);
                p.Glow.enabled = (main || sub) && !hide;
                p.Glow.color = main ? C(Gold, .35f + .45f * pulse) : C(0x9fe8ff, .35f);
                p.Face.color = main ? C(Gold) : sub ? C(0x9fe8ff) : C(0x59607a);
                p.Label.color = main || sub ? C(Dark) : C(Plain);
                if (p.Caption != null) p.Caption.color = C(main ? Gold : sub ? 0x9fe8ff : 0x8a90a8);
            }
        }

        string Extra(Entry e)
        {
            if (tab == 0) return "";
            if (e.Name == "必殺") return "\nゲージ " + world.Gauge + " / " + StageWorld.GaugeMax + (world.Gauge >= StageWorld.GaugeMax ? "(超必殺OK)" : "");
            if (e.Name == "召喚")
                return "\n" + (!world.CanSummon ? "まだ つかえない(騎士を乗っ取ると おぼえる)" : world.Summoned != null ? "召喚中" : world.SummonWait > 0 ? "あと " + (world.SummonWait / 60 + 1) + " 秒" : "つかえる");
            return "";
        }

        static string ShortTouch(Entry e)
        {
            switch (e.Name)
            {
                case "空中 下こうげき": return "↓ + B";
                case "体当たり": return "→ →";
                case "バックステップ": return "なし";
                case "ジャンプ": return "A / ↑";
                case "しゃがむ / しみこむ": return "↓";
                case "ポーズ": return "START";
                case "まほう・わざ画面": return "SELECT";
                default: return e.Main.Length > 0 ? e.Main[0] : "";
            }
        }

        static string ShortPad(Entry e)
        {
            switch (e.Name)
            {
                case "必殺": return "L3 / ZR長押し";
                case "空中 下こうげき": return "↓ + B";
                case "ジャンプ": return "A";
                case "しゃがむ / しみこむ": return "↓";
                case "ポーズ": return "+";
                case "まほう・わざ画面": return "−";
                case "召喚": return "R3";
                default: return e.Main.Length > 0 ? e.Main[0] : "";
            }
        }
    }
}
