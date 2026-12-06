using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlimeVania
{
    /// <summary>
    /// 2Dの光と影。光だけを別のカメラで小さな画像に描き、画面へ2倍乗算で重ねる。
    /// 何もない所は面ごとの暗さ(環境光)、ランプ・泉・スライム・魔法・弾は光る。
    /// 画面の右上から赤い月の光、スライムからは青い光(色の対比)。
    /// </summary>
    public sealed class SlimeLights : MonoBehaviour
    {
        const int LightLayer = 30;
        Camera world, lightCamera;
        RenderTexture lightTexture;
        MeshRenderer overlay;
        Material add;
        Sprite soft;
        StageWorld stage;
        readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
        readonly List<Vector3> lamps = new List<Vector3>();
        int used;
        Color ambient, moon;

        [Serializable] class Lamp { public float x, y; }
        [Serializable] class Info { public Lamp[] lamps; }

        // 面ごとの環境光(0.5で元のまま)と、赤い月の光の強さ
        static readonly Color[] Ambient =
        {
            new Color(.38f, .36f, .47f), new Color(.37f, .35f, .48f), new Color(.43f, .33f, .35f), new Color(.48f, .47f, .52f),
            new Color(.39f, .39f, .49f), new Color(.36f, .40f, .41f), new Color(.35f, .31f, .41f)
        };

        public void Create(Camera worldCamera, StageWorld w, int stageNumber, string stageInfo)
        {
            world = worldCamera;
            stage = w;
            ambient = Ambient[Mathf.Clamp(stageNumber - 1, 0, 6)];
            moon = stageNumber == 4 ? new Color(.12f, .08f, .1f) : new Color(.26f, .05f, .08f);
            try { foreach (var l in JsonUtility.FromJson<Info>(stageInfo).lamps) lamps.Add(new Vector3(l.x, l.y, 1)); } catch { }
            foreach (var f in w.Fountains) lamps.Add(new Vector3((float)f.X + 8, (float)f.Y - 20, 2));
            foreach (var c in w.Checkpoints) lamps.Add(new Vector3((float)c.X + 8, (float)c.Y - 16, 3));

            lightTexture = new RenderTexture(PixelScreen.Width / 2, PixelScreen.Height / 2, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Bilinear, name = "Lights" };
            lightTexture.Create();
            var go = new GameObject("LightCamera");
            go.transform.SetParent(world.transform, false);
            lightCamera = go.AddComponent<Camera>();
            lightCamera.orthographic = true;
            lightCamera.clearFlags = CameraClearFlags.SolidColor;
            lightCamera.backgroundColor = ambient;
            lightCamera.cullingMask = 1 << LightLayer;
            lightCamera.depth = world.depth - 1;
            lightCamera.targetTexture = lightTexture;
            lightCamera.nearClipPlane = -100;
            lightCamera.farClipPlane = 100;
            world.cullingMask &= ~(1 << LightLayer);

            add = new Material(Resources.Load<Shader>("Shaders/LightAdd"));
            var multiply = new Material(Resources.Load<Shader>("Shaders/LightMultiply")) { mainTexture = lightTexture };
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(quad.GetComponent<Collider>());
            quad.name = "LightOverlay";
            quad.transform.SetParent(world.transform, false);
            quad.transform.localPosition = new Vector3(0, 0, 5);
            overlay = quad.GetComponent<MeshRenderer>();
            overlay.sharedMaterial = multiply;
            overlay.sortingOrder = 30;

            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(n / 2f, n / 2f)) / (n / 2f));
                float a = 1 - d;
                t.SetPixel(x, y, new Color(1, 1, 1, a * a * (3 - 2 * a)));
            }
            t.Apply();
            soft = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 1);
        }

        void Light(float x, float y, float radius, Color color)
        {
            if (used == pool.Count)
            {
                var r = new GameObject("light", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                r.transform.SetParent(transform, false);
                r.gameObject.layer = LightLayer;
                r.sharedMaterial = add;
                r.sprite = soft;
                pool.Add(r);
            }
            var s = pool[used++];
            s.enabled = true;
            s.color = color;
            s.transform.position = new Vector3(x, -y, 0);
            s.transform.localScale = Vector3.one * (radius * 2 / 64f);
        }

        /// <summary>毎描画、カメラを合わせたあとに呼ぶ。</summary>
        public void Tick(float time)
        {
            if (lightCamera == null) return;
            overlay.enabled = lightCamera.enabled = true;
            used = 0;
            float size = world.orthographicSize;
            lightCamera.orthographicSize = size;
            overlay.transform.localScale = new Vector3(size * 2 * PixelScreen.Width / PixelScreen.Height, size * 2, 1);
            var c = world.transform.position;
            float left = c.x - size * 16 / 9f - 80, right = c.x + size * 16 / 9f + 80, top = -c.y - size - 80, bottom = -c.y + size + 80;
            bool On(double x, double y) => x > left && x < right && y > top && y < bottom;

            // 赤い月の光: 画面の右上から斜めに差しこむ
            Light(c.x + size * 1.7f, -c.y - size * 1.1f, size * 1.6f, moon);
            // ランプ・泉・祈りの像(ゆらぐ)
            foreach (var l in lamps)
            {
                if (!On(l.x, l.y)) continue;
                float flicker = .85f + .1f * Mathf.Sin(time * 7 + l.x) + .05f * Mathf.Sin(time * 17 + l.y);
                var col = l.z == 2 ? new Color(.12f, .28f, .42f) : l.z == 3 ? new Color(.32f, .24f, .08f) : new Color(.42f, .26f, .1f);
                Light(l.x, l.y, l.z == 1 ? 58 : 70, col * flicker);
            }
            // スライム: 青い光
            var p = stage.Player;
            float giant = (float)stage.GiantScale;
            Light((float)(p.X + 6), (float)(p.Y + 4), 78 * Mathf.Max(1, giant * .8f), new Color(.14f, .3f, .5f));
            Light((float)(p.X + 6), (float)(p.Y + 4), 26, new Color(.12f, .22f, .3f));
            if (stage.Chibi != null) Light((float)(stage.Chibi.X + 4), (float)stage.Chibi.Y, 30, new Color(.08f, .18f, .3f));
            if (stage.SecondActive) Light((float)(stage.Second.X + 6), (float)(stage.Second.Y + 4), 56, new Color(.32f, .26f, .08f));
            // 敵はうっすら見えるように
            foreach (var e in stage.Enemies)
                if (!e.Dead && On(e.X, e.Y)) Light((float)(e.X + e.W / 2), (float)(e.Y + e.H / 2), 28 + (float)e.W, new Color(.09f, .07f, .09f));
            if (stage.Boss != null && stage.BossState != BossState.Death)
            {
                var b = stage.Boss;
                Light((float)(b.X + b.W / 2), (float)(b.Y + b.H / 2), 70 + (float)b.H, new Color(.16f, .1f, .12f));
            }
            // 弾・魔法・回復の玉
            foreach (var s in stage.Shots)
                if (!s.Dead && On(s.X, s.Y)) Light((float)s.X, (float)s.Y, 26 + (float)s.R * 3, s.Friend ? new Color(.1f, .25f, .4f) : new Color(.35f, .12f, .1f));
            foreach (var s in stage.Spells)
                if (On(s.X, s.Y)) Light((float)s.X, (float)s.Y, 46, new Color(.3f, .3f, .4f));
            foreach (var o in stage.Pickups)
                if (!o.Dead) Light((float)o.X, (float)o.Y, 20, o.Mana ? new Color(.05f, .15f, .3f) : new Color(.3f, .06f, .1f));
            foreach (var a in stage.BossAttacks)
                if (!a.Dead && On(a.X, a.Y)) Light((float)a.X, (float)a.Y, 34, new Color(.25f, .16f, .12f));
            for (int i = used; i < pool.Count; i++) pool[i].enabled = false;
        }

        /// <summary>タイトルとエンディングでは光の層を外す。</summary>
        public void Hide()
        {
            if (overlay != null) overlay.enabled = false;
            if (lightCamera != null) lightCamera.enabled = false;
        }

        void OnDestroy()
        {
            if (lightTexture != null) { lightTexture.Release(); Destroy(lightTexture); }
        }
    }
}
