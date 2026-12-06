using System;

namespace SlimeVania
{
    // ボス1「鉄仮面の番人」。HTML版の arenaCheck / bossUpdate / bossDamage / slamWave の数値。
    // Day121で追加された技(薙ぎ払い・鉄球・落石・跳躍)は BossExtra.cs。

    public enum BossState { Intro, Walk, ChargeWarn, Charge, Stun, SlamWarn, Slam, Shield, Death, SweepWarn, Sweep, FlailWarn, Flail, DebrisWarn, Debris, LeapWarn, Leap,
        Hover, Bolt, DiveWarn, Dive, Rest, ClawWarn, Claw, Wrap, PillarWarn, Pillar, SwoopWarn, Swoop, Summon }

    public enum BossCue { Start, Fight, Step, Warn, Charge, Crash, Wave, Shield, Ring, Dead, Cleared }

    public sealed partial class StageWorld
    {
        // 既定は1面の値。面ごとの値は ConfigureArena で入れる。
        int ArenaLeft = 183, ArenaX0 = 184, ArenaRight = 207, ArenaTop = 4, ArenaBottom = 12, arenaCamY;

        /// <summary>面のボス部屋とボスの種類を入れる(stageXX.json の arena / boss)。</summary>
        public void ConfigureArena(int x0, int left, int right, int row0, int row1, int camY, string boss)
        {
            (ArenaX0, ArenaLeft, ArenaRight, ArenaTop, ArenaBottom, arenaCamY) = (x0, left, right, row0, row1, camY);
            BossIndex = Array.IndexOf(new[] { "warden", "vampire", "egg", "seraph", "guardian", "reaper", "cultist" }, boss);
        }

        public const int BossMaxHp = 360;

        public Enemy Boss { get; private set; }
        public BossState BossState { get; private set; }
        public bool Cleared { get; private set; }
        public bool ArenaLocked { get; private set; }
        public double ArenaCameraX => ArenaX0 * T;
        public double ArenaCameraY => arenaCamY > 0 ? arenaCamY : ArenaTop * T - 36;
        public event Action<BossCue> BossHappened;

        double arenaTrigger = double.MaxValue, arenaTriggerY, bossSpawnX, bossSpawnY;
        int capRow, capFrom, capTo;
        int bossCycle, chargeAgain;

        void SpawnBossMark(char c, double x, double left, double floor)
        {
            if (c == 'A') { arenaTrigger = left; arenaTriggerY = floor - T; }
            if (c == 'B') { bossSpawnX = x; bossSpawnY = floor; }
        }

        void Cue(BossCue cue) => BossHappened?.Invoke(cue);

        void SetBoss(BossState state)
        {
            BossState = state;
            Boss.Time = 0;
        }

        void SetArenaWall(bool on)
        {
            ArenaLocked = on;
            if (ArenaLeft > 0)
                for (int y = ArenaTop; y <= ArenaBottom; y++) Map.Set(ArenaLeft, y, on ? Tile.Stone : Tile.Empty);
            // 縦の面は入ってきた穴をふさぐ。
            if (capRow > 0)
                for (int x = capFrom; x <= capTo; x++) Map.Set(x, capRow, on ? Tile.Stone : Tile.Empty);
        }

        /// <summary>やられたとき。ボス戦を最初からにする。</summary>
        public void ResetBoss()
        {
            if (Boss == null || Cleared) return;
            Boss = null;
            foreach (var bat in familiars) bat.Dead = true;
            familiars.Clear();
            BossAttacks.Clear();
            ResetMoves();
            Shots.Clear();
            Hazards.Clear();
            SetArenaWall(false);
        }

        void StartBoss()
        {
            Boss = new Enemy
            {
                X = bossSpawnX - 24, Y = bossSpawnY - 72, W = 48, H = 72, Hp = BossMaxHp, MaxHp = BossMaxHp,
                Heavy = true, Dir = -1
            };
            bossCycle = chargeAgain = 0;
            lastAttack = BossState.Walk;
            Hazards.Clear();
            SetBoss(BossState.Intro);
            SetArenaWall(true);
            Cue(BossCue.Start);
        }

