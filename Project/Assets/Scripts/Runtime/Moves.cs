using System;
using System.Collections.Generic;

namespace SlimeVania
{
    // Unity版で足した技。HTML版にない動きなので、使わない限り移動の数値は一切変わらない。
    //  ぱく連打の3段攻撃 / 弱った騎士へぱくで乗っ取り / 空中↓+ぱくの下攻撃
    //  →→(←←)の体当たり / Vのバックステップ / 水に入ると30秒3倍の巨大化

    public enum MoveEvent { Combo1, Combo2, Combo3, Plunge, PlungeLand, Dash, Back, Possess, Slash, Unpossess, Giant, GiantStomp, GiantWarn, GiantEnd }

    public sealed partial class StageWorld
    {
        public const int GiantTicks = 1800;

        /// <summary>技の演出用。種類、位置(HTML座標)、向き。</summary>
        public event Action<MoveEvent, double, double, int> Moved;

        /// <summary>乗っ取っている騎士。いなければ null。</summary>
        public Enemy Host { get; private set; }
        public int HostTime { get; private set; }
        public int SlashTime { get; private set; }
        public int GiantTime { get; private set; }
        public bool Plunging { get; private set; }
        public int DashTime { get; private set; }
        public int ComboCount => comboCount;

        /// <summary>見た目の大きさ。巨大化の始めと終わりは少しずつ変える。</summary>
        public double GiantScale
        {
            get
            {
                if (GiantTime <= 0) return 1;
                int done = GiantTicks - GiantTime;
                double k = Math.Min(1, Math.Min(done / 24.0, GiantTime / 30.0));
                return 1 + 2 * k;
            }
        }

        int comboCount, comboTimer, dashDir, dashCooldown, backTime, bossBump;
        bool lickHit, giantReady = true, tonguePress, slashPress;
        readonly HashSet<Enemy> dashHits = new HashSet<Enemy>();
        bool dashBoss;

        void Move(MoveEvent kind, double x, double y, int dir) => Moved?.Invoke(kind, x, y, dir);

        /// <summary>移動の前に、技の入力を読み替える。技を使わなければ入力はそのまま。</summary>
        void PrepareMoves(ref SlimeButtons input)
        {
            var p = Player;
            tonguePress = input.AttackHit;
            slashPress = false;
            if (p.Armor > 0) p.Armor--;
            if (dashCooldown > 0) dashCooldown--;
            if (!withEnemies || p.InMachine) return;

            if (Host != null)
            {
                slashPress = input.AttackHit;
                tonguePress = false;
                if (input.SplitHit) { input.SplitHit = false; EndPossess(); }
            }

            // 下攻撃: 空中で↓+ぱく
            if (input.AttackHit && input.Down && !p.OnGround && !p.Seeping && Host == null && !Plunging)
            {
                Plunging = true;
                tonguePress = false;
                p.Vx *= .3;
                Move(MoveEvent.Plunge, p.X + p.W / 2, p.Y + p.H / 2, p.Dir);
            }
            if (Plunging) { p.Vy = 6.6; input.Left = input.Right = false; }

            // 体当たり
            if (input.DashHit && DashTime == 0 && dashCooldown == 0 && !p.Seeping && !Plunging)
            {
                dashDir = input.Right ? 1 : input.Left ? -1 : p.Dir;
                p.Dir = dashDir;
                DashTime = 16;
                dashCooldown = 30;
                dashHits.Clear();
                dashBoss = false;
                p.Squash(1.4, .7);
                Move(MoveEvent.Dash, p.X + p.W / 2, p.Y + p.H, dashDir);
            }
            if (DashTime > 0)
            {
                DashTime--;
                p.Vx = dashDir * 3.8;
                p.Armor = Math.Max(p.Armor, 2);
                input.Left = input.Right = false;
            }

            // バックステップ
            if (input.BackHit && backTime == 0 && p.OnGround && !p.Seeping && DashTime == 0)
            {
                backTime = 22;
                p.Vx = -p.Dir * 3.2;
                p.Vy = -2.4;
                p.OnGround = false;
                p.Armor = Math.Max(p.Armor, 16);
                p.Squash(.8, 1.2);
                Move(MoveEvent.Back, p.X + p.W / 2, p.Y + p.H, -p.Dir);
            }
            if (backTime > 0)
            {
                backTime--;
                if (backTime > 12) input.Left = input.Right = false;
            }
        }

