using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlimeVania
{
    /// <summary>
    /// 迫力の演出(発光・粒子・残像・舌・ダメージ数字・HPバー・ヒットストップ・画面揺れ)。
    /// 世界の数値は変えない。座標はHTML(下がy+)で受け取り、Unityではyを反転する。
    /// </summary>
    public sealed partial class SlimeFx : MonoBehaviour
    {
        [Serializable] class Lamp { public float x, y, top, len; }
        [Serializable] class Info { public Lamp[] lamps; }

        class Particle { public SpriteRenderer R; public Vector2 P, V; public float Gravity, Life, Max, Size, Grow, Squash = 1; public bool Streak, Heavy; }

        readonly List<Particle> particles = new List<Particle>();
        // 使い終わった粒は捨てずに使い回す。
        readonly Stack<Particle> spare = new Stack<Particle>();
        Material plain;
        readonly List<(SpriteRenderer r, float phase, float alpha)> lamps = new List<(SpriteRenderer, float, float)>();
        readonly List<(Item item, SpriteRenderer r)> itemGlows = new List<(Item, SpriteRenderer)>();
        readonly SpriteRenderer[] ghosts = new SpriteRenderer[4];
        readonly Vector3[] trail = new Vector3[16];

        StageWorld world;
        Material additive;
        Sprite dot, glow, vignette, ring;
        SpriteRenderer mouth, mouthInner;
        float mouthOpen;
        SpriteRenderer slimeGlow, tongue, tongueTip, edge, flash, hpBack, hpLag, hpFill, hpShine;
        int freeze, time;

        /// <summary>世界を少しのあいだ止めて、揺らして光らせる(ボスの名前が出る瞬間など)。</summary>
        /// <summary>魔法の演出から: 画面の揺れと光。</summary>
        public void Kick(float shake, float flash, int stop = 0) { trauma = Mathf.Max(trauma, shake); flashAlpha = Mathf.Max(flashAlpha, flash); freeze = Mathf.Max(freeze, stop); }
        public void Hold(int ticks) { freeze = Mathf.Max(freeze, ticks); trauma = 1f; flashAlpha = .35f; }
        float trauma, flashAlpha, lagHp = -1;   // 最初の Tick で MaxHp を入れる(フィールド初期化子で PlayerPrefs を読まない)
        bool wasGround = true;

        static readonly Color Blue = new Color32(0x49, 0xbf, 0xff, 255);
        static readonly Color Gold = new Color32(0xff, 0xd0, 0x70, 255);
        static readonly Color Red = new Color32(0xff, 0x5a, 0x6e, 255);

        // 3x5の数字。上の行から3bitずつ。
        static readonly int[] Digits = { 31599, 11415, 29671, 29647, 23497, 31183, 31215, 29257, 31727, 31695 };

        public void Create(StageWorld stage, string stageInfo)
        {
            world = stage;
            additive = new Material(Resources.Load<Shader>("SlimeAdditive"));
            dot = MakeSprite(1, 1, (x, y) => Color.white);
            glow = MakeSprite(64, 64, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(32, 32)) / 32f;
                float a = Mathf.Clamp01(1 - d);
                // ドット絵に合わせて明るさを段にする。
                return new Color(1, 1, 1, Mathf.Floor(a * a * 12) / 12f);
            });
            ring = MakeSprite(64, 64, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(32, 32));
                return new Color(1, 1, 1, d > 27 && d < 31 ? 1 : d > 23 && d <= 27 ? .35f : 0);
            });
            vignette = MakeSprite(PixelScreen.Width + 16, PixelScreen.Height + 16, (x, y) =>
            {
                float dx = (x - 200f) / 200f, dy = (y - 116f) / 116f;
                float a = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - .55f) / .75f);
                return new Color(1, 1, 1, Mathf.Floor(a * 10) / 10f);
            });

            foreach (var l in JsonUtility.FromJson<Info>(stageInfo).lamps)
            {
                var r = New(glow, -2, new Color(1f, .62f, .22f), true);
                r.transform.position = new Vector3(l.x, -(l.top + l.len), 0);
                r.transform.localScale = new Vector3(1.5f, 1.5f, 1);
                lamps.Add((r, l.x * .13f, .42f));
            }
            foreach (var spot in world.Fountains) Halo(spot.X + 8, spot.Y - 20, Blue, 1.6f);
            foreach (var spot in world.Checkpoints) Halo(spot.X + 8, spot.Y - 16, Gold, .9f);
            foreach (var item in world.Items)
            {
                var r = New(glow, -2, item.Silver ? new Color(.7f, .75f, 1f) : Blue, true);
                r.transform.position = new Vector3((float)item.X, -(float)item.Y, 0);
                r.transform.localScale = new Vector3(.35f, .35f, 1);
                itemGlows.Add((item, r));
            }

            for (int i = 0; i < ghosts.Length; i++) ghosts[i] = New(null, 9, Color.clear, true);
            slimeGlow = New(glow, 7, new Color(.25f, .65f, 1f, .38f), true);
            tongue = New(dot, 12, new Color32(0xff, 0x6f, 0x91, 255), false);
            mouth = New(glow != null ? Round() : dot, 11, new Color32(0x3a, 0x06, 0x16, 255), false);
            mouthInner = New(Round(), 11, new Color32(0xc8, 0x3a, 0x5a, 255), false);
            tongueTip = New(dot, 13, new Color32(0xff, 0xb0, 0xc4, 255), false);
            edge = New(vignette, 18, new Color(.01f, 0, .04f, .85f), false);
            flash = New(dot, 19, Color.clear, false);
            flash.transform.localScale = new Vector3(PixelScreen.Width + 16, PixelScreen.Height + 16, 1);
            hpBack = New(dot, 30, new Color32(0x12, 0x0c, 0x1c, 235), false);
            hpLag = New(dot, 31, new Color32(0xff, 0xe0, 0x90, 255), false);
            hpFill = New(dot, 32, Blue, false);
            hpShine = New(dot, 33, new Color32(0xc8, 0xf0, 0xff, 255), false);
            world.Struck += OnStruck;
        }

        void Halo(double x, double y, Color color, float scale)
        {
            var r = New(glow, -2, color, true);
            r.transform.position = new Vector3((float)x, -(float)y, 0);
            r.transform.localScale = new Vector3(scale, scale, 1);
            lamps.Add((r, (float)x * .07f, .35f));
        }

        void OnStruck(Strike kind, double x, double y, int amount, int dir)
        {
            var at = new Vector2((float)x, -(float)y);
            switch (kind)
            {
                case Strike.Lick:
                    Burst(at + new Vector2(dir * 8, 0), 5, Blue, 1.2f, .02f);
                    break;
                case Strike.Hit:
                    freeze = Mathf.Max(freeze, 3);
                    trauma = Mathf.Max(trauma, .7f);
                    Burst(at, 16, Color.white, 3.2f, .08f);
                    Burst(at, 10, Gold, 2.4f, .12f);
                    Sparks(at, 9, Gold, 6f, dir);
                    Ring(at, new Color(1, 1, 1, .8f), 1.1f, 12);
                    Flare(at, new Color(1, 1, 1, .65f), 1.1f, 9);
                    Number(at + new Vector2(0, 14), amount, Color.white);
                    LabImpact(at, dir, amount);
                    break;
                case Strike.Kill:
                    freeze = Mathf.Max(freeze, 5);
                    trauma = 1f;
                    flashAlpha = .3f;
                    Sparks(at, 18, Color.white, 7.5f, 0);
                    Ring(at, Color.white, 2.2f, 18);
                    Ring(at, Blue, 3.4f, 28);
                    Burst(at, 20, Blue, 4.4f, .05f);
                    Burst(at, 28, new Color(.65f, .93f, 1f), 3.4f, .1f);
                    Burst(at, 12, Gold, 2.4f, .16f);
                    Flare(at, Blue, 2.4f, 20);
                    break;
                case Strike.Absorb:
                    freeze = Mathf.Max(freeze, 3);
                    trauma = Mathf.Max(trauma, .35f);
                    Burst(at, 18, Blue, 2f, -.02f);
                    Flare(at, new Color(.4f, 1f, .6f), 1.6f, 18);
                    if (amount > 0) Number(at + new Vector2(0, 16), amount, new Color32(0x7d, 0xff, 0x9a, 255));
                    break;
            }
        }

        public void OnBoss(BossCue cue, Enemy boss)
        {
            if (boss == null) return;
            var foot = new Vector2((float)(boss.X + boss.W / 2), -(float)(boss.Y + boss.H));
            var middle = foot + new Vector2(0, 40);
            switch (cue)
            {
                case BossCue.Start: trauma = 1f; Dust(foot, 40, 3.4f); Ring(foot, Red, 4f, 36); break;
                case BossCue.Fight: trauma = 1f; Flare(middle, Red, 4f, 36); Ring(middle, Red, 5f, 34); Sparks(middle, 24, Red, 7f, 0); break;
                case BossCue.Step: trauma = Mathf.Max(trauma, .5f); Dust(foot, 8, 1.6f); break;
                case BossCue.Warn: Flare(middle + new Vector2(0, 20), Red, 1.6f, 30); break;
                case BossCue.Charge: trauma = Mathf.Max(trauma, .8f); Dust(foot, 30, 3.8f); Sparks(middle, 14, Red, 7f, -boss.Dir); break;
                case BossCue.Crash: trauma = 1f; freeze = 5; flashAlpha = .28f; Ring(middle + new Vector2(boss.Dir * 24, 0), Gold, 3.6f, 22); Sparks(middle + new Vector2(boss.Dir * 24, 0), 26, Gold, 8f, -boss.Dir); Dust(foot, 30, 3.4f); Burst(middle + new Vector2(boss.Dir * 24, 0), 30, Gold, 3.4f, .14f); break;
                case BossCue.Wave: trauma = 1f; Ring(foot + new Vector2(boss.Dir * 34, 2), Gold, 4f, 24); Sparks(foot + new Vector2(boss.Dir * 34, 2), 20, Gold, 7f, 0); Dust(foot, 24, 3.4f); Burst(foot + new Vector2(boss.Dir * 34, 2), 24, Gold, 3f, .12f); Flare(foot, Gold, 2.2f, 16); break;
                case BossCue.Shield: Flare(middle, Gold, 2.6f, 40); break;
                case BossCue.Ring: trauma = 1f; Ring(middle, Red, 5f, 30); Flare(middle, Red, 3f, 20); break;
                case BossCue.Dead:
                    trauma = 1f; freeze = 18; flashAlpha = .5f;
                    Ring(middle, Color.white, 5f, 30); Ring(middle, Gold, 7f, 48); Ring(middle, Blue, 9f, 66); Sparks(middle, 48, Color.white, 10f, 0);
                    Burst(middle, 90, Gold, 5f, .08f); Burst(middle, 60, Blue, 3.5f, -.02f); Flare(middle, Color.white, 4f, 50);
                    break;
            }
        }

        public void OnMove(MoveEvent kind, double x, double y, int dir)
        {
            var at = new Vector2((float)x, -(float)y);
            switch (kind)
            {
                case MoveEvent.Combo2: Sparks(at + new Vector2(dir * 14, 0), 6, Blue, 4f, dir); break;
                case MoveEvent.Combo3:
                    trauma = Mathf.Max(trauma, .6f);
                    Sparks(at + new Vector2(dir * 22, 0), 14, new Color(1f, .55f, .75f), 6f, dir);
                    Ring(at + new Vector2(dir * 30, 0), new Color(1f, .6f, .8f, .8f), 1.4f, 14);
                    break;
                case MoveEvent.Plunge: Sparks(at, 8, Blue, 3f, 0); Flare(at, Blue, 1f, 10); break;
                case MoveEvent.PlungeLand:
                    trauma = 1f; freeze = Mathf.Max(freeze, 3);
                    Dust(at, 26, 3.2f); Ring(at, Blue, 2.6f, 18); Sparks(at, 12, Color.white, 6f, 0);
                    break;
                case MoveEvent.Dash: Dust(at, 14, 2.6f); Sparks(at + new Vector2(0, 6), 10, Blue, 5f, -dir); break;
                case MoveEvent.Back: Dust(at, 8, 1.6f); break;
                case MoveEvent.Possess:
                    trauma = .8f; freeze = Mathf.Max(freeze, 6); flashAlpha = .2f;
                    Ring(at, Blue, 2.4f, 24); Ring(at, Color.white, 3.6f, 34); Burst(at, 30, Blue, 3f, -.03f);
                    break;
                case MoveEvent.Slash:
                    trauma = Mathf.Max(trauma, .7f);
                    Sparks(at, 16, Gold, 7f, dir); Ring(at, new Color(1, .85f, .5f, .8f), 1.8f, 12);
                    break;
                case MoveEvent.Unpossess: trauma = .6f; Burst(at, 26, new Color(.7f, .72f, .86f), 3f, .12f); break;
                case MoveEvent.Giant:
                    trauma = 1f; freeze = Mathf.Max(freeze, 10); flashAlpha = .35f;
                    Ring(at, Blue, 4f, 30); Ring(at, Color.white, 6f, 44); Burst(at, 60, Blue, 4.5f, .05f); Sparks(at, 30, Color.white, 8f, 0);
                    break;
                case MoveEvent.GiantStomp:
                    trauma = 1f; freeze = Mathf.Max(freeze, 4);
                    Dust(at, 44, 4.6f); Ring(at, new Color(.75f, .8f, 1f, .8f), 5f, 24); Sparks(at, 20, Gold, 7f, 0);
                    break;
                case MoveEvent.GiantWarn: Flare(at, Red, 2.2f, 30); break;
                case MoveEvent.GiantEnd: Burst(at, 30, Blue, 2.6f, .08f); Ring(at, Blue, 2f, 16); break;
            }
            LabMove(kind, at, dir);
        }

        /// <summary>涙が床で弾けて、スライムが生まれる。</summary>
        public void Birth(Vector2 at)
        {
            trauma = .5f;
            flashAlpha = .15f;
            Ring(at, Blue, 2.2f, 26);
            Ring(at, Color.white, 1.2f, 16);
            Burst(at + new Vector2(0, 2), 26, new Color(.6f, .9f, 1f), 2.4f, .1f);
            Sparks(at + new Vector2(0, 3), 10, Color.white, 4f, 0);
            Flare(at + new Vector2(0, 6), Blue, 2.4f, 40);
        }

        public void Hurt(SlimeMotor motor, int amount)
        {
            var at = Center(motor);
            freeze = Mathf.Max(freeze, 4);
            trauma = 1f;
            flashAlpha = .4f;
            Ring(at, Red, 2f, 18);
            Burst(at, 16, Blue, 2.8f, .14f);
            Burst(at, 8, Red, 2.2f, .1f);
            Number(at + new Vector2(0, 14), amount, Red);
        }

        /// <summary>ヒットストップを1tick消費する。止める間は true。</summary>
        public bool Freeze()
        {
            if (freeze <= 0) return false;
            freeze--;
            return true;
        }

        public float Trauma => trauma;

        public Vector2 Shake()
        {
            float power = trauma * trauma * 8f;
            if (power < .5f) return Vector2.zero;
            return new Vector2(Mathf.Round(UnityEngine.Random.Range(-power, power)),
                Mathf.Round(UnityEngine.Random.Range(-power, power)));
        }

        static Vector2 Center(SlimeMotor m) => new Vector2((float)(m.X + m.W / 2), -(float)(m.Y + m.H / 2));

        /// <summary>固定tickごとの更新。</summary>
        public void Tick(SlimeMotor motor)
        {
            time++;
            trauma = Mathf.Max(0, trauma - .045f);
            flashAlpha = Mathf.Max(0, flashAlpha - .03f);
            if (lagHp > motor.Hp) lagHp = Mathf.Max(motor.Hp, lagHp - .6f);
            else lagHp = motor.Hp;

            var foot = new Vector2((float)(motor.X + motor.W / 2), -(float)(motor.Y + motor.H));
            if (motor.Event == SlimeEvent.Jump) Dust(foot, 7, 1f);
            if (motor.Event == SlimeEvent.Land) { Dust(foot, 24, 2.8f); trauma = Mathf.Max(trauma, .58f); Ring(foot, new Color(.5f, .8f, 1f, .6f), 1.2f, 14); }
            else if (motor.OnGround && !wasGround) Dust(foot, 5, 1f);
            wasGround = motor.OnGround;
            LabTick(motor);
            if (motor.OnGround && Math.Abs(motor.Vx) > 1.2 && time % 6 == 0) Dust(foot, 2, .6f);
            if (motor.Floating && time % 4 == 0)
                Spawn(foot + new Vector2(UnityEngine.Random.Range(-9f, 9f), 4), new Vector2(0, -.3f), new Color(.65f, .93f, 1f), 24, 1, 0, true);
            // 舞うほこり
            if (time % 7 == 0)
                Spawn(foot + new Vector2(UnityEngine.Random.Range(-200f, 200f), UnityEngine.Random.Range(-20f, 110f)),
                    new Vector2(UnityEngine.Random.Range(-.12f, .12f), UnityEngine.Random.Range(-.05f, .1f)),
                    new Color(.6f, .65f, .95f, .6f), 130, 1, 0, true);

            for (int i = particles.Count - 1; i >= 0; i--)
            {
                var p = particles[i];
                p.Life--;
                if (p.Life <= 0)
                {
                    p.R.enabled = false;
                    spare.Push(p);
                    particles[i] = particles[particles.Count - 1];
                    particles.RemoveAt(particles.Count - 1);
                    continue;
                }
                p.V.y -= p.Gravity;
                p.V *= p.Streak ? .86f : p.Heavy ? .97f : .96f;
                p.P += p.V;
                if (p.Grow > 0)
                {
                    // 衝撃の輪は、速く広がってからゆっくりになる。
                    float t = 1 - p.Life / p.Max, size = p.Grow * (1 - (1 - t) * (1 - t));
                    p.R.transform.localScale = new Vector3(size, size * p.Squash, 1);
                }
                if (p.Streak) p.R.transform.localScale = new Vector3(Mathf.Max(1, p.V.magnitude * 3.2f), p.Size, 1);
                p.R.transform.position = new Vector3(Mathf.Round(p.P.x), Mathf.Round(p.P.y), 0);
                var c = p.R.color;
                c.a = Mathf.Clamp01(p.Life / p.Max * 1.6f);
                p.R.color = c;
            }
        }

        public void Draw(Vector3 camera, Vector3 slime, Sprite pose, SlimeMotor motor, Vector3? slimeScale = null)
        {
            foreach (var (r, phase, alpha) in lamps)
            {
                var c = r.color;
                c.a = alpha + Mathf.Sin(time * .11f + phase) * .05f + Mathf.Sin(time * .37f + phase * 3) * .025f;
                r.color = c;
            }
            foreach (var (item, r) in itemGlows)
            {
                r.enabled = !item.Dead;
                if (item.Relic < 0 || item.Dead) continue;
                // 隠された遺物: 近づくと金色にほのかに光りだす
                float near = Mathf.Clamp01(1 - (float)(System.Math.Abs(world.Player.X + 6 - item.X) + System.Math.Abs(world.Player.Y + 5 - item.Y)) / 90f);
                r.color = new Color(1f, .8f, .35f, near * (.6f + .3f * Mathf.Sin(Time.time * 4)));
                r.transform.localScale = new Vector3(.35f + .4f * near, .35f + .4f * near, 1);
            }
            LabDraw(pose, slime, motor);
            slimeGlow.transform.position = slime + new Vector3(0, 6, 0);
            slimeGlow.enabled = !motor.InMachine;

            for (int i = trail.Length - 1; i > 0; i--) trail[i] = trail[i - 1];
            trail[0] = slime;
            bool fast = Math.Abs(motor.Vy) > 3.2 || (motor.Floating && Math.Abs(motor.Vx) > 1);
            for (int i = 0; i < ghosts.Length; i++)
            {
                ghosts[i].enabled = fast && !motor.InMachine;
                ghosts[i].sprite = pose;
                ghosts[i].flipX = motor.Dir < 0;
                ghosts[i].transform.position = trail[(i + 1) * 3] + new Vector3(0, 12, 0);
                ghosts[i].color = new Color(.3f, .7f, 1f, .34f - i * .07f);
            }

            float length = (float)world.TongueLength;
            tongue.enabled = tongueTip.enabled = length > 0;
            // 口: 舌を出す前にパカッと開き、飲みこむ時はさらに大きく
            float wantOpen = world.MouthOpen ? (world.Gulping ? 1f : .75f) : 0;
            mouthOpen += (wantOpen - mouthOpen) * .45f;
            bool showMouth = mouthOpen > .08f && !motor.InMachine && world.Host == null;
            mouth.enabled = mouthInner.enabled = showMouth;
            // 口と舌は、スプライトに描き込まれた口(48x32の x23〜25 / 下から1〜3ドット)に合わせる。
            // 顔の向きはスプライトの反転(motor.Dir)に従い、つぶれ・巨大化も体と同じ倍率で追う。
            // 以前は「中心から前へ3.5・高さ6割」に置いていて、前側の目を黒丸でふさぎ、顔からはみ出していた。
            var scale = slimeScale ?? Vector3.one;
            float sx = scale.x, sy = scale.y;
            int look = motor.Dir < 0 ? -1 : 1;
            float faceX = slime.x + look * .5f * sx;
            if (showMouth)
            {
                // 目(下端=足元から3)の下に収め、開くほど下と横へ広がる。
                bool wide = mouthOpen > .5f;
                float w = wide ? 5 : 3, h = wide ? 4 : 2;
                mouth.transform.position = new Vector3(faceX, slime.y + (3 - h / 2) * sy, 0);
                mouth.transform.localScale = new Vector3(w * sx, h * sy, 1);
                float ih = Mathf.Max(1, h - 2);
                mouthInner.transform.position = new Vector3(faceX, slime.y + (3 - h + 1 + ih / 2) * sy, 0);
                mouthInner.transform.localScale = new Vector3(Mathf.Max(1, w - 2) * sx, ih * sy, 1);
            }
            if (length > 0)
            {
                // 舌は口の前の端から出る(口と同じ高さ)。
                int dir = world.TongueDir;
                float x = faceX + dir * .5f * sx, y = slime.y + 1.5f * sy;
                tongue.transform.position = new Vector3(x + dir * length / 2, y, 0);
                tongue.transform.localScale = new Vector3(length, 3, 1);
                tongueTip.transform.position = new Vector3(x + dir * length, y, 0);
                tongueTip.transform.localScale = world.Gulping ? new Vector3(9, 8, 1) : new Vector3(6, 6, 1);
            }

            var screen = new Vector3(camera.x, camera.y, 0);
            edge.transform.position = screen;
            flash.transform.position = screen;
            float danger = motor.Hp <= 30 ? .08f + Mathf.Sin(time * .12f) * .05f : 0;
            flash.color = new Color(1f, .15f, .25f, Mathf.Max(flashAlpha, danger));

            float left = camera.x - PixelScreen.Width / 2f + 8, top = camera.y + PixelScreen.Height / 2f - 8;
            Bar(hpBack, left - 1, top + 1, 104, 9);
            Bar(hpLag, left, top, 102 * lagHp / SlimeMotor.MaxHp, 7);
            float width = 102f * motor.Hp / SlimeMotor.MaxHp;
            Bar(hpFill, left, top, width, 7);
            Bar(hpShine, left, top - 1, Mathf.Max(0, width - 2), 1);
            hpFill.color = motor.Hp <= 30 ? Red : Blue;
            hpBack.enabled = hpLag.enabled = hpFill.enabled = hpShine.enabled = false;
        }

        static void Bar(SpriteRenderer r, float left, float top, float width, float height)
        {
            width = Mathf.Round(width);
            r.transform.position = new Vector3(left + width / 2, top - height / 2, 0);
            r.transform.localScale = new Vector3(width, height, 1);
        }

        /// <summary>ひび割れ壁のかけら(HTML版 burst: 石の3色)。</summary>
        public void Crumble(double x, double y)
        {
            var at = new Vector2((float)x, -(float)y);
            Burst(at, 8, new Color(.27f, .29f, .38f), 2.2f, .14f);
            Burst(at, 6, new Color(.54f, .56f, .67f), 2.2f, .14f);
            Dust(at, 6, 1.6f);
        }

        void Burst(Vector2 at, int count, Color color, float speed, float gravity)
        {
            for (int i = 0; i < count; i++)
            {
                float a = UnityEngine.Random.Range(0, Mathf.PI * 2), s = UnityEngine.Random.Range(.3f, 1f) * speed;
                Spawn(at, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * s, color, UnityEngine.Random.Range(16, 34),
                    UnityEngine.Random.Range(1, 4), gravity, true);
            }
        }

        void Dust(Vector2 at, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                Spawn(at + new Vector2(side * 4, 1), new Vector2(side * UnityEngine.Random.Range(.3f, speed), UnityEngine.Random.Range(0, .5f)),
                    new Color(.7f, .72f, .86f), UnityEngine.Random.Range(12, 24), UnityEngine.Random.Range(1, 4), .01f, false);
            }
        }

        void Flare(Vector2 at, Color color, float scale, int life) => Spawn(at, Vector2.zero, color, life, scale, 0, true, glow);

        void Ring(Vector2 at, Color color, float scale, int life)
        {
            if (Spawn(at, Vector2.zero, color, life, .1f, 0, true, ring) is Particle p) p.Grow = scale;
        }

        /// <summary>流れる火花。dir が 0 なら全方向、±1 ならその向きの扇形。</summary>
        void Sparks(Vector2 at, int count, Color color, float speed, int dir)
        {
            for (int i = 0; i < count; i++)
            {
                float a = dir == 0 ? UnityEngine.Random.Range(0, Mathf.PI * 2)
                    : (dir > 0 ? 0 : Mathf.PI) + UnityEngine.Random.Range(-.9f, .9f);
                var v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * UnityEngine.Random.Range(.5f, 1f) * speed;
                if (!(Spawn(at, v, color, UnityEngine.Random.Range(10, 20), 1, 0, true) is Particle p)) continue;
                p.Streak = true;
                p.R.transform.rotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg);
            }
        }

        void Number(Vector2 at, int value, Color color)
        {
            var text = value.ToString();
            for (int n = 0; n < text.Length; n++)
            {
                int bits = Digits[text[n] - '0'];
                for (int row = 0; row < 5; row++)
                for (int col = 0; col < 3; col++)
                {
                    if ((bits >> (14 - row * 3 - col) & 1) == 0) continue;
                    var pos = at + new Vector2((n - text.Length / 2f) * 11 + col * 3, -row * 3);
                    // 先に黒い影(1枚下の層)、上に本体の色
                    if (Spawn(pos, new Vector2(0, 1.5f), new Color(0, 0, .03f, .95f), 44, 5, 0, false) is Particle shade) shade.R.sortingOrder = 15;
                    if (Spawn(pos, new Vector2(0, 1.5f), color, 44, 3, 0, false) is Particle face) face.R.sortingOrder = 16;
                }
            }
        }

        Particle Spawn(Vector2 at, Vector2 velocity, Color color, int life, float size, float gravity, bool light, Sprite sprite = null)
        {
            if (particles.Count >= 700) return null;
            var particle = spare.Count > 0 ? spare.Pop() : new Particle { R = New(dot, 14, color, false) };
            var r = particle.R;
            if (plain == null) plain = tongue.sharedMaterial;
            r.enabled = true;
            r.sortingOrder = 14;
            r.sprite = sprite != null ? sprite : dot;
            r.sharedMaterial = light ? additive : plain;
            r.color = color;
            r.transform.rotation = Quaternion.identity;
            r.transform.position = at;
            r.transform.localScale = new Vector3(size, size, 1);
            particle.P = at; particle.V = velocity; particle.Gravity = gravity;
            particle.Life = particle.Max = life; particle.Size = size; particle.Grow = 0; particle.Streak = false; particle.Squash = 1; particle.Heavy = false;
            particles.Add(particle);
            return particle;
        }

        SpriteRenderer New(Sprite sprite, int order, Color color, bool light)
        {
            var r = new GameObject("fx", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            r.transform.SetParent(transform, false);
            r.sprite = sprite;
            r.sortingOrder = order;
            r.color = color;
            if (light) r.sharedMaterial = additive;
            return r;
        }

        static Sprite MakeSprite(int width, int height, Func<int, int, Color> paint)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                texture.SetPixel(x, y, paint(x, y));
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f), 1, 0, SpriteMeshType.FullRect);
        }

        Sprite round;
        /// <summary>口に使う、ふちのくっきりした丸。</summary>
        Sprite Round()
        {
            if (round != null) return round;
            const int n = 16;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                t.SetPixel(x, y, Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(8, 8)) <= 8 ? Color.white : Color.clear);
            t.Apply();
            return round = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n);
        }
    }
}
