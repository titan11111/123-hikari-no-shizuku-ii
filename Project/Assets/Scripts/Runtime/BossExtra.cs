using System;
using System.Collections.Generic;

namespace SlimeVania
{
    // 番人の追加技。HTML版(Day121)の wsprPick / wsprAtk / wsprTick の数値。
    //  近い: 叩きつけ / 薙ぎ払い / がれき   遠い: 盾突進 / 鉄球投げ / がれき   HP40%以下で飛びかかりが増える
    public enum HazardKind { Rock, Ball, Claw, Scar, Pillar }

    public sealed class Hazard
    {
        public HazardKind Kind;
        public bool Ball => Kind == HazardKind.Ball;
        public bool Big, Landed;
        public double X, Y, Vx, Vy, Gravity, Floor;
        public int Time, Delay, Back;
    }

    public sealed partial class StageWorld
    {
        public readonly List<Hazard> Hazards = new List<Hazard>();
        /// <summary>鉄球・飛びかかりの着地点。予兆の印に使う。</summary>
        public double BossAim { get; private set; }
        public double SweepLeft { get; private set; }
        BossState lastAttack;

        double ArenaInnerLeft => (ArenaLeft + 1) * T;
        double ArenaInnerRight => ArenaRight * T;

        BossState PickAttack(bool near, bool enraged)
        {
            if (bossCycle % 4 == 0) return BossState.Shield;
            var list = new List<BossState>(near
                ? new[] { BossState.SlamWarn, BossState.SweepWarn, BossState.DebrisWarn, BossState.SweepWarn }
                : new[] { BossState.ChargeWarn, BossState.FlailWarn, BossState.DebrisWarn, BossState.FlailWarn });
            if (enraged) { list.Add(BossState.LeapWarn); list.Add(BossState.LeapWarn); }
            list.RemoveAll(s => s == lastAttack);
            return lastAttack = list[random.Next(list.Count)];
        }

        static double Within(double v, double min, double max) => v < min ? min : v > max ? max : v;

        void Rock(double x, int delay, bool big) =>
            Hazards.Add(new Hazard { X = x, Y = ArenaTop * T + 2, Delay = delay, Big = big });

        double AnyX() => ArenaInnerLeft + 10 + random.NextDouble() * (ArenaInnerRight - ArenaInnerLeft - 20);

        void ExtraAttack(Enemy b, bool enraged, double speed, double dx)
        {
            var p = Player;
            int t = b.Time;
            double floor = b.Y + b.H, centre = b.X + b.W / 2;
            switch (BossState)
            {
                case BossState.FlailWarn:
                {
                    b.Vx = 0;
                    int length = (int)Math.Round((enraged ? 30 : 42) / speed);
                    if (t == 1) b.Dir = Sign(dx, b.Dir);
                    if (t < length - 14) BossAim = Within(p.X + 6, ArenaInnerLeft + 10, ArenaInnerRight - 10);
                    if (t >= length)
                    {
                        double x = centre + b.Dir * 22, y = floor - 128, flight = Math.Round(44 / speed), g = .24;
                        Hazards.Add(new Hazard
                        {
                            Kind = HazardKind.Ball, X = x, Y = y, Vx = (BossAim - x) / flight,
                            Vy = (floor - 8 - y - .5 * g * flight * flight) / flight, Gravity = g, Floor = floor
                        });
                        Cue(BossCue.Charge);
                        SetBoss(BossState.Flail);
                    }
                    break;
                }
                case BossState.Flail:
                    b.Vx = 0;
                    if (!Hazards.Exists(h => h.Ball) || t > 240) SetBoss(BossState.Walk);
                    break;
                case BossState.SweepWarn:
                {
                    b.Vx = 0;
                    if (t == 1) b.Dir = Sign(dx, b.Dir);
                    SweepLeft = b.Dir > 0 ? centre : centre - 150;
                    if (t >= (int)Math.Round((enraged ? 28 : 38) / speed)) SetBoss(BossState.Sweep);
                    break;
                }
                case BossState.Sweep:
                    b.Vx = 0;
                    if (t == 3) Cue(BossCue.Wave);
                    if (t >= 3 && t <= 14 && !p.Seeping && !p.InMachine && Overlaps(p, SweepLeft, floor - 15, 150, 15))
                        p.Hurt(16, centre);
                    if (t > 30) SetBoss(BossState.Walk);
                    break;
                case BossState.DebrisWarn:
                    b.Vx = 0;
                    if (t >= (int)Math.Round((enraged ? 24 : 34) / speed)) SetBoss(BossState.Debris);
                    break;
                case BossState.Debris:
                    b.Vx = 0;
                    if (t == 6)
                    {
                        Cue(BossCue.Wave);
                        Rock(Within(p.X + 6, ArenaInnerLeft + 8, ArenaInnerRight - 8), 18, true);
                        for (int i = 1; i < (enraged ? 7 : 5); i++) Rock(AnyX(), 18 + i * 9, false);
                    }
                    if (t > 64) SetBoss(BossState.Walk);
                    break;
                case BossState.LeapWarn:
                {
                    b.Vx = 0;
                    int length = (int)Math.Round(36 / speed);
                    if (t < length - 10) BossAim = Within(p.X + 6, ArenaInnerLeft + 30, ArenaInnerRight - 30);
                    if (t >= length)
                    {
                        b.Vy = -7.4;
                        b.Vx = (BossAim - centre) / 48;
                        b.OnGround = false;
                        Cue(BossCue.Charge);
                        SetBoss(BossState.Leap);
                    }
                    break;
                }
                case BossState.Leap:
                    if (t > 6 && b.OnGround)
                    {
                        b.Vx = 0;
                        Wave(b);
                        for (int i = 0; i < 3; i++) Rock(AnyX(), 14 + i * 10, false);
                        Cue(BossCue.Crash);
                        SetBoss(BossState.Stun);
                    }
                    break;
            }
        }