        /// <summary>移動の後に、技の当たりを調べる。</summary>
        void UpdateMoves(in SlimeButtons input)
        {
            if (!withEnemies) return;
            var p = Player;
            if (comboTimer > 0 && --comboTimer == 0) comboCount = 0;

            if (Plunging)
            {
                foreach (var e in Enemies)
                {
                    if (e.Dead || e.Caught || !e.Hurtable || !Overlaps(p, e.X, e.Y, e.W, e.H)) continue;
                    DamageEnemy(e, 22, p.Dir, true);
                    Bounce();
                    return;
                }
                if (BossHittable && Overlaps(p, Boss.X, Boss.Y, Boss.W, Boss.H)) { DamageBoss(18, p.Dir); Bounce(); return; }
                if (p.OnGround || p.Seeping)
                {
                    Plunging = false;
                    p.Armor = Math.Max(p.Armor, 8);
                    Quake(48, 14);
                    Move(MoveEvent.PlungeLand, p.X + p.W / 2, p.Y + p.H, p.Dir);
                }
            }

            if (DashTime > 0)
            {
                foreach (var e in Enemies)
                {
                    if (e.Dead || e.Caught || !e.Hurtable || dashHits.Contains(e)
                        || !Overlaps(p, e.X - 3, e.Y, e.W + 6, e.H)) continue;
                    dashHits.Add(e);
                    DamageEnemy(e, 6, dashDir, true);
                    if (!e.Heavy) e.Vx = dashDir * 3.4;
                }
                if (!dashBoss && BossHittable && Overlaps(p, Boss.X - 3, Boss.Y, Boss.W + 6, Boss.H))
                {
                    dashBoss = true;
                    DamageBoss(5, dashDir);
                    DashTime = 0;
                    p.Vx = -dashDir * 2;
                }
            }

            UpdateHost();
            UpdateGiant(p);
            UpdateMagic(input);
            UpdateSecond();
            UpdateSummon(input);
        }

        void Bounce()
        {
            var p = Player;
            Plunging = false;
            p.Vy = -4.6;
            p.Armor = Math.Max(p.Armor, 14);
            p.Squash(1.35, .72);
            Move(MoveEvent.PlungeLand, p.X + p.W / 2, p.Y + p.H, p.Dir);
        }

        /// <summary>足元の地面にいる敵へ、範囲ダメージ。</summary>
        void Quake(double reach, int damage)
        {
            var p = Player;
            double cx = p.X + p.W / 2, foot = p.Y + p.H;
            foreach (var e in Enemies)
            {
                if (e.Dead || e.Caught || !e.Hurtable) continue;
                if (Math.Abs(e.X + e.W / 2 - cx) > reach + e.W / 2 || Math.Abs(e.Y + e.H - foot) > 20) continue;
                DamageEnemy(e, damage, Sign(e.X + e.W / 2 - cx, p.Dir), true);
            }
            if (BossHittable && Math.Abs(Boss.X + Boss.W / 2 - cx) < reach + Boss.W / 2 && Math.Abs(Boss.Y + Boss.H - foot) < 20)
                DamageBoss(damage / 2, Sign(Boss.X + Boss.W / 2 - cx, p.Dir));
        }

        // ── ぱく連打 ──────────────────────────────

