using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlimeVania
{
    /// <summary>
    /// ボスのプチ3D。光で陰影、振り向きは横に縮めて回す、床に影、待機中は呼吸。
    /// 動きと当たり判定には触れない(見た目だけ)。
    /// </summary>
    public sealed class BossLook
    {
        [Serializable] class Lamp { public float x, y, top, len; }
        [Serializable] class Info { public Lamp[] lamps; }

        static readonly Color Warm = new Color(1f, .62f, .3f), Red = new Color(1f, .25f, .2f),
            Gold = new Color(1f, .8f, .4f), Blue = new Color(.35f, .7f, 1f);

        readonly List<Vector2> lamps = new List<Vector2>();
        readonly Vector4[] positions = new Vector4[6], colors = new Vector4[6];
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly StageWorld world;
        readonly SpriteRenderer body, shadow;
        float turn = -1, hitGlow;
        int lastFlash;

        public BossLook(StageWorld stage, SpriteRenderer renderer, string stageInfo, Transform parent)
        {
            world = stage;
            body = renderer;
            body.sharedMaterial = new Material(Resources.Load<Shader>("SlimeLitSprite"));
            foreach (var l in JsonUtility.FromJson<Info>(stageInfo).lamps) lamps.Add(new Vector2(l.x, -(l.top + l.len)));

            var texture = new Texture2D(32, 8, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 32; x++)
            {
                float dx = (x + .5f - 16) / 16, dy = (y + .5f - 4) / 4, d = dx * dx + dy * dy;
                texture.SetPixel(x, y, new Color(0, 0, 0, d < 1 ? Mathf.Floor((1 - d) * 4) / 4 : 0));
            }
            texture.Apply();
            shadow = new GameObject("bossShadow", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            shadow.transform.SetParent(parent, false);
            shadow.sprite = Sprite.Create(texture, new Rect(0, 0, 32, 8), new Vector2(.5f, .5f), 1);
            shadow.sortingOrder = 7;
            shadow.color = new Color(1, 1, 1, .55f);
        }

        /// <summary>振り向きの途中を含めた、横の向き(-1..1)。</summary>
        public float Facing(int dir)
        {
            turn = Mathf.MoveTowards(turn, dir, Time.deltaTime * 9f);
            float s = Mathf.Abs(turn) < .12f ? .12f * Mathf.Sign(turn == 0 ? dir : turn) : turn;
            return s;
        }

        /// <summary>毎描画フレーム。facing は絵に掛かる横の向き。</summary>
        public void Draw(Enemy b, BossState state, float facing, float footX, float footY)
        {
            shadow.enabled = b != null && body.color.a > .3f;
            if (b == null || !body.enabled) return;
            float t = Time.time;
            shadow.transform.position = new Vector3(Mathf.Round(footX), -Mathf.Round(footY) + 1, 0);
            shadow.transform.localScale = new Vector3((float)b.W * 1.9f / 32, .9f, 1);

            int n = 0;
            var center = new Vector2(footX, -footY + 40);
            // ランプ(近い順に3つまで)
            lamps.Sort((a, c) => (a - center).sqrMagnitude.CompareTo((c - center).sqrMagnitude));
            for (int i = 0; i < lamps.Count && n < 3; i++)
            {
                if ((lamps[i] - center).magnitude > 300) break;
                Add(ref n, lamps[i], 70, 320, Warm, 1.1f + Mathf.Sin(t * 6 + i) * .06f);
            }
            // スライムの青い光
            var p = world.Player;
            Add(ref n, new Vector2((float)(p.X + p.W / 2), -(float)(p.Y + p.H / 2)), 24, 110, Blue, .7f);
            // 技ごとの光
            float pulse = .5f + .5f * Mathf.Sin(t * 22);
            switch (state)
            {
                case BossState.ChargeWarn: case BossState.SlamWarn:
                    Add(ref n, center + new Vector2(facing * 30, 6), 30, 140, Red, .8f + pulse); break;
                case BossState.Charge: Add(ref n, center + new Vector2(facing * 40, 0), 26, 160, Red, 1.4f); break;
                case BossState.Shield: Add(ref n, center + new Vector2(facing * 18, 10), 40, 150, Gold, 1.2f + pulse * .4f); break;
                case BossState.Stun: Add(ref n, center + new Vector2(0, 50), 20, 90, Gold, .5f + pulse * .5f); break;
            }
            // 衝撃波は下から照らす
            foreach (var s in world.Shots)
            {
                if (n >= 6) break;
                if (s.Friend || s.R < 6) continue;
                Add(ref n, new Vector2((float)s.X, -(float)s.Y), 8, 120, Gold, 1.6f);
            }
            // 打たれた瞬間、打たれた側が白く光る
            if (b.Flash > lastFlash) hitGlow = 1;
            lastFlash = b.Flash;
            hitGlow = Mathf.Max(0, hitGlow - Time.deltaTime * 6);
            if (hitGlow > 0 && n < 6) Add(ref n, center - new Vector2(facing * 26, 0), 30, 120, Color.white, hitGlow * 2.2f);

            Shader.SetGlobalVectorArray("_BossLightPos", positions);
            Shader.SetGlobalVectorArray("_BossLightColor", colors);
            Shader.SetGlobalFloat("_BossLightCount", n);
            body.GetPropertyBlock(block);
            block.SetFloat("_Flip", Mathf.Sign(facing));
            var tex = body.sprite.texture;
            block.SetVector("_MainTex_TexelSize", new Vector4(1f / tex.width, 1f / tex.height, tex.width, tex.height));
            body.SetPropertyBlock(block);
        }

        void Add(ref int n, Vector2 at, float height, float reach, Color color, float power)
        {
            if (n >= 6) return;
            positions[n] = new Vector4(at.x, at.y, height, reach);
            colors[n] = new Vector4(color.r, color.g, color.b, power);
            n++;
        }

        /// <summary>待機・歩きのときの呼吸(縦に少し伸び縮み)。</summary>
        public static float Breath(BossState state) =>
            state == BossState.Walk || state == BossState.Intro ? 1 + Mathf.Sin(Time.time * 2.4f) * .012f : 1;
    }
}
