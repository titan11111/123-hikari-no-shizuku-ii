using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SlimeVania
{
    /// <summary>
    /// 画面の割り付け。ゲーム画面(16:9)とコントロールパネルの置き場所を決める。
    ///  ・パッドなし(PC): ゲームを整数倍で中央に
    ///  ・スマホ・タブレット(縦でも横でも): 画面の下30%がコントロールパネル、上70%に16:9のゲーム画面
    /// 座標はすべて画面のピクセル(左下が原点)。
    /// </summary>
    public static class ScreenLayout
    {
        public enum PadMode { None, Bottom }
        public static PadMode Mode { get; private set; }
        public static Rect Game { get; private set; } = new Rect(0, 0, 768, 432);
        public static Rect PadBottom { get; private set; }
        public static bool PadShown => Mode != PadMode.None;
        /// <summary>コントロールパネルが画面の下に占める割合(スーパーファミコン風の十字・ABXY・L/R・SELECT/START)。</summary>
        public const float PanelRatio = .30f;
        /// <summary>検証用: 0より大きいと、この大きさの画面があるものとして並べる(エディタのGameビューの大きさに合わせる)。</summary>
        public static Vector2 TestScreen;
        /// <summary>検証用: 安全領域の余白(左・下・右・上)。ノッチやホームバーの再現。</summary>
        public static Vector4 TestInset;
        /// <summary>H キーで出し入れ(保存)。タッチ端末では常に出す。</summary>
        // 注意: PlayerPrefs は静的初期化子で読むと、MonoBehaviour生成中に触られたとき例外になり
        // このクラスごと壊れる(全入力が止まる原因だった)。最初に使うときに読む。
        static int forced = -1;
        public static bool Forced
        {
            get { if (forced < 0) forced = PlayerPrefs.GetInt("sv_pad", 0); return forced == 1; }
            set { forced = value ? 1 : 0; }
        }

        public static void Update()
        {
            float w = Screen.width, h = Screen.height;
            var safe = Screen.safeArea;
            if (TestScreen.x > 0) { w = TestScreen.x; h = TestScreen.y; safe = new Rect(TestInset.x, TestInset.y, w - TestInset.x - TestInset.z, h - TestInset.y - TestInset.w); }
            if (safe.width <= 0 || safe.height <= 0) safe = new Rect(0, 0, w, h);
            // 縦長の画面とスマホ・タブレットでは、いつも下30%をコントロールパネルにする
            bool want = Forced || h > w * 1.05f || Touchscreen.current != null && Application.isMobilePlatform;
            if (!want)
            {
                Mode = PadMode.None;
                float scale = Mathf.Min(w / PixelScreen.Width, h / PixelScreen.Height);
                if (scale >= 1) scale = Mathf.Floor(scale);
                var size = new Vector2(PixelScreen.Width, PixelScreen.Height) * scale;
                Game = new Rect((w - size.x) / 2, (h - size.y) / 2, size.x, size.y);
                return;
            }
            Mode = PadMode.Bottom;
            float panel = Mathf.Round(safe.height * PanelRatio);
            PadBottom = new Rect(safe.x, safe.y, safe.width, panel);
            // 残りの上70%に、16:9のゲーム画面を収まる最大の大きさで置く(横は真ん中、縦はパネルのすぐ上に寄せる)
            var top = new Rect(safe.x, safe.y + panel, safe.width, safe.height - panel);
            float gw = Mathf.Min(top.width, top.height * 16 / 9), gh = gw * 9 / 16;
            Game = new Rect(top.center.x - gw / 2, top.y + (top.height - gh) * (top.height > gh * 1.5f ? 0f : .5f), gw, gh);
        }
    }

    /// <summary>
    /// ワールドを低解像度のRenderTextureへ描き、画面へ拡大表示する。
    /// 座標系は 1 unit = HTML版の1ドット。
    /// </summary>
    public sealed class PixelScreen : MonoBehaviour
    {
        public const int Width = 384;
        public const int Height = 216;

        [SerializeField] Camera worldCamera;
        [SerializeField] RawImage view;

        RenderTexture target;

        public RenderTexture Target => target;

        public void Bind(Camera camera, RawImage image)
        {
            worldCamera = camera;
            view = image;
        }

        void OnEnable()
        {
            ScreenLayout.Update();
            MakeTarget();
        }

        /// <summary>1ドットを画面の何ピクセルで描くか。ドット絵の見た目は同じで、高精細の絵だけ細かく出る。</summary>
        int scale;
        static int WantedScale() => Mathf.Clamp(Mathf.RoundToInt(ScreenLayout.Game.width / Width), 2, 5);

        void MakeTarget()
        {
            if (target != null) { worldCamera.targetTexture = null; target.Release(); Destroy(target); }
            scale = WantedScale();
            target = new RenderTexture(Width * scale, Height * scale, 16, RenderTextureFormat.ARGB32)
            {
                name = "PixelScreen",
                filterMode = FilterMode.Point,
                antiAliasing = 1,
                useMipMap = false
            };
            target.Create();
            worldCamera.orthographic = true;
            worldCamera.orthographicSize = Height * 0.5f;
            worldCamera.targetTexture = target;
            view.texture = target;
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
            {
                ScreenLayout.Forced = !ScreenLayout.Forced;
                PlayerPrefs.SetInt("sv_pad", ScreenLayout.Forced ? 1 : 0);
            }
            ScreenLayout.Update();
            if (WantedScale() != scale) MakeTarget();
            var g = ScreenLayout.Game;
            var area = view.rectTransform;
            area.anchorMin = area.anchorMax = Vector2.zero;
            area.pivot = new Vector2(.5f, .5f);
            // 表示キャンバスは等倍(1単位=1ピクセル)。キャンバスの拡大率で割って合わせる。
            var canvas = view.canvas;
            float k = canvas != null && canvas.scaleFactor > 0 ? canvas.scaleFactor : 1;
            area.anchoredPosition = g.center / k;
            area.sizeDelta = g.size / k;
        }

        /// <summary>整数倍で表示する。画面が384x216より小さい場合だけ縮小して収める。</summary>
        public static Vector2 FitSize(int screenWidth, int screenHeight)
        {
            float scale = Mathf.Min((float)screenWidth / Width, (float)screenHeight / Height);
            if (scale >= 1f) scale = Mathf.Floor(scale);
            return new Vector2(Width * scale, Height * scale);
        }

        void OnDisable()
        {
            if (worldCamera != null) worldCamera.targetTexture = null;
            if (view != null) view.texture = null;
            if (target == null) return;
            target.Release();
            Destroy(target);
            target = null;
        }
    }

    /// <summary>
    /// 全画面のUIキャンバスを、ゲーム画面の四角に合わせる。中身はすべて基準サイズ(768x432など)の枠へ入れ、
    /// 枠をゲーム画面の位置と大きさへ動かす。あとから足された子も毎フレーム枠へ入れる。
    /// </summary>
    public sealed class GameFrame : MonoBehaviour
    {
        RectTransform frame;
        CanvasScaler scaler;
        Vector2 reference;

        public static void Fit(GameObject canvasObject, Vector2 referenceSize)
        {
            var f = canvasObject.AddComponent<GameFrame>();
            f.reference = referenceSize;
        }

        void LateUpdate()
        {
            if (frame == null)
            {
                scaler = GetComponent<CanvasScaler>();
                frame = new GameObject("GameFrame", typeof(RectTransform)).GetComponent<RectTransform>();
                frame.SetParent(transform, false);
                frame.anchorMin = frame.anchorMax = Vector2.zero;
                frame.pivot = new Vector2(.5f, .5f);
                frame.sizeDelta = reference;
                frame.gameObject.AddComponent<RectMask2D>();   // ゲーム画面の外へはみ出さない
            }
            // 枠の外にある子(あとから作られた物も)を枠へ移す
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child == frame) continue;
                child.SetParent(frame, false);
                child.SetSiblingIndex(0);
            }
            var g = ScreenLayout.Game;
            float scale = g.width / reference.x;
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor = scale;
            }
            frame.anchoredPosition = g.center / scale;
        }
    }
}
