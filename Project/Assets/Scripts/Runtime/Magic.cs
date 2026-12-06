using System;
using System.Collections.Generic;

namespace SlimeVania
{
    // 魔法6種(Unity版で追加)。A=波動 / S=炎・↑S=雷・↓S=氷 / D=必殺 / ゲージ満タンでD長押し=超必殺。
    // 2Pの爆弾・氷・雷もここの弾と雷を使う。ボタンを押さない限り移動の数値は変わらない。
    public enum SpellKind { Wave, Fire, Thunder, Ice, Special, Ultimate, Bomb, Blast }

    /// <summary>飛んでいる魔法の弾。位置はHTML座標(下がy+)。</summary>
    public sealed class Spell
    {
        public SpellKind Kind;
        public double X, Y, Vx, Vy, R;
        public int Life, Damage, Dir;
        public bool Pierce, Dead;
        public readonly HashSet<Enemy> Hit = new HashSet<Enemy>();
        public bool HitBoss;
    }

    public sealed partial class StageWorld
    {
        public const int GaugeMax = 100, HoldForUltimate = 30;
        public readonly List<Spell> Spells = new List<Spell>();
        /// <summary>必殺のゲージ。与えたダメージと時間でたまる。</summary>
        public int Gauge { get; private set; }
        /// <summary>超必殺の長押し中の進み(0〜1)。</summary>
        /// <summary>属性の向き。0=炎 1=雷(↑) 2=氷(↓)。HUDの記号用。</summary>
        public int ElementAim { get; private set; }
        public double Charge => (double)specialHold / HoldForUltimate;
        /// <summary>演出用: 種類、始点、終点、向き。</summary>
        public event Action<SpellKind, double, double, double, double, int> Cast;

        int waveWait, elementWait, specialWait, specialHold, gaugeTick;
        public int WaveWait => waveWait;
        public int ElementWait => elementWait;
        public int SpecialWait => specialWait;
        bool holding, ultimateRunning;

        void AddGauge(int dealt)
        {
            if (!ultimateRunning) Gauge = Math.Min(GaugeMax, Gauge + Math.Max(1, (int)(dealt / 3 * Progress.MagicRate)));
        }

        void Fx(SpellKind kind, double x, double y, double tx, double ty, int dir)
        {
            // 放つ反動: スライムが少し後ろへ下がる
            double recoil = kind == SpellKind.Wave ? 1.8 : kind == SpellKind.Fire ? 1.2 : kind == SpellKind.Thunder ? 1.0
                : kind == SpellKind.Ice ? 1.2 : kind == SpellKind.Special ? 2.6 : 0;
            if (recoil > 0 && Host == null) { Player.Vx = -dir * recoil; Player.Squash(1.3, .82); }
            Cast?.Invoke(kind, x, y, tx, ty, dir);
        }

        void UpdateMagic(in SlimeButtons input)
        {
            if (waveWait > 0) waveWait--;
            if (elementWait > 0) elementWait--;
            if (specialWait > 0) specialWait--;
            if (++gaugeTick >= 30) { gaugeTick = 0; Gauge = Math.Min(GaugeMax, Gauge + 1); }
            var p = Player;
            ElementAim = input.Up ? 1 : input.Down ? 2 : 0;
            bool free = Host == null && !p.Seeping && !p.InMachine && !Plunging;
            double x = p.X + p.W / 2, y = p.Y + p.H * .5;
            int dir = p.Dir;
            if (free && input.WaveHit && waveWait == 0)
            {
                waveWait = 22;
                Spells.Add(new Spell { Kind = SpellKind.Wave, X = x + dir * 8, Y = y, Vx = dir * 4.2, R = 7, Life = 46, Damage = 10, Dir = dir });
                Fx(SpellKind.Wave, x, y, x, y, dir);
            }
            if (free && input.ElementHit && elementWait == 0)
            {
                int pick = input.ElementPick != 0 ? input.ElementPick : input.Up ? 2 : input.Down ? 3 : 1;
                if (pick == 2) { elementWait = 55; Thunder(x, y, dir, 140, 16, 6); }
                else if (pick == 3) { elementWait = 70; Ice(x, y, dir, 10, 120); }
                else
                {
                    elementWait = 40;
                    Spells.Add(new Spell { Kind = SpellKind.Fire, X = x + dir * 8, Y = y, Vx = dir * 3.1, R = 9, Life = 42, Damage = 14, Dir = dir, Pierce = true });
                    Fx(SpellKind.Fire, x, y, x, y, dir);
                }
            }
            // 必殺: 満タンでなければ押した瞬間。満タンなら長押しで超必殺、すぐ離せば必殺。
            if (free && input.SpecialHit && specialWait == 0 && !holding)
            {
                if (Gauge >= GaugeMax) { holding = true; specialHold = 0; }
                else Special(x, y, dir);
            }
            if (holding)
            {
                if (!free) { holding = false; specialHold = 0; }
                else if (!input.SpecialHeld) { holding = false; specialHold = 0; Special(x, y, dir); }
                else if (++specialHold >= HoldForUltimate) { holding = false; specialHold = 0; Ultimate(x, y, dir); }
            }
            UpdateSpells();
        }

        void Thunder(double x, double y, int dir, double reach, int damage, int bossDamage)
        {
            Enemy best = null;
            double near = reach, tx = x + dir * 70, ty = y;
            foreach (var e in Enemies)
            {
                if (e.Dead || e.Caught || !e.Hurtable) continue;
                double dx = e.X + e.W / 2 - x, dy = e.Y + e.H / 2 - y, d = Math.Sqrt(dx * dx + dy * dy);
                if (dx * dir < -12 || d >= near) continue;
                near = d; best = e;
            }
            if (best != null) { tx = best.X + best.W / 2; ty = best.Y + best.H / 2; DamageEnemy(best, damage, dir, true); }
            else if (BossHittable && Math.Abs(Boss.X + Boss.W / 2 - x) < reach && (Boss.X + Boss.W / 2 - x) * dir > -20)
            {
                tx = Boss.X + Boss.W / 2; ty = Boss.Y + Boss.H / 2;
                DamageBoss(bossDamage, dir);
            }
            Fx(SpellKind.Thunder, x, y, tx, ty, dir);
        }

