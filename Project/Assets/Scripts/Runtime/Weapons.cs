using System;
using System.Collections.Generic;

namespace SlimeVania
{
    /// <summary>光の柱(天空レーザー)。</summary>
    public sealed class Beam { public double X, Width; public int Time, Life; }
    /// <summary>爆発の輪(見た目用)。</summary>
    public sealed class Burst { public double X, Y, R; public int Time; }

    /// <summary>
    /// HTML版の武器 W01〜W05(weaponsUpdate)を Unity版に。武器は自動で撃ち、Lv(Progress.Arm)で強くなる。
    /// 弾は Shots(Friend)に乗せ、鉄球・光の柱・爆発は専用のリストで持つ(StageView が描く)。
    /// </summary>
    public sealed partial class StageWorld
    {
        public readonly List<(double x, double y, double r)> Orbs = new List<(double, double, double)>();
        public readonly List<Beam> Beams = new List<Beam>();
        public readonly List<Burst> Bursts = new List<Burst>();
        /// <summary>隠された遺物を拾った(番号)。</summary>
        public event Action<int> RelicFound;
        /// <summary>武器を撃った(番号)。HUDの光らせ用。</summary>
        public event Action<int> ArmFired;

        readonly int[] armWait = new int[Progress.Arms];
        readonly Dictionary<Enemy, int> orbHit = new Dictionary<Enemy, int>();
        int orbBossHit, armTick;

        /// <summary>面ごとの隠された遺物: いちばん奥(スタートから遠い)の雫を遺物にする。持っていれば普通の雫。</summary>
        public void HideRelic(int stage)
        {
            if (stage < 1 || stage > 6 || Progress.HasItem(stage - 1)) return;
            Item far = null;
            double best = -1;
            foreach (var item in Items)
            {
                if (item.Silver) continue;
                double d = Math.Abs(item.X - Map.StartX) + Math.Abs(item.Y - Map.StartY) * 1.5;
                if (d > best) { best = d; far = item; }
            }
            if (far != null) far.Relic = stage - 1;
        }

        bool PlayerBusy => Player.InMachine || Player.Hp <= 0;

        /// <summary>いちばん近い敵(ボス含む)の中心。いなければ false。</summary>
        bool NearestFoe(double range, out double tx, out double ty, Enemy skip = null)
        {
            double px = Player.X + 6, py = Player.Y + 6, best = range * range;
            tx = ty = 0;
            bool found = false;
            foreach (var e in Enemies)
            {
                if (e.Dead || !e.Hurtable || e == skip || e.FallTime > 0) continue;
                double dx = e.X + e.W / 2 - px, dy = e.Y + e.H / 2 - py, d = dx * dx + dy * dy;
                if (d < best) { best = d; tx = e.X + e.W / 2; ty = e.Y + e.H / 2; found = true; }
            }
            if (Boss != null && BossHittable)
            {
                double dx = Boss.X + Boss.W / 2 - px, dy = Boss.Y + Boss.H / 2 - py, d = dx * dx + dy * dy;
                if (d < best) { tx = Boss.X + Boss.W / 2; ty = Boss.Y + Boss.H / 2; found = true; }
            }
            return found;
        }

        void UpdateArms()
        {
            armTick++;
            Orbs.Clear();
            for (int i = Beams.Count - 1; i >= 0; i--) { var b = Beams[i]; if (++b.Time >= b.Life) Beams.RemoveAt(i); else if (b.Time % 6 == 0 && b.Time > 8) BeamHit(b); }
            for (int i = Bursts.Count - 1; i >= 0; i--) if (++Bursts[i].Time > 18) Bursts.RemoveAt(i);
            if (PlayerBusy) return;
            double px = Player.X + 6, py = Player.Y + 6;
            for (int id = 0; id < Progress.Arms; id++)
            {
                int lv = Progress.Arm(id);
                if (lv <= 0) continue;
                if (id == 1) { Orbit(lv, px, py); continue; }
                if (armWait[id] > 0) { armWait[id]--; continue; }
                switch (id)
                {
                    case 0: // 魔導ピアス: 光弾
                    {
                        if (!NearestFoe(170, out double tx, out double ty)) break;
                        armWait[id] = 46;
                        int n = lv >= 4 ? 4 : lv >= 2 ? 2 : 1;
                        double a = Math.Atan2(ty - py, tx - px);
                        for (int k = 0; k < n; k++)
                        {
                            double spread = (k - (n - 1) / 2.0) * .22;
                            Shots.Add(new Shot { X = px, Y = py - 4, Vx = Math.Cos(a + spread) * 4.2, Vy = Math.Sin(a + spread) * 4.2, R = 2,
                                Damage = 7 + lv * 2, Life = 70, Friend = true, Arm = 1, Home = lv >= 3 });
                        }
                        ArmFired?.Invoke(id);
                        break;
                    }
                    case 2: // 銀色のパチンコ球: はねる散弾
                    {
                        if (!NearestFoe(150, out double tx, out double ty)) break;
                        armWait[id] = 95;
                        int n = new[] { 3, 5, 5, 8, 8 }[lv - 1];
                        double a = Math.Atan2(ty - py, tx - px);
                        for (int k = 0; k < n; k++)
                        {
                            double spread = (k - (n - 1) / 2.0) * .16;
                            Shots.Add(new Shot { X = px, Y = py - 2, Vx = Math.Cos(a + spread) * 3.6, Vy = Math.Sin(a + spread) * 3.6, R = 1.5,
                                Damage = 5 + lv, Life = 90, Friend = true, Arm = 3, Bounce = lv >= 3 ? 3 : 2 });
                        }
                        ArmFired?.Invoke(id);
                        break;
                    }
                    case 3: // 異界のバズーカ: 爆発弾
                    {
                        if (!NearestFoe(220, out double tx, out double ty)) break;
                        armWait[id] = 150;
                        double a = Math.Atan2(ty - py, tx - px);
                        Shots.Add(new Shot { X = px, Y = py - 4, Vx = Math.Cos(a) * 3.2, Vy = Math.Sin(a) * 3.2, R = 3,
                            Damage = 16 + lv * 6, Life = 110, Friend = true, Arm = 4, Blast = 22 + lv * 5 });
                        ArmFired?.Invoke(id);
                        break;
                    }
                    case 4: // 天空レーザー: 光の柱
                    {
                        if (!NearestFoe(260, out double tx, out _)) break;
                        armWait[id] = 230;
                        int n = lv >= 5 ? 3 : 1;
                        for (int k = 0; k < n; k++)
                            Beams.Add(new Beam { X = tx + (k - (n - 1) / 2.0) * 34, Width = 8 + lv * 2, Life = 46 + lv * 6 });
                        ArmFired?.Invoke(id);
                        break;
                    }
                }
            }
        }