        // 横の面は A の線を越えたら。3面は A より下へ降りたら、4面は上の床に立ったら。
        bool EnterArena()
        {
            var p = Player;
            if (ArenaRight > 0) return p.X > arenaTrigger;
            if (BossIndex == 3)
                return p.OnGround && Math.Abs(p.Y + p.H - capRow * T) < 2 && TileMap.Solid(Map.At(TileMap.Cell(p.X + 6), capRow), false);
            return p.Y > arenaTriggerY;
        }

        /// <summary>穴をふさぐ列(4面・3面)。</summary>
        public void ConfigureCap(int row, int from, int to) => (capRow, capFrom, capTo) = (row, from, to);

        void UpdateBoss()
        {
            var p = Player;
            if (Boss == null)
            {
                if (Cleared || !EnterArena()) return;
                if (BossIndex == 1) StartVampire();
                else if (BossIndex >= 2) StartNewBoss();
                else StartBoss();
                return;
            }
            var b = Boss;
            b.Anim++;
            b.Time++;
            if (b.Flash > 0) b.Flash--;
            if (BossState == BossState.Death)
            {
                if (b.Time >= 150 && !Cleared) { Cleared = true; Cue(BossCue.Cleared); }
                return;
            }
            // 黄昏の守護機は、立っているだけでも他のボスの約2倍削られたので、受けるダメージを7割にする。
            Player.DamageScale = BossIndex == 4 ? .7 : 1;
            if (BossIndex == 1) { UpdateVampire(); return; }
            if (BossIndex >= 2) { UpdateNewBoss(); return; }
            bool enraged = b.Hp < b.MaxHp * .4;
            double speed = enraged ? 1.4 : 1;
            double dx = p.X + 6 - (b.X + b.W / 2);
            switch (BossState)
            {
                case BossState.Intro:
                    if (b.Time >= 150) { SetBoss(BossState.Walk); Cue(BossCue.Fight); }
                    break;
                case BossState.Walk:
                    b.Dir = Sign(dx, b.Dir);
                    b.Vx = b.Dir * .45 * speed;
                    if (b.Time % (int)Math.Round(28 / speed) == 0) Cue(BossCue.Step);
                    if (b.Time > (enraged ? 50 : 80))
                    {
                        bossCycle++;
                        b.Vx = 0;
                        var next = PickAttack(Math.Abs(dx) < 90, enraged);
                        SetBoss(next);
                        Cue(next == BossState.Shield ? BossCue.Shield : BossCue.Warn);
                    }
                    break;
                case BossState.ChargeWarn:
                    b.Vx = 0;
                    b.Dir = Sign(dx, b.Dir);
                    if (b.Time > (int)Math.Round(44 / speed)) { SetBoss(BossState.Charge); Cue(BossCue.Charge); }
                    break;
                case BossState.Charge:
                    b.Vx = b.Dir * 3.6 * speed;
                    if (b.HitX || b.Time > 140)
                    {
                        SetBoss(BossState.Stun);
                        b.Vx = -b.Dir * 1.6;
                        Silver += 4;
                        if (enraged && chargeAgain == 0) chargeAgain = 1;
                        Cue(BossCue.Crash);
                    }
                    break;
                case BossState.Stun:
                    b.Vx *= .85;
                    if (b.Time > (enraged ? 60 : 90))
                    {
                        if (chargeAgain == 1) { chargeAgain = 2; b.Dir *= -1; SetBoss(BossState.ChargeWarn); Cue(BossCue.Warn); }
                        else { chargeAgain = 0; SetBoss(BossState.Walk); }
                    }
                    break;
                case BossState.SlamWarn:
                    b.Vx = 0;
                    if (b.Time > (int)Math.Round(40 / speed)) SetBoss(BossState.Slam);
                    break;
                case BossState.Slam:
                    if (b.Time == 8 || (enraged && b.Time == 30)) Wave(b);
                    if (b.Time > 40) SetBoss(BossState.Walk);
                    break;
                case BossState.Shield:
                    b.Vx = 0;
                    if (b.Time > 180)
                    {
                        int n = enraged ? 12 : 8;
                        for (int i = 0; i < n; i++)
                        {
                            double a = i / (double)n * 6.28;
                            Shots.Add(new Shot
                            {
                                X = b.X + b.W / 2, Y = b.Y + 30, Vx = Math.Cos(a) * 1.3, Vy = Math.Sin(a) * 1.3,
                                R = 3, Damage = 10, Life = 170, Ghost = true
                            });
                        }
                        Cue(BossCue.Ring);
                        SetBoss(BossState.Walk);
                    }
                    break;
                default:
                    ExtraAttack(b, enraged, speed, dx);
                    break;
            }
            b.Vy = Math.Min(b.Vy + .3, 6);
            MoveEnemy(b);
            KeepBossOnScreen(b);

            // 当たりは体の芯(幅28・高さ44=脚と胴)。歩きや構えの間に触れても押し返すだけで、突進の時だけ痛い。
            double cx = b.X + 10, cy = b.Y + 28, cw = b.W - 20, ch = b.H - 28;
            if (BossState != BossState.Intro && !p.Seeping && !p.InMachine && Overlaps(p, cx, cy, cw, ch))
            {
                if (p.Vy > 1 && p.Y + p.H - cy < 12)
                {
                    DamageBoss(10, p.Dir);
                    p.Vy = -4.6;
                    p.Armor = Math.Max(p.Armor, 10);
                }
                else if (BossState == BossState.Charge) p.Hurt(22, b.X + b.W / 2);
                else if (DashTime == 0 && GiantTime == 0 && Host == null) PushOut(p, cx, cw, 2);
            }
        }