        /// <summary>ぱくを押した瞬間。連打なら2段目、3段目になる。</summary>
        int StartLick()
        {
            comboCount = comboTimer > 0 && comboCount < 3 ? comboCount + 1 : 1;
            comboTimer = 30;
            lickHit = false;
            var p = Player;
            Move(comboCount == 1 ? MoveEvent.Combo1 : comboCount == 2 ? MoveEvent.Combo2 : MoveEvent.Combo3,
                p.X + p.W / 2, p.Y + p.H * .55, p.Dir);
            return comboCount == 3 ? 24 : 9;
        }

        double LickReach => withEnemies && comboCount == 3 ? 44 : 30;

        /// <summary>伸びた舌が大きい敵とボスを打つ。1回の伸びで1度だけ。</summary>
        void LickStrike(double left, double length, double y0)
        {
            // 伸びている間(6tick目から伸び切るまで)に最初に触れたものへ1度だけ。
            if (!withEnemies || lickHit || TongueTime < 6 || TongueTime > LickReach / 4 + 1) return;
            int damage = comboCount == 3 ? 18 : 8;
            foreach (var e in Enemies)
            {
                bool small = e.Kind == EnemyKind.Rat || e.Kind == EnemyKind.Bat || e.Kind == EnemyKind.Ghost || e.Kind == EnemyKind.VBat || e.Kind == EnemyKind.Moth;
                if (e.Dead || small || e.Caught || !e.Hurtable || !(left < e.X + e.W && left + length > e.X
                    && y0 - 8 < e.Y + e.H && y0 + 8 > e.Y)) continue;
                DamageEnemy(e, damage, TongueDir);
                lickHit = true;
                if (comboCount == 3 && !e.Heavy) e.Vx = TongueDir * 3;
            }
            if (BossHittable && left < Boss.X + Boss.W && left + length > Boss.X && y0 - 8 < Boss.Y + Boss.H && y0 + 8 > Boss.Y)
            {
                DamageBoss(damage, TongueDir);
                lickHit = true;
            }
        }

        // ── 乗っ取り ──────────────────────────────

        /// <summary>弱った敵(体力半分以下・ひざつき)が舌の届く前にいれば、頭に乗って乗っ取る。</summary>
        bool TryPossess()
        {
            var p = Player;
            if (!withEnemies || GiantTime > 0) return false;
            double cx = p.X + p.W / 2;
            foreach (var e in Enemies)
            {
                if (!CanRide(e)) continue;
                double dx = e.X + e.W / 2 - cx;
                if (Math.Abs(dx) > 44 || dx * p.Dir < -10 || p.Y + p.H < e.Y - 4 || p.Y > e.Y + e.H) continue;
                Possess(e);
                return true;
            }
            return false;
        }

        /// <summary>乗れるのは地上の敵だけ。</summary>
        bool CanRide(Enemy e) =>
            Host == null && GiantTime == 0 && !e.Dead && !e.Caught
            && (e.Kind == EnemyKind.Rat || e.Kind == EnemyKind.Bars || e.Kind == EnemyKind.Knight)
            && (e.DownTime > 0 || e.Hurtable && e.Hp * 2 <= e.MaxHp);

        void Possess(Enemy e)
        {
            var p = Player;
            Host = e;
            HostTime = 720;
            e.Caught = true;
            e.DownTime = 0;
            e.Hp = e.MaxHp;
            e.Set(EnemyState.Idle);
            p.Heal(10);
            Move(MoveEvent.Possess, e.X + e.W / 2, e.Y + e.H / 2, p.Dir);
        }

