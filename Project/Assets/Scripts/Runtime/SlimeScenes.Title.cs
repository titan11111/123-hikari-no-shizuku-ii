using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SlimeVania
{
    // タイトルのパンク×ゴスロリ飾り。最初は「PRESS START」だけ、押すとメニュー。ごちゃつかせない。
    public sealed partial class SlimeScenes
    {
        /// <summary>START を押してメニューを開いたら true。</summary>
        public bool Opened { get; private set; }

        static readonly Color Pink = new Color32(0xff, 0x3d, 0x8a, 255), Wine = new Color32(0x5a, 0x06, 0x24, 255),
            Ink = new Color32(0x0c, 0x06, 0x10, 255), Lace = new Color32(0xf3, 0xe6, 0xee, 255),
            Silver = new Color32(0xc8, 0xd2, 0xf0, 255), Night = new Color32(0x06, 0x08, 0x18, 255);

        readonly List<Graphic> always = new List<Graphic>(), waiting = new List<Graphic>(), opened = new List<Graphic>();
        Text startText;

        public void Open() => Opened = true;

        void BuildTitleDecor()
        {
            // 上下のレース飾り(半円の連なりに小さな穴)
            var lace = MakeSprite(16, 10, (x, y) =>
            {
                float dx = x - 7.5f, dy = y - 1.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                if (y < 2) return Color.white;
                return d < 8 && !(Mathf.Abs(d - 4.5f) < 1 && (x & 3) < 2) ? Color.white : Color.clear;
            });
            foreach (int side in new[] { 1, -1 })
            {
                always.Add(Part(new Vector2(0, side * 214), new Vector2(1200, 10), Ink));
                for (int i = -16; i <= 16; i++)
                {
                    var piece = Part(new Vector2(i * 32, side * 199), new Vector2(32, 20), Ink);
                    piece.sprite = lace;
                    piece.rectTransform.localScale = new Vector3(1, side, 1);
                    always.Add(piece);
                }
                always.Add(Part(new Vector2(0, side * 208), new Vector2(1200, 2), Pink));
            }
            // 題字の下のリボン
            always.Add(Part(new Vector2(0, 46), new Vector2(430, 2), Pink));
            Bow(always, new Vector2(0, 46), 1.4f);
            foreach (float x in new[] { -222f, 222f }) always.Add(Diamond(new Vector2(x, 46), 9, Lace));

            // START の札
            waiting.Add(Part(new Vector2(0, -86), new Vector2(268, 52), Pink));
            waiting.Add(Part(new Vector2(0, -86), new Vector2(262, 46), Ink));
            waiting.Add(Part(new Vector2(0, -86), new Vector2(252, 36), Wine));
            foreach (float x in new[] { -134f, 134f }) { waiting.Add(Diamond(new Vector2(x, -86), 18, Ink)); waiting.Add(Diamond(new Vector2(x, -86), 11, Pink)); }
            Bow(waiting, new Vector2(0, -60), 1f);
            startText = Label(151, 24, Lace);
            startText.text = "♰ PRESS START ♰";
            waiting.Add(startText);

            // メニューの札(文字より後ろに置く)
            int behind = menuFrame.transform.GetSiblingIndex();
            var plate = new[]
            {
                // タイトルの「PRESS START」の札と同じ、銀の二重枠と夜の紺
                Part(new Vector2(0, -66), new Vector2(312, 124), new Color(.35f, .55f, 1f, .25f)), Part(new Vector2(0, -66), new Vector2(306, 118), Silver),
                Part(new Vector2(0, -66), new Vector2(302, 114), Night), Part(new Vector2(0, -66), new Vector2(294, 106), Silver),
                Part(new Vector2(0, -66), new Vector2(292, 104), new Color32(0x0b, 0x10, 0x2a, 245))
            };
            foreach (var p in plate) { p.transform.SetSiblingIndex(behind++); opened.Add(p); }
            foreach (float y in new[] { -3f, -129f })
            {
                opened.Add(Diamond(new Vector2(0, y), 16, Silver));
                opened.Add(Diamond(new Vector2(0, y), 8, new Color(.55f, .8f, 1f)));
            }
            foreach (float x in new[] { -150f, 150f })
            foreach (float y in new[] { -122f, -10f }) opened.Add(Diamond(new Vector2(x, y), 10, Silver));
        }

        Image Part(Vector2 at, Vector2 size, Color color) => MakeImage(at, size, color);

        Image Diamond(Vector2 at, float size, Color color)
        {
            var image = MakeImage(at, new Vector2(size, size), color);
            image.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            return image;
        }

        void Bow(List<Graphic> into, Vector2 at, float scale)
        {
            var bow = MakeSprite(21, 11, (x, y) =>
            {
                int dx = Mathf.Abs(x - 10), dy = Mathf.Abs(y - 4);
                bool knot = dx <= 2 && dy <= 2;
                bool wing = dx > 2 && dx <= 10 && y < 9 && dy <= 1 + (dx - 2) / 2;
                bool tail = y >= 6 && Mathf.Abs(dx - (y - 4)) <= 1 && dx > 0;
                if (knot) return dx == 2 || dy == 2 ? (Color)Ink : Lace;
                if (wing) return dy >= (dx - 2) / 2 + 1 || dx == 10 ? (Color)Ink : Pink;
                return tail ? (Color)Pink : Color.clear;
            });
            var image = MakeImage(at, new Vector2(42, 22) * scale, Color.white);
            image.sprite = bow;
            into.Add(image);
        }

        void ShowTitleDecor(bool title)
        {
            Opened = false;
            foreach (var g in always) g.enabled = title;
            foreach (var g in waiting) g.enabled = title;
            foreach (var g in opened) g.enabled = false;
            ShowTitleArt(title);
            if (!title) return;
            foreach (var t in menuTexts) t.enabled = false;
            menuFrame.enabled = false;
            hint.enabled = false;
        }

        void TickTitleDecor(float t)
        {
            foreach (var g in waiting) g.enabled = !Opened;
            foreach (var g in opened) g.enabled = Opened;
            foreach (var m in menuTexts) m.enabled = Opened;
            menuFrame.enabled = hint.enabled = Opened;
            quote.enabled = !Opened;
            startText.color = Color.Lerp(Lace, Pink, .5f + .5f * Mathf.Sin(t * 4));
            TickTitleArt(t);
        }
    }
}