        void Ice(double x, double y, int dir, int damage, int freeze)
        {
            double left = dir > 0 ? x : x - 64, top = y - 22;
            foreach (var e in Enemies)
            {
                if (e.Dead || e.Caught || !e.Hurtable || !(left < e.X + e.W && left + 64 > e.X && top < e.Y + e.H && top + 36 > e.Y)) continue;
                DamageEnemy(e, damage, dir, true);
                if (!e.Dead && e.Kind != EnemyKind.Dummy) e.Frozen = freeze;
            }
            if (BossHittable && left < Boss.X + Boss.W && left + 64 > Boss.X && top < Boss.Y + Boss.H && top + 36 > Boss.Y)
                DamageBoss(damage - 4, dir);
            Fx(SpellKind.Ice, x, y, x + dir * 64, y, dir);
        }

        void Special(double x, double y, int dir)
        {
            specialWait = 150;
            double left = dir > 0 ? x : x - 180;
            foreach (var e in Enemies)
            {
                if (e.Dead || e.Caught || !e.Hurtable || !(left < e.X + e.W && left + 180 > e.X && y - 20 < e.Y + e.H && y + 16 > e.Y)) continue;
                DamageEnemy(e, 30, dir, true);
            }
            if (BossHittable && left < Boss.X + Boss.W && left + 180 > Boss.X && y - 20 < Boss.Y + Boss.H && y + 16 > Boss.Y)
                DamageBoss(22, dir);
            Player.Armor = Math.Max(Player.Armor, 20);
            Fx(SpellKind.Special, x, y, x + dir * 180, y, dir);
        }

        void Ultimate(double x, double y, int dir)
        {
            specialWait = 150;
            ultimateRunning = true;
            foreach (var e in Enemies)
            {
                if (e.Dead || e.Caught || !e.Hurtable || Math.Abs(e.X + e.W / 2 - x) > 220 || Math.Abs(e.Y + e.H / 2 - y) > 130) continue;
                DamageEnemy(e, 60, e.X + e.W / 2 > x ? 1 : -1, true);
            }
            if (BossHittable && Math.Abs(Boss.X + Boss.W / 2 - x) < 260) DamageBoss(50, dir);
            Shots.RemoveAll(s => !s.Friend);
            ultimateRunning = false;
            Gauge = 0;
            Player.Armor = Math.Max(Player.Armor, 60);
            Fx(SpellKind.Ultimate, x, y, x, y, dir);
        }

        void UpdateSpells()
        {
            for (int i = Spells.Count - 1; i >= 0; i--)
            {
                var s = Spells[i];
                if (s.Kind == SpellKind.Bomb) s.Vy = Math.Min(6, s.Vy + .18);
                s.X += s.Vx; s.Y += s.Vy;
                bool wall = TileMap.Solid(Map.At(TileMap.Cell(s.X), TileMap.Cell(s.Y)), false);
                bool touched = false;
                foreach (var e in Enemies)
                {
                    if (e.Dead || e.Caught || !e.Hurtable || s.Hit.Contains(e)
                        || s.X + s.R < e.X || s.X - s.R > e.X + e.W || s.Y + s.R < e.Y || s.Y - s.R > e.Y + e.H) continue;
                    s.Hit.Add(e);
                    touched = true;
                    if (s.Kind != SpellKind.Bomb) DamageEnemy(e, s.Damage, s.Dir);
                    if (!s.Pierce) break;
                }
                if (!s.HitBoss && BossHittable && s.X + s.R > Boss.X && s.X - s.R < Boss.X + Boss.W && s.Y + s.R > Boss.Y && s.Y - s.R < Boss.Y + Boss.H)
                {
                    s.HitBoss = true;
                    touched = true;
                    // ボスには波動を弱める(10→6)。連打だけで倒せないように
                    if (s.Kind != SpellKind.Bomb) DamageBoss(s.Kind == SpellKind.Wave ? 6 : s.Damage, s.Dir);
                }
                if (--s.Life > 0 && !wall && !(touched && !s.Pierce)) continue;
                if (s.Kind == SpellKind.Bomb) Explode(s);
                Spells.RemoveAt(i);
            }
        }

        void Explode(Spell s)
        {
            foreach (var e in Enemies)
            {
                if (e.Dead || e.Caught || !e.Hurtable) continue;
                double dx = e.X + e.W / 2 - s.X, dy = e.Y + e.H / 2 - s.Y;
                if (Math.Sqrt(dx * dx + dy * dy) < 28 + Math.Max(e.W, e.H) / 2) DamageEnemy(e, 18, dx < 0 ? -1 : 1, true);
            }
            if (BossHittable && Math.Abs(Boss.X + Boss.W / 2 - s.X) < 28 + Boss.W / 2 && Math.Abs(Boss.Y + Boss.H / 2 - s.Y) < 28 + Boss.H / 2)
                DamageBoss(8, s.Dir);
            BlastCracked(s.X, s.Y);
            Fx(SpellKind.Blast, s.X, s.Y, s.X, s.Y, s.Dir);
        }

        void ResetMagic()
        {
            Spells.Clear();
            holding = false;
            specialHold = waveWait = elementWait = specialWait = 0;
        }
    }
}
