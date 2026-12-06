using UnityEngine;
using UnityEngine.UI;

namespace SlimeVania
{
    /// <summary>
    /// オープニング。女神の目に涙が浮かび、頬をつたって落ちる。その涙がスライムになる(続きはゲーム画面で)。
    /// 画像は goddess.png(281x864)。座標は画像の左上からのドット。
    /// </summary>
    public sealed class SlimeOpening : MonoBehaviour
    {
        const float ImageW = 281, ImageH = 864;
        static readonly Vector2 Eye = new Vector2(161.9f, 145.6f);
        // 目から頬、あごへの道すじ(目からの差)
        static readonly Vector2[] Cheek = { Vector2.zero, new Vector2(-4f, 10f), new Vector2(-5f, 18f), new Vector2(-3.5f, 27f) };
        const float End = 4.6f;

        Image back, goddess, tear, flash;
        float time, flashAlpha;

        public bool Playing { get; private set; }

        public void Create(Sprite goddessSprite, Sprite tearSprite)
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(768, 432);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            GameFrame.Fit(gameObject, new Vector2(768, 432)); // スマホでは、ゲーム画面の四角の中だけに出す(パッドを隠さない)
            back = Make("back", null, new Color(.02f, .015f, .06f, 0));
            back.rectTransform.sizeDelta = new Vector2(4000, 4000);
            goddess = Make("goddess", goddessSprite, Color.clear);
            goddess.rectTransform.pivot = new Vector2(Eye.x / ImageW, 1 - Eye.y / ImageH);
            tear = Make("tear", tearSprite, Color.clear);
            tear.rectTransform.pivot = new Vector2(.5f, .82f);
            flash = Make("flash", null, Color.clear);
            flash.rectTransform.sizeDelta = new Vector2(4000, 4000);
        }

        Image Make(string name, Sprite sprite, Color color)
        {
            var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(transform, false);
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        public void Play()
        {
            Playing = true;
            time = 0;
            back.enabled = goddess.enabled = tear.enabled = flash.enabled = true;
            Draw();
        }

        /// <summary>描画フレームごと。skip で最後へ。</summary>
        public void Tick(float delta, bool skip)
        {
            if (!Playing) return;
            time += delta;
            if (skip && time > .3f) time = End;
            if (time >= End)
            {
                Playing = false;
                back.enabled = goddess.enabled = tear.enabled = false;
                flashAlpha = .9f;
                return;
            }
            Draw();
        }

        static float Smooth(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

        void Draw()
        {
            float t = time;
            back.color = new Color(.02f, .015f, .06f, Smooth(0, .6f, t));
            // 全身 → 顔へ寄る → 涙が落ちると少し引く
            float zoom = Smooth(.9f, 2.1f, t), pull = Smooth(3.3f, 4.4f, t);
            float height = Mathf.Lerp(Mathf.Lerp(380, 1500, zoom), 900, pull);
            var whole = new Vector2((Eye.x / ImageW - .5f) * height * ImageW / ImageH, -10 + (.5f - Eye.y / ImageH) * height);
            var eye = Vector2.Lerp(Vector2.Lerp(whole, new Vector2(0, 60), zoom), new Vector2(0, 120), pull);
            var area = goddess.rectTransform;
            area.sizeDelta = new Vector2(height * ImageW / ImageH, height);
            area.anchoredPosition = eye;
            float breathe = 1 + Mathf.Sin(t * 1.7f) * .004f;
            area.localScale = new Vector3(breathe, breathe, 1);
            goddess.color = new Color(1, 1, 1, Smooth(0, .8f, t) * (1 - .45f * pull));

            // 涙: 目に浮かぶ → 頬をつたう → 落ちる
            float scale = height / ImageH;
            float grow = Smooth(1.6f, 2.1f, t), slide = Smooth(2.1f, 3.3f, t);
            var path = Along(slide);
            var at = eye + new Vector2(path.x, -path.y) * scale;
            float fall = Mathf.Max(0, t - 3.3f);
            at.y -= .5f * 1100 * fall * fall;
            float size = 9 * scale * Mathf.Lerp(.2f, 1, grow) * (1 + fall * .5f);
            tear.rectTransform.sizeDelta = new Vector2(size, size * 128 / 90f);
            tear.rectTransform.anchoredPosition = at;
            // 頬をつたう間は少し伸びる
            float stretch = 1 + Mathf.Sin(slide * Mathf.PI) * .25f + Mathf.Min(fall * 2, .4f);
            tear.rectTransform.localScale = new Vector3(1 / Mathf.Sqrt(stretch), stretch, 1);
            tear.color = new Color(1, 1, 1, grow);

            float white = Smooth(4.0f, End, t);
            flash.color = new Color(.85f, .95f, 1f, white * .9f);
        }

        static Vector2 Along(float k)
        {
            float f = k * (Cheek.Length - 1);
            int i = Mathf.Min((int)f, Cheek.Length - 2);
            return Vector2.Lerp(Cheek[i], Cheek[i + 1], f - i);
        }

        void LateUpdate()
        {
            if (Playing || flashAlpha <= 0) return;
            flashAlpha = Mathf.Max(0, flashAlpha - Time.unscaledDeltaTime * 1.6f);
            flash.enabled = flashAlpha > 0;
            flash.color = new Color(.85f, .95f, 1f, flashAlpha);
        }
    }
}
