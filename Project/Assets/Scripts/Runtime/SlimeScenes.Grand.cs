using System.Collections.Generic;
using UnityEngine;

namespace SlimeVania
{
    /// <summary>エンディング2場面目の壮大版: ひび割れ→漏れる光→殻が割れる→水のような波紋と光条→本物の月。効果音つき。</summary>
    public sealed partial class SlimeScenes
    {
        const float BurstAt = 420;
        const int RippleFrames = 24, RippleSize = 240;
        readonly List<SpriteRenderer> grandRays = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> grandCracks = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> skyRipples = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> seaRipples = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> sparks = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> glints = new List<SpriteRenderer>();
        Sprite[] rippleSprites;
        SpriteRenderer grandFlash;
        AudioSource grandAudio;
        AudioClip sfxCrack, sfxRumble, sfxBurst, sfxRipple, sfxShine;
        float lastGrandT = -1;

        /// <summary>水の波紋1コマ: 先頭の山が強く、後ろに細かい波が弱まりながら続く(白=山、暗い青=谷)。</summary>
        static Sprite Ripple(float k)
        {
            float front = 6 + k * (RippleSize / 2f - 8);
            return MakeSprite(RippleSize, RippleSize, (x, y) =>
            {
                float dx = x - RippleSize / 2f + .5f, dy = y - RippleSize / 2f + .5f;
                float behind = front - Mathf.Sqrt(dx * dx + dy * dy);
                if (behind < -3 || behind > 46) return Color.clear;
                float length = 8 + behind * .12f;
                float wave = Mathf.Cos(behind / length * Mathf.PI * 2);
                float amp = Mathf.Exp(-Mathf.Max(0, behind) / 20f) * (behind < 0 ? 1 + behind / 3f : 1);
                // 左上から月光が当たる側を明るくする
                float lit = .8f + .2f * Mathf.Clamp((-dx - dy) / front, -1, 1);
                float a = Mathf.Floor(Mathf.Abs(wave) * amp * 8) / 8f;
                return wave > 0 ? new Color(.9f * lit, .95f * lit, 1f, a) : new Color(.03f, .06f, .16f, a * .8f);
            });
        }

        void BuildGrand()
        {
            var ray = MakeSprite(5, 220, (x, y) =>
                new Color(1, 1, 1, Mathf.Clamp01(1 - Mathf.Abs(y - 110) / 110f) * (x == 2 ? 1f : x == 1 || x == 3 ? .5f : .2f)));
            for (int i = 0; i < 16; i++) grandRays.Add(Put(endRoot, ray, 247, 85, -57, Color.clear, true));
            rippleSprites = new Sprite[RippleFrames];
            for (int i = 0; i < RippleFrames; i++) rippleSprites[i] = Ripple(i / (RippleFrames - 1f));
            for (int i = 0; i < 4; i++) skyRipples.Add(Put(endRoot, rippleSprites[0], 247, 85, -52, Color.clear));
            // 海の波紋は丘と水面の線より手前に、平たくつぶして置く
            for (int i = 0; i < 5; i++) seaRipples.Add(Put(endRoot, rippleSprites[0], 247, 172, -47, Color.clear));
            for (int i = 0; i < 22; i++) glints.Add(Box(endRoot, 247, 156 + i * 2.6f, 1, 1, Color.clear, -46, true));
            for (int i = 0; i < 160; i++) sparks.Add(Box(endRoot, 247, 85, 1, 1, Color.clear, -43, true));
            for (int i = 0; i < 4; i++)
            {
                var r = Put(endRoot, Crack(), 247, 85, -54, Color.clear, true);
                r.transform.localRotation = Quaternion.Euler(0, 0, 38 + i * 47);
                grandCracks.Add(r);
            }
            grandFlash = Box(endRoot, -192, -108, 768, 432, Color.clear, -20, true);
            grandAudio = gameObject.AddComponent<AudioSource>();
            grandAudio.playOnAwake = false;
            sfxCrack = Resources.Load<AudioClip>("Ending/crack");
            sfxRumble = Resources.Load<AudioClip>("Ending/rumble");
            sfxBurst = Resources.Load<AudioClip>("Ending/burst");
            sfxRipple = Resources.Load<AudioClip>("Ending/ripple");
            sfxShine = Resources.Load<AudioClip>("Ending/shine");
        }

        void SfxAt(float mark, float t, AudioClip clip, float volume)
        {
            // 早送りで飛び越した音は鳴らさない
            if (clip != null && lastGrandT < mark && t >= mark && t - mark < 20) grandAudio.PlayOneShot(clip, volume);
        }

        void StopGrandSound()
        {
            lastGrandT = -1;
            if (grandAudio != null) grandAudio.Stop();
        }

        void DrawRipple(SpriteRenderer r, float k, float scale, float squash, float alpha)
        {
            if (k < 0 || k > 1) { r.color = Color.clear; return; }
            r.sprite = rippleSprites[Mathf.Min(RippleFrames - 1, (int)(k * RippleFrames))];
            r.transform.localScale = new Vector3(scale, scale * squash, 1);
            r.color = new Color(1, 1, 1, alpha * Mathf.Clamp01((1 - k) * 1.6f));
        }