        void UpdateHazards()
        {
            var b = Boss;
            if (b == null || BossState == BossState.Death) { Hazards.Clear(); return; }
            var p = Player;
            bool open = !p.Seeping && !p.InMachine;
            bool Near(Hazard h, double r) => open && Math.Sqrt((p.X + 6 - h.X) * (p.X + 6 - h.X) + (p.Y + 6 - h.Y) * (p.Y + 6 - h.Y)) < r;
            for (int i = Hazards.Count - 1; i >= 0; i--)
            {
                var h = Hazards[i];
                h.Time++;
                if (h.Kind == HazardKind.Claw)
                {
                    if (h.Time <= 4 && open && Overlaps(p, h.Back > 0 ? h.X : h.X - 54, h.Y - 22, 54, 44)) p.Hurt(14, h.X);
                    if (h.Time >= 10) Hazards.RemoveAt(i);
                    continue;
                }
                if (h.Kind == HazardKind.Scar) { if (h.Time >= 80) Hazards.RemoveAt(i); continue; }
                if (h.Kind == HazardKind.Pillar)
                {
                    int age = h.Time - h.Delay;
                    if (age >= 0 && age < 26 && open && Overlaps(p, h.X - 7, h.Floor - 96, 14, 96)) p.Hurt(14, h.X);
                    if (age >= 26) Hazards.RemoveAt(i);
                    continue;
                }
                if (h.Ball)
                {
                    if (!h.Landed)
                    {
                        h.X += h.Vx; h.Y += h.Vy; h.Vy += h.Gravity;
                        if (h.Y >= h.Floor - 8)
                        {
                            h.Y = h.Floor - 8; h.Landed = true;
                            if (Near(h, 24)) p.Hurt(14, h.X);
                            Cue(BossCue.Step);
                        }
                        else if (Near(h, 11)) p.Hurt(14, h.X);
                    }
                    else if (++h.Back > 26)
                    {
                        // 引き戻しも当たる
                        double d = b.X + b.W / 2 + b.Dir * 20 - h.X;
                        h.X += Math.Sign(d) * Math.Min(Math.Abs(d), 4.6);
                        if (open && Overlaps(p, h.X - 8, h.Y - 7, 16, 15)) p.Hurt(12, h.X);
                        if (Math.Abs(d) < 6) Hazards.RemoveAt(i);
                    }
                    continue;
                }
                if (h.Time < h.Delay) continue;
                h.Vy = Math.Min(h.Vy + .32, 7);
                h.Y += h.Vy;
                double size = h.Big ? 7 : 5;
                if (open && Overlaps(p, h.X - size, h.Y - size, size * 2, size * 2))
                {
                    p.Hurt(h.Big ? 14 : 10, h.X);
                    Hazards.RemoveAt(i);
                }
                else if (TileMap.Solid(Map.At(TileMap.Cell(h.X), TileMap.Cell(h.Y + size)), false)) Hazards.RemoveAt(i);
            }
        }
    }
}
