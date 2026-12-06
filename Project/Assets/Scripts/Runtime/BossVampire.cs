using System;
using System.Collections.Generic;

namespace SlimeVania
{
    // ボス2「蒼炎の吸血魔」。HTML版 vampUpdate / vPick / vAtk / vTick の数値。
    // 番人を倒すと同じ部屋に現れる(ボス連戦)。
    public sealed partial class StageWorld
    {
        public const int VampireMaxHp = 580;
        /// <summary>0=番人 1=吸血魔。やられても、たどり着いたボスから再開する。</summary>
        public int BossIndex { get; private set; }
        public string BossName => BossNames[Math.Max(0, BossIndex)];
        public double DiveX { get; private set; }
        public double DiveY { get; private set; }

        int vampireAim = 1;
        double clawX, clawY, swoopX, swoopY;
        readonly List<Enemy> familiars = new List<Enemy>();

        double VampireFloor => (ArenaBottom + 1) * T;
        double VampireLeft => ArenaX0 * T + 24;
        double VampireRight => ArenaX0 * T + 24 * T - 24 - Boss.W;

        void StartVampire()
        {
            BossIndex = 1;
            Boss = new Enemy
            {
                X = bossSpawnX - 18, Y = ArenaTop * T - 56, W = 36, H = 44, Hp = VampireMaxHp, MaxHp = VampireMaxHp,
                Heavy = true, Dir = -1
            };
            bossCycle = chargeAgain = 0;
            lastAttack = BossState.Walk;
            Hazards.Clear();
            Shots.Clear();
            familiars.Clear();
            Player.Heal(SlimeMotor.MaxHp);
            SetBoss(BossState.Intro);
            SetArenaWall(true);
            Cue(BossCue.Start);
        }

        static double Toward(double from, double to, double rate) => from + (to - from) * rate;

        BossState PickVampire(bool enraged)
        {
            var list = new List<BossState>
            {
                BossState.Bolt, BossState.DiveWarn, BossState.Wrap, BossState.PillarWarn,
                BossState.Bolt, BossState.DiveWarn, BossState.ClawWarn
            };
            if (familiars.FindAll(e => !e.Dead).Count < 2) list.Add(BossState.Summon);
            if (enraged)
                list.AddRange(new[] { BossState.SwoopWarn, BossState.SwoopWarn, BossState.PillarWarn, BossState.ClawWarn, BossState.ClawWarn });
            list.RemoveAll(s => s == lastAttack);
            return lastAttack = list[random.Next(list.Count)];
        }

        void Fire(double x, double y, double angle, double speed, int r, int damage, int life) =>
            Shots.Add(new Shot
            {
                X = x, Y = y, Vx = Math.Cos(angle) * speed, Vy = Math.Sin(angle) * speed,
                R = r, Damage = damage, Life = life, Ghost = true
            });