        /// <summary>浮遊鉄球: まわりを回り、ふれた敵にダメージ(同じ敵には少し間をあける)。</summary>
        void Orbit(int lv, double px, double py)
        {
            int n = new[] { 1, 2, 2, 3, 3 }[lv - 1];
            double radius = 24 + lv * 2, r = lv >= 5 ? 7 : 4.5;
            int damage = 5 + lv * 2;
            if (orbBossHit > 0) orbBossHit--;
            var keys = new List<Enemy>(orbHit.Keys);
            foreach (var k in keys) if (--orbHit[k] <= 0) orbHit.Remove(k);
            for (int i = 0; i < n; i++)
            {
                double a = armTick * .07 + i * Math.PI * 2 / n;
                double x = px + Math.Cos(a) * radius, y = py + Math.Sin(a) * radius * .8;
                Orbs.Add((x, y, r));
                foreach (var e in Enemies)
                {
                    if (e.Dead || !e.Hurtable || orbHit.ContainsKey(e)) continue;
                    if (x + r < e.X || x - r > e.X + e.W || y + r < e.Y || y - r > e.Y + e.H) continue;
                    DamageEnemy(e, damage, x < e.X + e.W / 2 ? 1 : -1);
                    orbHit[e] = 24;
                }
                if (Boss != null && BossHittable && orbBossHit == 0
                    && x + r > Boss.X && x - r < Boss.X + Boss.W && y + r > Boss.Y && y - r < Boss.Y + Boss.H)
                {
                    DamageBoss(damage, x < Boss.X + Boss.W / 2 ? 1 : -1);
                    orbBossHit = 24;
                }
            }
        }

        void BeamHit(Beam b)
        {
            int damage = 4 + Progress.Arm(4) * 2;
            foreach (var e in Enemies)
                if (!e.Dead && e.Hurtable && e.X + e.W > b.X - b.Width / 2 && e.X < b.X + b.Width / 2)
                    DamageEnemy(e, damage, 0);
            if (Boss != null && BossHittable && Boss.X + Boss.W > b.X - b.Width / 2 && Boss.X < b.X + b.Width / 2)
                DamageBoss(damage, 0);
        }

        /// <summary>バズーカの爆発: 半径内の敵とボスに。</summary>
        void ArmBlast(Shot s)
        {
            Bursts.Add(new Burst { X = s.X, Y = s.Y, R = s.Blast });
            foreach (var e in Enemies)
            {
                if (e.Dead || !e.Hurtable) continue;
                double dx = e.X + e.W / 2 - s.X, dy = e.Y + e.H / 2 - s.Y;
                if (dx * dx + dy * dy < s.Blast * s.Blast) DamageEnemy(e, s.Damage, dx >= 0 ? 1 : -1);
            }
            if (Boss != null && BossHittable)
            {
                double dx = Boss.X + Boss.W / 2 - s.X, dy = Boss.Y + Boss.H / 2 - s.Y, reach = s.Blast + Math.Max(Boss.W, Boss.H) / 2;
                if (dx * dx + dy * dy < reach * reach) DamageBoss(s.Damage, dx >= 0 ? 1 : -1);
            }
        }

        /// <summary>ピアスLv3〜: 近くの敵へ少しずつ曲がる。</summary>
        void ArmHome(Shot s)
        {
            double best = 120 * 120, tx = 0, ty = 0;
            bool found = false;
            foreach (var e in Enemies)
            {
                if (e.Dead || !e.Hurtable) continue;
                double dx = e.X + e.W / 2 - s.X, dy = e.Y + e.H / 2 - s.Y, d = dx * dx + dy * dy;
                if (d < best) { best = d; tx = e.X + e.W / 2; ty = e.Y + e.H / 2; found = true; }
            }
            if (!found && Boss != null && BossHittable) { tx = Boss.X + Boss.W / 2; ty = Boss.Y + Boss.H / 2; found = true; }
            if (!found) return;
            double speed = Math.Sqrt(s.Vx * s.Vx + s.Vy * s.Vy), a = Math.Atan2(s.Vy, s.Vx), want = Math.Atan2(ty - s.Y, tx - s.X);
            double turn = Math.Atan2(Math.Sin(want - a), Math.Cos(want - a));
            a += Math.Max(-.25, Math.Min(.25, turn));
            s.Vx = Math.Cos(a) * speed;
            s.Vy = Math.Sin(a) * speed;
        }
    }
}
