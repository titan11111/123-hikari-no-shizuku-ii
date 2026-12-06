using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SlimeVania
{
    // 水鏡の大聖堂のタイトル。依頼の見本(Concept/title_ref.png)をパーツに分けて重ねる。
    // 座標は見本(1672×941)のドットで書き、画面(768×432)へ縮める。
    public sealed partial class SlimeScenes
    {
        const float ArtScale = 768f / 1672f;
        readonly List<Image> art = new List<Image>();
        readonly List<Image> ripples = new List<Image>(), twinkles = new List<Image>();
        Image artDrop, artDropMirror, artStart, artLogo, artGlow;

        static Vector2 Ref(float x, float y) => new Vector2((x - 836) * ArtScale, (470.5f - y) * ArtScale);

        Sprite ArtSprite(string name)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(Resources.Load<TextAsset>("Title/" + name).bytes);
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 100);
        }

        Image Art(Sprite sprite, float x, float y, float width, Color color)
        {
            float height = sprite != null ? width * sprite.rect.height / sprite.rect.width : width;
            var image = MakeImage(Ref(x, y), new Vector2(width, height) * ArtScale, color);
            image.sprite = sprite;
            image.raycastTarget = false;
            image.transform.SetSiblingIndex(art.Count);   // メニューの文字より後ろ
            art.Add(image);
            return image;
        }

        void BuildTitleArt()
        {
            var back = Art(null, 836, 470, 4000, new Color32(0x07, 0x07, 0x14, 255));
            back.rectTransform.sizeDelta = new Vector2(2000, 1200);
            Art(ArtSprite("bg"), 836, 470.5f, 1672, Color.white);
            var dot = MakeSprite(32, 32, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(16, 16)) / 16f;
                return new Color(1, 1, 1, Mathf.Clamp01(1 - d) * Mathf.Clamp01(1 - d));
            });
            var ring = MakeSprite(128, 128, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(64, 64));
                return d > 59 && d < 63 ? Color.white : Color.clear;
            });
            artGlow = Art(dot, 1418, 88, 320, new Color(.55f, .7f, 1f, .3f));
            var statue = ArtSprite("statue");
            Art(statue, 258, 240, 124, Color.white);
            var mirror = Art(statue, 258, 828, 124, new Color(.45f, .45f, .75f, .55f));
            mirror.rectTransform.localScale = new Vector3(1, -1, 1);
            for (int i = 0; i < 3; i++) ripples.Add(Art(ring, 836, 536, 100, Color.clear));
            var drop = ArtSprite("drop");
            Art(dot, 836, 505, 190, new Color(.2f, .75f, 1f, .5f));
            // 頭の上へのぼる光の粒(見本の点線)
            foreach (float y in new[] { 433f, 443f, 452f, 461f, 470f }) Art(dot, 836, y, 9, new Color(.7f, .95f, 1f, 1f));
            artDrop = Art(drop, 835.7f, 505, 61.4f, Color.white);
            artDropMirror = Art(drop, 835.7f, 574, 61.4f, new Color(.5f, .75f, 1f, .45f));
            artDropMirror.rectTransform.localScale = new Vector3(1, -1, 1);
            artLogo = Art(ArtSprite("logo"), 836, 202, 970, Color.white);
            artStart = Art(ArtSprite("start"), 836, 722, 720, Color.white);
            // ろうそくと星のまたたき
            foreach (var p in new[] { new Vector2(75, 295), new Vector2(1590, 300), new Vector2(545, 440), new Vector2(1070, 412),
                         new Vector2(75, 735), new Vector2(1590, 735), new Vector2(836, 122) })
                twinkles.Add(Art(dot, p.x, p.y, 90, new Color(1f, .8f, .55f, .35f)));
            Art(ArtSprite("frame"), 836, 470.5f, 1672, Color.white);
        }

        void ShowTitleArt(bool title)
        {
            foreach (var i in art) i.enabled = title;
            if (!title) return;
            foreach (var g in always) g.enabled = false;
            foreach (var g in waiting) g.enabled = false;
            foreach (var t in new[] { logo, logoShade, tagline, quote, chapters }) t.enabled = false;
        }

        void TickTitleArt(float t)
        {
            foreach (var g in waiting) g.enabled = false;
            quote.enabled = false;
            float bob = Mathf.Sin(t * 2.1f) * 7;
            artDrop.rectTransform.anchoredPosition = Ref(835.7f, 503 + bob * .6f);
            artDropMirror.rectTransform.anchoredPosition = Ref(835.7f, 574 - bob * .6f);
            for (int i = 0; i < ripples.Count; i++)
            {
                float k = (t * .28f + i / 3f) % 1;
                ripples[i].rectTransform.sizeDelta = new Vector2(80 + 520 * k, (80 + 520 * k) * .13f) * ArtScale;
                ripples[i].color = new Color(.55f, .8f, 1f, .8f * (1 - k));
            }
            artStart.enabled = !Opened;
            artStart.color = Color.Lerp(Color.white, new Color(.65f, .7f, .95f), .5f + .5f * Mathf.Sin(t * 4));
            artLogo.rectTransform.anchoredPosition = Ref(836, 202 + Mathf.Sin(t * .9f) * 3);
            artGlow.color = new Color(.55f, .7f, 1f, .26f + .1f * Mathf.Sin(t * 1.3f));
            for (int i = 0; i < twinkles.Count; i++)
                twinkles[i].color = new Color(1f, .8f, .55f, .22f + .14f * Mathf.Sin(t * (5 + i) + i * 2) + .06f * Mathf.Sin(t * 13 + i));
        }
    }
}