        /// <summary>ボスの絵の幅(最大で中心から約80ドット)が画面の外へ出ないよう、動ける範囲を内側にする。</summary>
        const double BossMargin = 80;

        void KeepBossOnScreen(Enemy b)
        {
            double left = ArenaCameraX + BossMargin - b.W / 2, right = ArenaCameraX + 384 - BossMargin - b.W / 2;
            if (b.X < left) { b.X = left; b.HitX = true; if (b.Vx < 0) b.Vx = 0; }
            if (b.X > right) { b.X = right; b.HitX = true; if (b.Vx > 0) b.Vx = 0; }
        }

        /// <summary>重なったスライムを横へ押し出す(ダメージなし)。</summary>
        void PushOut(SlimeMotor p, double x, double w, double speed)
        {
            int side = p.X + p.W / 2 < x + w / 2 ? -1 : 1;
            p.Vx = side * Math.Max(Math.Abs(p.Vx), speed);
        }

        void Wave(Enemy b)
        {
            double x = b.X + b.W / 2 + b.Dir * 34, y = b.Y + b.H;
            foreach (int d in new[] { -1, 1 })
                Shots.Add(new Shot { X = x, Y = y - 7, Vx = d * 2.6, R = 7, Damage = 16, Life = 150 });
            Cue(BossCue.Wave);
        }

        public bool BossHittable => Boss != null && BossState != BossState.Intro && BossState != BossState.Death && !(BossIndex >= 2 && BossImmune);

        /// <summary>防御中は0.15倍、気絶中は1.5倍。</summary>
        public void DamageBoss(int damage, int dir)
        {
            if (!BossHittable || Reflected()) return;
            var b = Boss;
            if (BossIndex == 4 && Any("orb")) damage = (damage + 1) / 2;
            double rate = (BossState == BossState.Shield ? .15 : BossState == BossState.Stun ? 1.5 : 1) * Progress.AttackRate;
            int dealt = Math.Max(1, (int)Math.Floor(damage * rate + .5));
            b.Hp -= dealt;
            AddGauge(dealt);
            b.Flash = 4;
            Emit(Strike.Hit, b.X + b.W / 2 - dir * b.W * .3, b.Y + b.H * .45, dealt, dir);
            if (b.Hp > 0) return;
            b.Hp = 0;
            SetBoss(BossState.Death);
            BossMove = "DEATH";
            BossAttacks.Clear();
            foreach (var e in familiars) e.Dead = true;
            Shots.Clear();
            Emit(Strike.Kill, b.X + b.W / 2, b.Y + b.H / 2, 0, dir);
            Cue(BossCue.Dead);
        }
    }
}