        void UpdateVampire()
        {
            var p = Player;
            var b = Boss;
            bool enraged = b.Hp < b.MaxHp * .4;
            double speed = enraged ? 1.35 : 1;
            double floor = VampireFloor, left = VampireLeft, right = VampireRight;
            double cx = b.X + b.W / 2, dx = p.X + 6 - cx, hover = floor - b.H - 46;
            bool rightSide = p.X + 6 < (left + right) / 2 + 20;
            int t = b.Time;
            b.Dir = BossState == BossState.Dive || BossState == BossState.Swoop ? Sign(b.Vx, b.Dir) : Sign(dx, b.Dir);
            switch (BossState)
            {
                case BossState.Intro:
                    b.Y = Toward(b.Y, hover, .03);
                    if (t >= 150) { SetBoss(BossState.Hover); Cue(BossCue.Fight); }
                    break;
                case BossState.Hover:
                {
                    double tx = Within(p.X + 6 - b.W / 2 + Math.Sin(b.Anim * .02) * 90, left, right);
                    b.X += Within((tx - b.X) * .03, -1.6, 1.6) * speed;
                    b.Y = Toward(b.Y, hover + Math.Sin(b.Anim * .05) * 10, .05);
                    if (t > (enraged ? 55 : 85))
                    {
                        var next = PickVampire(enraged);
                        SetBoss(next);
                        Cue(next == BossState.Summon || next == BossState.Bolt ? BossCue.Shield : BossCue.Warn);
                    }
                    break;
                }
                case BossState.Bolt:
                    if (t == 30 || enraged && t == 52)
                    {
                        double a = Math.Atan2(p.Y + 6 - (b.Y + 22), dx);
                        int n = enraged ? 5 : 3;
                        for (int k = 0; k < n; k++) Fire(cx, b.Y + 22, a + (k - (n - 1) / 2.0) * .2, 2.3, 4, 12, 160);
                        if (enraged && t == 52)
                            for (int k = 0; k < 10; k++) Fire(cx, b.Y + 22, k / 10.0 * 6.28, 1.3, 3, 10, 170);
                        Cue(BossCue.Ring);
                    }
                    if (t > 70) SetBoss(BossState.Hover);
                    break;
                case BossState.DiveWarn:
                    if (t == 1) { DiveX = p.X + 6; DiveY = floor - 24; }
                    b.Y -= .4;
                    if (t > (int)Math.Round(38 / speed))
                    {
                        double a = Math.Atan2(DiveY - (b.Y + b.H / 2), DiveX - cx);
                        b.Vx = Math.Cos(a) * 4.4 * speed;
                        b.Vy = Math.Sin(a) * 4.4 * speed;
                        SetBoss(BossState.Dive);
                        Cue(BossCue.Charge);
                    }
                    break;
                case BossState.Dive:
                    b.X += b.Vx;
                    b.Y += b.Vy;
                    if (b.Y + b.H >= floor || t > 60)
                    {
                        b.Y = Math.Min(b.Y, floor - b.H);
                        SetBoss(BossState.Rest);
                        Cue(BossCue.Crash);
                    }
                    break;
                case BossState.Rest:
                    b.Vx = b.Vy = 0;
                    if (t > (enraged ? 50 : 72)) SetBoss(BossState.Hover);
                    break;
                case BossState.ClawWarn:
                    if (t == 1)
                    {
                        clawX = Within(p.X + 6, left + 22, right + b.W - 22);
                        clawY = Within(p.Y + 6, floor - 110, floor - 12);
                        vampireAim = Sign(clawX - cx, b.Dir);
                    }
                    if (t >= 30) SetBoss(BossState.Claw);
                    break;
                case BossState.Claw:
                {
                    int n = enraged ? 4 : 3;
                    b.Dir = vampireAim;
                    if (t <= 8)
                    {
                        b.X = Toward(b.X, Within(clawX - b.Dir * 32 - b.W / 2, left, right), .42);
                        b.Y = Toward(b.Y, clawY - b.H / 2, .42);
                    }
                    if (t >= 8 && (t - 8) % 12 == 0 && t <= 8 + (n - 1) * 12)
                    {
                        double x = b.X + b.W / 2, y = b.Y + b.H / 2;
                        Hazards.Add(new Hazard { Kind = HazardKind.Claw, X = x, Y = y, Back = b.Dir });
                        Hazards.Add(new Hazard { Kind = HazardKind.Scar, X = Within(x + b.Dir * 42, left, right + b.W), Y = floor - 1 });
                        Cue(BossCue.Step);
                    }
                    if (t >= 8 + n * 12 + 12) SetBoss(BossState.Hover);
                    break;
                }
                case BossState.Wrap:
                    // 外套に包まって消え、反対側に現れて蒼炎を撃つ
                    if (t == 24)
                    {
                        int side = rightSide ? 1 : -1;
                        b.X = Within(p.X + 6 + side * 110 - b.W / 2, left, right);
                        b.Y = hover;
                        Cue(BossCue.Shield);
                    }
                    if (t >= 44) SetBoss(BossState.Bolt);
                    break;
                case BossState.PillarWarn:
                    if (t == 1)
                    {
                        int n = enraged ? 5 : 4;
                        double tx = Within(p.X + 6, left + 10, right + b.W - 10);
                        for (int i = 0; i < n; i++)
                            Hazards.Add(new Hazard
                            {
                                Kind = HazardKind.Pillar, X = cx + (tx - cx) * (.25 + .75 * i / (n - 1.0)), Floor = floor,
                                Delay = (int)Math.Round((26 + i * 11) / speed)
                            });
                    }
                    if (t >= (int)Math.Round(24 / speed)) SetBoss(BossState.Pillar);
                    break;
                case BossState.Pillar:
                    if (!Hazards.Exists(h => h.Kind == HazardKind.Pillar) || t > 220) SetBoss(BossState.Hover);
                    break;
                case BossState.SwoopWarn:
                    if (t == 1)
                    {
                        swoopY = Within(p.Y + 6 - b.H / 2, floor - b.H - 70, floor - b.H);
                        swoopX = rightSide ? right : left;
                    }
                    b.X = Toward(b.X, swoopX, .08);
                    b.Y = Toward(b.Y, swoopY, .1);
                    if (t >= (int)Math.Round(46 / speed))
                    {
                        b.Vx = (swoopX >= (left + right) / 2 ? -1 : 1) * 5.4 * speed;
                        SetBoss(BossState.Swoop);
                        Cue(BossCue.Charge);
                    }
                    break;
                case BossState.Swoop:
                    b.X += b.Vx;
                    if (t % 9 == 0)
                        Shots.Add(new Shot { X = b.X + b.W / 2, Y = b.Y + b.H - 6, Vy = .2, Gravity = .12, R = 3, Damage = 10, Life = 90 });
                    if (b.Vx > 0 && b.X >= right || b.Vx < 0 && b.X <= left || t > 120) { b.Vx = 0; SetBoss(BossState.Hover); }
                    break;
                case BossState.Summon:
                    if (t == 20)
                    {
                        int count = Math.Min(2, 4 - familiars.FindAll(e => !e.Dead).Count);
                        for (int k = 0; k < count; k++)
                        {
                            var bat = MakeEnemy(EnemyKind.Bat, b.X + b.W / 2 + (k == 0 ? -30 : 30), b.Y + 30);
                            bat.Y = b.Y + 10;
                            bat.Hp = bat.MaxHp = 18;
                            Enemies.Add(bat);
                            familiars.Add(bat);
                        }
                    }
                    if (t > 60) SetBoss(BossState.Hover);
                    break;
                default:
                    SetBoss(BossState.Hover);
                    break;
            }
            b.X = Within(b.X, ArenaX0 * T + 2, ArenaX0 * T + 24 * T - b.W - 2);
            b.Y = Math.Min(b.Y, floor - b.H);

            if (BossState != BossState.Intro && !p.Seeping && !p.InMachine && Overlaps(p, b.X + 4, b.Y + 4, b.W - 8, b.H - 6))
            {
                if (p.Vy > 1 && p.Y + p.H - b.Y < 10)
                {
                    DamageBoss(10, p.Dir);
                    p.Vy = -4.6;
                }
                else p.Hurt(BossState == BossState.Dive ? 20 : 14, b.X + b.W / 2);
            }
        }
    }
}
