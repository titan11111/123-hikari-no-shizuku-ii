using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SlimeVania
{
    /// <summary>
    /// スマホ(iOS)用の画面コントロールパネル。画面の下30%に、スーパーファミコンのパッドと同じ12個のボタンを置く:
    ///   左に十字キー / 右にひし形の A B X Y / 上の左右に L R / 中央に SELECT START。
    ///   A=とぶ B=のっとり(ぱくっ) X=ふわり Y=ぶんれつ L=まほうをかえる R=まほう(長押しで必殺)
    ///   SELECT=まほう・わざをえらぶ画面 START=ポーズ。十字キーを同じ向きにすばやく2回で体当たり。
    /// 大きさと置き場所は、パネルの幅と高さから計算する(縦持ちでも横持ちでも同じ並び)。指(複数)とマウスで押せる。
    /// </summary>
    public sealed class SlimeTouchPad : MonoBehaviour
    {
        public enum Button { Left, Right, Up, Down, Jump, Attack, Float, Split, Pause, Magic, Switch, Select }

        enum Role { Dpad, A, B, X, Y, L, R, Select, Start }

        sealed class Part
        {
            public Button[] Ids; public Role Role; public bool Round = true;
            public string Letter, Func;
            public Image Face, Shine; public Text Label; public bool Down;
        }

        readonly List<Part> parts = new List<Part>();
        readonly Dictionary<Button, bool> now = new Dictionary<Button, bool>(), was = new Dictionary<Button, bool>();
        readonly List<Vector2> points = new List<Vector2>();
        Canvas canvas;
        Image plate, edge;
        Part dpad, magicPart;
        float labelUnit = -1;

        /// <summary>検証用: 次のPollだけ、この画面座標を指で押したことにする。</summary>
        public readonly List<Vector2> TestPoints = new List<Vector2>();

        /// <summary>検証用: そのボタンの中心(画面のピクセル)。</summary>
        public Vector2 CenterOf(Button b)
        {
            foreach (var p in parts)
                if (System.Array.IndexOf(p.Ids, b) >= 0)
                {
                    var r = Place(p, out _);
                    if (p != dpad) return r.center;
                    float k = r.width * .35f;
                    return r.center + (b == Button.Left ? new Vector2(-k, 0) : b == Button.Right ? new Vector2(k, 0) : b == Button.Up ? new Vector2(0, k) : new Vector2(0, -k));
                }
            return Vector2.zero;
        }

        /// <summary>検証用: すべてのボタンの四角(画面のピクセル、左下が原点)。名前→四角。</summary>
        public Dictionary<string, Rect> Layout()
        {
            var d = new Dictionary<string, Rect>();
            foreach (var p in parts) d[p.Role.ToString()] = Place(p, out _);
            return d;
        }

        public bool Held(Button b) => now.TryGetValue(b, out var v) && v;
        public bool Hit(Button b) => Held(b) && !(was.TryGetValue(b, out var w) && w);

        static Sprite Load(string name)
        {
            var data = Resources.Load<TextAsset>("Pad/" + name);
            if (data == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            t.LoadImage(data.bytes);
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100);
        }

        static Sprite circle;
        static Sprite Circle()
        {
            if (circle != null) return circle;
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                t.SetPixel(x, y, new Color(1, 1, 1, d < .92f ? 1 : d < 1 ? (1 - d) / .08f : 0));
            }
            t.Apply();
            return circle = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100);
        }

        public void Create()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1;

            plate = NewImage("plate", null, new Color(.06f, .05f, .10f, 1));
            edge = NewImage("edge", null, new Color(.78f, .65f, .35f, 1));
            var red = Load("button_red"); var blue = Load("button_blue"); var green = Load("button_green"); var gold = Load("button_gold");
            var shoulder = Load("shoulder"); var pill = Load("pill");
            dpad = Add(new[] { Button.Left, Button.Right, Button.Up, Button.Down }, Role.Dpad, Load("dpad"), "", "", new Color(.55f, .55f, .62f), false);
            Add(new[] { Button.Jump }, Role.A, red, "A", "とぶ", new Color(.75f, .12f, .2f));
            Add(new[] { Button.Attack }, Role.B, gold, "B", "のっとり", new Color(.85f, .62f, .15f));
            Add(new[] { Button.Float }, Role.X, blue, "X", "ふわり", new Color(.15f, .35f, .85f));
            Add(new[] { Button.Split }, Role.Y, green, "Y", "ぶんれつ", new Color(.12f, .6f, .35f));
            Add(new[] { Button.Switch }, Role.L, shoulder, "L", "かえる", new Color(.3f, .3f, .38f), false);
            magicPart = Add(new[] { Button.Magic }, Role.R, shoulder, "R", "まほう", new Color(.3f, .3f, .38f), false);
            Add(new[] { Button.Select }, Role.Select, pill, "SELECT", "えらぶ", new Color(.3f, .3f, .38f), false);
            Add(new[] { Button.Pause }, Role.Start, pill, "START", "ポーズ", new Color(.3f, .3f, .38f), false);
            // 文字は、ボタンの絵がすべて並んだあとに重ねる(隣のボタンに隠れないように)
            foreach (var p in parts) p.Label.transform.SetAsLastSibling();
        }

        Image NewImage(string name, Sprite sprite, Color fallback)
        {
            var img = new GameObject(name, typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(transform, false);
            img.sprite = sprite;
            img.color = sprite != null ? Color.white : fallback;
            img.raycastTarget = false;
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = Vector2.zero;
            return img;
        }

        Part Add(Button[] ids, Role role, Sprite sprite, string letter, string func, Color fallback, bool round = true)
        {
            var p = new Part { Ids = ids, Role = role, Round = round, Letter = letter, Func = func };
            p.Face = NewImage(role.ToString(), sprite ?? (round ? Circle() : null), fallback);
            p.Face.color = sprite != null ? Color.white : fallback;
            p.Shine = NewImage("shine", Circle(), new Color(1, 1, 1, 0));
            p.Shine.color = new Color(.7f, .85f, 1f, 0);
            p.Label = new GameObject("label", typeof(Text)).GetComponent<Text>();
            p.Label.transform.SetParent(transform, false);
            p.Label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            p.Label.alignment = TextAnchor.MiddleCenter;
            p.Label.horizontalOverflow = HorizontalWrapMode.Overflow;
            p.Label.verticalOverflow = VerticalWrapMode.Overflow;
            p.Label.supportRichText = true;
            p.Label.color = new Color(.95f, .93f, 1f, .95f);
            p.Label.raycastTarget = false;
            var outline = p.Label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, .9f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            var lr = p.Label.rectTransform;
            lr.anchorMin = lr.anchorMax = Vector2.zero;
            parts.Add(p);
            return p;
        }

        /// <summary>Rボタンに、いまの魔法の名前を出す。ゲージ満タンは金色の「長押し必殺」。</summary>
        public void SetMagic(string name, bool full)
        {
            string func = full ? "長押し必殺" : "まほう " + name;
            if (magicPart.Func == func) return;
            magicPart.Func = func;
            magicPart.Label.color = full ? new Color(1f, .85f, .35f) : new Color(.95f, .93f, 1f, .95f);
            labelUnit = -1;
        }

        /// <summary>パネルの大きさの基準。高さか、幅の42%の小さいほう(横長でも縦長でも収まる)。</summary>
        static float Unit(Rect a) => Mathf.Min(a.height * .96f, a.width * .42f);

        // 画面のピクセル(左下が原点)に置く。内容の高さは u。
        //   十字キーとABXYは同じ大きさで左右に、L R は上の隅に、SELECT START は十字キーとABXYのあいだの下寄り。
        Rect Place(Part p, out float u)
        {
            var a = ScreenLayout.PadBottom;
            u = Unit(a);
            float m = u * .06f, oy = a.y + (a.height - u) / 2f;
            float mid = oy + .38f * u;
            float leftX = a.x + m + .40f * u, rightX = a.xMax - m - .40f * u;
            float s = .23f * u, b = .32f * u;
            Vector2 c, size;
            switch (p.Role)
            {
                case Role.Dpad: c = new Vector2(leftX, mid); size = new Vector2(.70f * u, .70f * u); break;
                case Role.Y: c = new Vector2(rightX - s, mid); size = new Vector2(b, b); break;
                case Role.A: c = new Vector2(rightX + s, mid); size = new Vector2(b, b); break;
                case Role.X: c = new Vector2(rightX, mid + s); size = new Vector2(b, b); break;
                case Role.B: c = new Vector2(rightX, mid - s); size = new Vector2(b, b); break;
                case Role.L: c = new Vector2(a.x + m + .45f * u, oy + .89f * u); size = new Vector2(.9f * u, .22f * u); break;
                case Role.R: c = new Vector2(a.xMax - m - .45f * u, oy + .89f * u); size = new Vector2(.9f * u, .22f * u); break;
                default:
                    {
                        float zone = a.width - 2 * m - 1.52f * u;
                        float pw = Mathf.Clamp(Mathf.Min(.5f * u, (zone - 10) / 2), 24, .5f * u);
                        float off = pw / 2 + .04f * u;
                        c = new Vector2(a.center.x + (p.Role == Role.Select ? -off : off), oy + .25f * u);
                        size = new Vector2(pw, .2f * u);
                        break;
                    }
            }
            return new Rect(c - size / 2, size);
        }

        static void Put(Graphic g, Rect r)
        {
            g.rectTransform.anchoredPosition = r.center;
            g.rectTransform.sizeDelta = r.size;
        }

        /// <summary>文字の大きさと中身。ボタンの大きさが変わったときだけ作り直す。</summary>
        void Relabel(float u)
        {
            foreach (var p in parts)
            {
                if (p == dpad) { p.Label.text = ""; continue; }
                int big = Mathf.Max(11, Mathf.RoundToInt(.13f * u)), small = Mathf.Max(8, Mathf.RoundToInt(.078f * u));
                if (p.Role == Role.L || p.Role == Role.R)
                {
                    p.Label.fontSize = Mathf.Max(9, Mathf.RoundToInt(.105f * u));
                    p.Label.text = p.Letter + "  " + p.Func;
                }
                else if (p.Role == Role.Select || p.Role == Role.Start)
                {
                    p.Label.fontSize = small;
                    p.Label.text = p.Letter + "\n" + p.Func;
                }
                else
                {
                    p.Label.fontSize = small;
                    p.Label.text = "<size=" + big + ">" + p.Letter + "</size>\n" + p.Func;
                }
            }
        }

        /// <summary>描画フレームごとに、入力を読む前に呼ぶ。</summary>
        public void Poll()
        {
            bool shown = ScreenLayout.PadShown;
            canvas.enabled = shown;
            foreach (var k in now.Keys) was[k] = now[k];
            foreach (Button b in System.Enum.GetValues(typeof(Button))) { if (!was.ContainsKey(b)) was[b] = false; now[b] = false; }
            if (!shown) return;

            points.Clear();
            var touch = Touchscreen.current;
            if (touch != null)
                foreach (var t in touch.touches)
                    if (t.press.isPressed) points.Add(t.position.ReadValue());
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.isPressed) points.Add(mouse.position.ReadValue());
            points.AddRange(TestPoints);
            TestPoints.Clear();

            var area = ScreenLayout.PadBottom;
            Put(plate, area);
            Put(edge, new Rect(area.x, area.yMax - 2, area.width, 2));
            float unit = Unit(area);
            if (Mathf.Abs(unit - labelUnit) > .5f) { labelUnit = unit; Relabel(unit); }
            foreach (var p in parts)
            {
                var r = Place(p, out float u);
                p.Down = false;
                foreach (var pt in points)
                {
                    if (p == dpad)
                    {
                        // 十字キー: 中心からの向きで上下左右(ななめも)。上のL Rに触れない大きさにとどめる。
                        var d = pt - r.center;
                        float reach = r.width * .5f, dead = r.width * .1f;
                        if (d.magnitude > reach) continue;
                        if (d.x < -dead) now[Button.Left] = true;
                        if (d.x > dead) now[Button.Right] = true;
                        if (d.y > dead) now[Button.Up] = true;
                        if (d.y < -dead) now[Button.Down] = true;
                        p.Down = d.magnitude > dead;
                        continue;
                    }
                    var grow = new Rect(r.x - r.width * .08f, r.y - r.height * .08f, r.width * 1.16f, r.height * 1.16f);
                    bool inside = p.Round ? Vector2.Distance(pt, r.center) < r.width * .6f : grow.Contains(pt);
                    if (!inside) continue;
                    p.Down = true;
                    foreach (var id in p.Ids) now[id] = true;
                }
                var face = p.Down && p != dpad ? new Rect(r.center - r.size * .46f, r.size * .92f) : r;
                Put(p.Face, face);
                p.Face.color = p.Face.sprite != null && p.Face.sprite != circle ? (p.Down ? new Color(.82f, .82f, .9f, 1) : Color.white) : p.Face.color;
                Put(p.Shine, new Rect(r.center - r.size * .7f, r.size * 1.4f));
                p.Shine.color = new Color(.6f, .85f, 1f, p.Down ? .35f : 0);
                Put(p.Label, new Rect(r.center - new Vector2(r.width, r.height) / 2, r.size));
            }
        }
    }
}