        void UpdateHost()
        {
            var e = Host;
            if (e == null) return;
            var p = Player;
            e.Anim++;
            e.Dir = p.Dir;
            e.X = p.X + p.W / 2 - e.W / 2;
            e.Y = p.Y + p.H - e.H;
            if (SlashTime > 0) SlashTime--;
            if (SlashTime == 6) SmashCracked(e, p.Dir); // 振り始めの14コマ後に壁へ当たる(HTML版 hostSmash)
            if (slashPress && SlashTime == 0)
            {
                SlashTime = 20;
                e.Set(EnemyState.Attack);
                Move(MoveEvent.Slash, e.X + e.W / 2 + p.Dir * 20, e.Y + e.H * .5, p.Dir);
                double left = p.Dir > 0 ? e.X + e.W - 4 : e.X - 34, top = e.Y + 4;
                foreach (var o in Enemies)
                {
                    if (o == e || o.Dead || o.Caught || !o.Hurtable) continue;
                    if (left < o.X + o.W && left + 38 > o.X && top < o.Y + o.H && top + e.H > o.Y) DamageEnemy(o, 26, p.Dir, true);
                }
                if (BossHittable && left < Boss.X + Boss.W && left + 38 > Boss.X && top < Boss.Y + Boss.H && top + e.H > Boss.Y)
                    DamageBoss(20, p.Dir);
            }
            else if (SlashTime == 0)
            {
                var state = Math.Abs(p.Vx) > .3 ? EnemyState.Patrol : EnemyState.Idle;
                if (e.State != state) e.Set(state);
            }
            p.Armor = Math.Max(p.Armor, 1); // 鎧の中は無敵。時間が来たら外れる
            if (--HostTime <= 0) EndPossess();
        }

        void EndPossess()
        {
            var e = Host;
            if (e == null) return;
            Host = null;
            SlashTime = 0;
            e.Caught = false;
            Kill(e);
            var p = Player;
            p.Vy = -3.6;
            p.OnGround = false;
            p.Armor = Math.Max(p.Armor, 30);
            Move(MoveEvent.Unpossess, e.X + e.W / 2, e.Y + e.H / 2, p.Dir);
        }

        // ── 巨大化 ──────────────────────────────

        void UpdateGiant(SlimeMotor p)
        {
            bool wet = Map.At(TileMap.Cell(p.X + p.W / 2), TileMap.Cell(p.Y + p.H * .6)) == Tile.Water;
            if (GiantTime == 0)
            {
                if (!wet) giantReady = true;
                else if (giantReady && Host == null && !p.Seeping)
                {
                    giantReady = false;
                    GiantTime = GiantTicks;
                    p.Heal(20);
                    Move(MoveEvent.Giant, p.X + p.W / 2, p.Y + p.H, p.Dir);
                }
                return;
            }
            GiantTime--;
            p.Armor = Math.Max(p.Armor, 2);
            double scale = GiantScale, w = 12 * scale, h = 11 * scale, cx = p.X + p.W / 2, foot = p.Y + p.H;
            foreach (var e in Enemies)
            {
                if (e.Dead || e.Caught || !e.Hurtable) continue;
                if (cx - w / 2 < e.X + e.W && cx + w / 2 > e.X && foot - h < e.Y + e.H && foot > e.Y)
                    DamageEnemy(e, 40, Sign(e.X + e.W / 2 - cx, p.Dir), true);
            }
            if (bossBump > 0) bossBump--;
            if (BossHittable && bossBump == 0 && cx - w / 2 < Boss.X + Boss.W && cx + w / 2 > Boss.X && foot - h < Boss.Y + Boss.H && foot > Boss.Y)
            {
                bossBump = 30;
                DamageBoss(12, Sign(Boss.X + Boss.W / 2 - cx, p.Dir));
            }
            if (p.Event == SlimeEvent.Land || p.Event == SlimeEvent.LandSoft)
            {
                Quake(80, 28);
                Move(MoveEvent.GiantStomp, cx, foot, p.Dir);
            }
            if (GiantTime == 180) Move(MoveEvent.GiantWarn, cx, foot - h / 2, p.Dir);
            if (GiantTime == 0) Move(MoveEvent.GiantEnd, cx, foot - 6, p.Dir);
        }

        /// <summary>やられた時など。技の状態を全部戻す。</summary>
        public void ResetMoves()
        {
            if (Host != null) EndPossess();
            ResetMagic();
            Summoned = null;
            SummonWait = 0;
            Second = null;
            GiantTime = 0;
            Plunging = false;
            DashTime = backTime = comboCount = comboTimer = 0;
        }
    }
}
