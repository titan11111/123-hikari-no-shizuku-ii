using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SlimeVania
{
    /// <summary>画面の下のキー表示。押しているキーが光る。K で表示を切り替える。</summary>
    public sealed class SlimeKeyGuide : MonoBehaviour
    {
        struct Cap { public Key[] Keys; public Image Face; public Text Label; }

        static readonly (string key, string name, Key[] keys)[] Layout =
        {
            ("←", "", new[] { Key.LeftArrow }),
            ("→", "移動", new[] { Key.RightArrow }),
            ("↑", "ジャンプ", new[] { Key.UpArrow, Key.Space }),
            ("↓", "しゃがむ", new[] { Key.DownArrow }),
            ("Z", "のっとり", new[] { Key.Z }),
            ("X", "ふわり", new[] { Key.X }),
            ("C", "ぶんれつ", new[] { Key.C }),
            ("V", "バック", new[] { Key.V }),
            ("A", "波動", new[] { Key.A }),
            ("S", "属性", new[] { Key.S }),
            ("D", "必殺", new[] { Key.D }),
            ("F", "召喚", new[] { Key.F }),
            ("I", "えらぶ", new[] { Key.I }),
            ("P", "停止", new[] { Key.P, Key.Escape }),
        };

        Cap[] caps;
        Canvas canvas;

        void Awake()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 25;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(768, 432);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var bar = new GameObject("bar", typeof(Image)).GetComponent<Image>();
            bar.transform.SetParent(transform, false);
            var area = bar.rectTransform;
            area.anchorMin = new Vector2(0, 0);
            area.anchorMax = new Vector2(1, 0);
            area.pivot = new Vector2(.5f, 0);
            area.sizeDelta = new Vector2(0, 34);
            bar.color = new Color(0, 0, .04f, .55f);
            bar.raycastTarget = false;

            caps = new Cap[Layout.Length];
            // キー(24)＋すき間＋文字。←と→は1組として並べる。
            float[] widths = new float[Layout.Length];
            float total = 0;
            for (int i = 0; i < Layout.Length; i++)
            {
                widths[i] = 28 + (Layout[i].name.Length == 0 ? 0 : 4 + Layout[i].name.Length * 11 + 4);
                total += widths[i];
            }
            // 画面幅(768)に収まらないときは、並び全体を縮める
            var row = new GameObject("row", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(bar.transform, false);
            row.sizeDelta = new Vector2(total, 34);
            float fit = Mathf.Min(1, 752f / total);
            row.localScale = new Vector3(fit, fit, 1);
            float x = -total / 2;
            for (int i = 0; i < Layout.Length; i++)
            {
                var (key, name, keys) = Layout[i];
                var face = new GameObject(key, typeof(Image)).GetComponent<Image>();
                face.transform.SetParent(row, false);
                face.rectTransform.anchorMin = face.rectTransform.anchorMax = new Vector2(.5f, .5f);
                face.rectTransform.anchoredPosition = new Vector2(x + 12, 0);
                face.rectTransform.sizeDelta = new Vector2(24, 24);
                face.raycastTarget = false;
                Text(face.transform, key, 15, Vector2.zero, TextAnchor.MiddleCenter);
                var label = Text(row, name, 11, new Vector2(x + 30, 0), TextAnchor.MiddleLeft);
                caps[i] = new Cap { Keys = keys, Face = face, Label = label };
                x += widths[i] - (i == 0 ? -0 : 0);
                if (i < Layout.Length - 1 && i != 0) x += 0;
            }
        }

        static Text Text(Transform parent, string value, int size, Vector2 at, TextAnchor align)
        {
            var text = new GameObject("t", typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(.5f, .5f);
            text.rectTransform.anchoredPosition = at;
            text.rectTransform.sizeDelta = align == TextAnchor.MiddleCenter ? new Vector2(24, 24) : new Vector2(70, 24);
            text.rectTransform.pivot = align == TextAnchor.MiddleCenter ? new Vector2(.5f, .5f) : new Vector2(0, .5f);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.alignment = align;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        bool hidden;
        SlimeScenes scenes;

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.kKey.wasPressedThisFrame) hidden = !hidden;
            // タイトルとエンディングでは絵を隠さない。
            if (scenes == null) scenes = FindFirstObjectByType<SlimeScenes>();
            canvas.enabled = !hidden && !ScreenLayout.PadShown && (scenes == null || scenes.Current == SlimeScenes.Mode.None);
            foreach (var cap in caps)
            {
                bool down = false;
                foreach (var k in cap.Keys) down |= keyboard[k].isPressed;
                cap.Face.color = down ? new Color(.35f, .78f, 1f, .95f) : new Color(.85f, .88f, 1f, .22f);
                cap.Label.color = down ? new Color(.65f, .9f, 1f) : new Color(1, 1, 1, .8f);
            }
        }
    }
}
