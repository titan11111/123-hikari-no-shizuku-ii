using System;

namespace SlimeVania
{
    // 召喚(Unity版で追加)。一度乗っ取った騎士を、魔法陣から味方として呼ぶ。自動で敵を攻撃する。
    public sealed class Ally
    {
        public double X, Y, Vy;
        public readonly int W = 26, H = 38;
        public int Dir = 1, Time, Life, Attack, Anim;
        public bool Moving;
    }

    public sealed partial class StageWorld
    {
        public const int SummonTicks = 900, SummonRest = 1800, CircleTicks = 110;
        /// <summary>一度でも乗っ取ったら true。やられても残る。</summary>
        public bool CanSummon { get; private set; }
        public Ally Summoned { get; private set; }
        public int SummonWait { get; private set; }
        /// <summary>演出用: 出現(true)/帰還(false)と足元の位置。</summary>
        public event Action<bool, double, double> Summoning;

        void UpdateSummon(in SlimeButtons input)
        {
            if (Host != null) CanSummon = true;
            if (SummonWait > 0) SummonWait--;
            var p = Player;
            if (input.SummonHit && CanSummon && Summoned == null && SummonWait == 0 && Host == null && !p.InMachine && !p.Seeping)
            {
                double x = p.X + p.W / 2 + p.Dir * 34 - 13;
                bool wall = TileMap.Solid(Map.At(TileMap.Cell(x), TileMap.Cell(p.Y)), false)
                    || TileMap.Solid(Map.At(TileMap.Cell(x + 25), TileMap.Cell(p.Y)), false);
                if (wall) x = p.X + p.W / 2 - 13;
                Summoned = new Ally { X = x, Y = p.Y + p.H - 38, Dir = p.Dir, Life = SummonTicks };
                SummonWait = SummonRest;
                p.Armor = Math.Max(p.Armor, 30);
                Summoning?.Invoke(true, x + 13, p.Y + p.H);
            }
            var a = Summoned;
            if (a == null) return;
            a.Time++;
            a.Anim++;
            if (a.Time < CircleTicks) return; // 魔法陣から現れる間は動かない
            if (--a.Life <= 0) { Summoning?.Invoke(false, a.X + 13, a.Y + a.H); Summoned = null; return; }

            double cx = a.X + a.W / 2, cy = a.Y + a.H / 2, near = 200, tx = p.X + p.W / 2 - p.Dir * 26, reach = 0;
            Enemy target = null;
            bool boss = false;
            foreach (var e in Enemies)
            {
                if (e.Dead || e.Caught || !e.Hurtable || e.Kind == EnemyKind.Dummy || Math.Abs(e.Y + e.H / 2 - cy) > 60) continue;
                double d = Math.Abs(e.X + e.W / 2 - cx);
                if (d < near) { near = d; target = e; tx = e.X + e.W / 2; reach = e.W / 2 + 26; }
            }
            if (BossHittable && Math.Abs(Boss.X + Boss.W / 2 - cx) < near)
            {
                boss = true; target = null; tx = Boss.X + Boss.W / 2; reach = Boss.W / 2 + 26;
            }
            bool foe = boss || target != null;
            double dx = tx - cx;
            if (Math.Abs(dx) > 1) a.Dir = dx < 0 ? -1 : 1;
            if (a.Attack > 0) a.Attack--;
            a.Moving = a.Attack < 25 && Math.Abs(dx) > (foe ? reach - 6 : 10);
            if (a.Moving)
            {
                double next = a.X + a.Dir * 1.5;
                double edge = a.Dir > 0 ? next + a.W : next;
                if (!TileMap.Solid(Map.At(TileMap.Cell(edge), TileMap.Cell(a.Y + a.H - 4)), false)) a.X = next;
            }
            a.Vy = Math.Min(a.Vy + .26, 6);
            double foot = a.Y + a.H + a.Vy;
            var under = Map.At(TileMap.Cell(a.X + a.W / 2), TileMap.Cell(foot));
            if (TileMap.Solid(under, false) || under == Tile.Ledge) { a.Y = TileMap.Cell(foot) * TileMap.Size - a.H; a.Vy = 0; }
            else a.Y += a.Vy;
            // 離れすぎたら主人のそばへ
            if (Math.Abs(a.X - p.X) > 320 || Math.Abs(a.Y - p.Y) > 150) { a.X = p.X - 7; a.Y = p.Y + p.H - a.H; a.Vy = 0; }

            if (foe && a.Attack == 0 && Math.Abs(dx) <= reach)
            {
                a.Attack = 45;
                if (boss) DamageBoss(12, a.Dir); else DamageEnemy(target, 22, a.Dir, true);
                Move(MoveEvent.Slash, cx + a.Dir * 24, cy, a.Dir);
            }
        }
    }
}