        void DrawGrand(int n, float t, float fade)
        {
            bool on = n == 1;
            float after = t - BurstAt;
            if (on)
            {
                for (int i = 0; i < 4; i++) SfxAt(90 + i * 75, t, sfxCrack, .5f + i * .15f);
                SfxAt(200, t, sfxRumble, .9f);
                SfxAt(BurstAt, t, sfxBurst, 1f);
                for (int i = 0; i < 4; i++) SfxAt(BurstAt + 8 + i * 34, t, sfxRipple, .8f - i * .13f);
                SfxAt(BurstAt + 50, t, sfxShine, .8f);
                lastGrandT = t;
            }
            else lastGrandT = -1;

            // 割れる前: ひびが1本ずつ増える
            for (int i = 0; i < grandCracks.Count; i++)
            {
                float a = on && after < 0 ? Mathf.Clamp01((t - 90 - i * 75) / 40) : 0;
                grandCracks[i].color = new Color(1f, .92f, .75f, fade * a * (.65f + .35f * Mathf.Sin(total * .25f + i)));
            }
            // 光条: 割れ目から漏れ、割れた瞬間にいちばん強く、ゆっくり回る
            float leak = !on ? 0 : after < 0 ? Mathf.Clamp01((t - 200) / 220) * .35f : Mathf.Clamp01(1 - after / 480) * .9f;
            for (int i = 0; i < grandRays.Count; i++)
            {
                var r = grandRays[i];
                r.transform.localRotation = Quaternion.Euler(0, 0, i * 11.25f + total * (i % 2 == 0 ? .14f : -.09f));
                float grow = after < 0 ? .45f : Mathf.Lerp(.7f, 1.9f, Mathf.Clamp01(after / 90));
                r.transform.localScale = new Vector3(i % 4 == 0 ? 3 : 1, grow, 1);
                r.color = new Color(1f, .93f, .78f, fade * leak * (i % 2 == 0 ? 1 : .55f));
            }
            // 空の波紋は月から、海の波紋は月の真下から、時間差で広がる
            for (int i = 0; i < skyRipples.Count; i++)
                DrawRipple(skyRipples[i], on ? (after - 6 - i * 34) / 170f : -1, 2f, 1, fade * (.95f - i * .15f));
            for (int i = 0; i < seaRipples.Count; i++)
                DrawRipple(seaRipples[i], on && after >= 0 ? (after - 130 - i * 45) / 220f : -1, 1.6f, .2f, fade);
            // 水面に映る月の光の道
            float calm = on ? Mathf.Clamp01(after / 80) : n > 1 && n < 4 ? 1 : 0;
            for (int i = 0; i < glints.Count; i++)
            {
                float sway = Mathf.Sin(total * .06f + i * 1.7f);
                glints[i].transform.localScale = new Vector3(Mathf.Round(6 + i * 1.6f + sway * 5), 1, 1);
                glints[i].transform.localPosition = new Vector3(Mathf.Round(247 - W / 2f + sway * (1 + i * .25f)), H / 2f - (156 + i * 2.6f), 0);
                glints[i].color = new Color(1f, .93f, .76f, fade * calm * (.22f + .18f * Mathf.Sin(total * .11f + i * 2.3f)));
            }
            // 金と白の火の粉: 月から噴き出して、ゆっくり舞い落ちる
            for (int i = 0; i < sparks.Count; i++)
            {
                float s = (after - i % 3 * 14) / 60f;
                if (!on || s < 0 || s > 5) { sparks[i].color = Color.clear; continue; }
                float a = i * 2.39996f, speed = 40 + i * 37 % 120;
                float dist = speed * (1 - Mathf.Exp(-s * 1.6f)) / 1.1f;
                sparks[i].transform.localPosition = new Vector3(
                    Mathf.Round(247 - W / 2f + Mathf.Cos(a) * (34 + dist)),
                    Mathf.Round(H / 2f - 85 + Mathf.Sin(a) * (34 + dist) - s * s * 2.2f), 0);
                sparks[i].transform.localScale = Vector3.one * (i % 9 == 0 ? 3 : i % 3 == 0 ? 2 : 1);
                float blink = .6f + .4f * Mathf.Sin(total * .4f + i);
                sparks[i].color = i % 2 == 0 ? new Color(1f, .82f, .42f, fade * blink * (1 - s / 5)) : new Color(1f, .98f, .94f, fade * blink * (1 - s / 5));
            }
            // 割れた瞬間の白い閃光と大きな揺れ
            grandFlash.color = on && after >= 0 && after < 30 ? new Color(1f, .96f, .9f, fade * (1 - after / 30)) : Color.clear;
            if (on && after >= 0 && after < 70)
                endRoot.position += new Vector3(0, Mathf.Round(((int)after % 4 < 2 ? 1 : -1) * 5 * (1 - after / 70)), 0);
        }
    }
}
