using System;
using System.Collections.Generic;

namespace SlimeVania
{
    // ふたりであそぶ: 黄色いしずく。HTML版 p2.js の核を移植。2台目のパッドが無ければCPU。
    public struct P2Buttons { public bool Left, Right, Down, A, AHit, BHit, XHit, YHit; }

    public sealed partial class StageWorld
    {
        public bool TwoPlayer;
        /// <summary>2台目のパッドの入力。null ならCPUが動かす。</summary>
        public P2Buttons? P2Input;
        public SlimeMotor Second { get; private set; }
        public int SecondHp { get; private set; }
        public bool SecondHuman { get; private set; }
        public int SecondAttack { get; private set; }
        public bool SecondKick { get; private set; }
        public int SecondInvincible { get; private set; }
        public int SecondCharge { get; private set; }
        public bool SecondActive => TwoPlayer && Second != null && SecondHp > 0;

        readonly List<(double x, double y, bool ground)> trail = new List<(double, double, bool)>();
        int secondDead, secondWait, secondSkill, attackDir = 1;
        bool secondWasDown, boost;

        void SpawnSecond()
        {
            Second = new SlimeMotor(Map, Player.X, Player.Y) { Platforms = Player.Platforms };
            SecondHp = 60;
            secondWait = 40;
            SecondHuman = false;
            Reunite();
        }

        /// <summary>1Pのそばへ戻す。</summary>
        void Reunite()
        {
            var b = Second;
            b.Y = Player.Y + Player.H - b.H;
            // 重ならないように横へ。壁なら反対側、どちらも壁なら1Pの位置。
            b.X = Player.X;
            foreach (double offset in new[] { -18.0 * Player.Dir, 18.0 * Player.Dir })
            {
                double x = Player.X + offset;
                bool wall = false;
                foreach (double cx in new[] { x, x + b.W - 1 })
                    foreach (double cy in new[] { b.Y, b.Y + b.H - 1 })
                        wall |= TileMap.Solid(Map.At(TileMap.Cell(cx), TileMap.Cell(cy)), false);
                if (!wall) { b.X = x; break; }
            }
            b.Vx = b.Vy = 0;
            SecondInvincible = 90;
            SecondAttack = SecondCharge = 0;
            boost = false;
            trail.Clear();
        }

        void UpdateSecond()
        {
            if (!TwoPlayer || !withEnemies) { Second = null; return; }
            if (Second == null) SpawnSecond();
            var b = Second;
            if (SecondHp <= 0)
            {
                if (--secondDead <= 0) { SecondHp = 60; Reunite(); }
                return;
            }
            b.SetCheckpoint(Player.X, Player.Y);
            double far = Math.Sqrt((b.X - Player.X) * (b.X - Player.X) + (b.Y - Player.Y) * (b.Y - Player.Y));
            if (far > 576 || b.Y > Map.Rows * TileMap.Size) Reunite();
            trail.Add((Player.X, Player.Y, Player.OnGround));
            if (trail.Count > 36) trail.RemoveAt(0);

            var pad = P2Input ?? default;
            if (P2Input == null)
            {
                var goal = trail[0];
                // 敵が近くにいれば、1Pから離れすぎない範囲で自分から間合いを詰める。
                var foe = Nearest(b.X + b.W / 2, b.Y + b.H / 2, 200);
                if (foe == null && BossHittable && Math.Abs(Boss.X - b.X) < 260) foe = Boss;
                if (foe != null && Math.Abs(foe.X - Player.X) < 220)
                    goal = (foe.X + foe.W / 2 - b.W / 2 - Math.Sign(foe.X - b.X) * (foe.W / 2 + 14), b.Y, true);
                double dx = goal.x - b.X;
                pad.Left = dx < -14;
                pad.Right = dx > 14;
                pad.AHit = b.OnGround && (goal.y < b.Y - 14 || (Math.Abs(dx) > 14 && Math.Abs(b.Vx) < .1 && trail.Count > 20));
                pad.A = !b.OnGround && b.Vy < 0;
                // 進む先がとげや穴なら、向こうに足場があればとび、無ければ止まる
                int way = pad.Right ? 1 : pad.Left ? -1 : 0;
                if (b.OnGround && way != 0 && !Footing(b.X + b.W / 2 + way * 14, b.Y + b.H))
                {
                    if (Footing(b.X + b.W / 2 + way * 44, b.Y + b.H)) pad.AHit = true;
                    else { pad.Left = pad.Right = false; pad.AHit = false; }
                }
                if (secondWait <= 0 && foe != null)
                {
                    double fx = foe.X + foe.W / 2 - (b.X + b.W / 2), gap = Math.Abs(fx) - foe.W / 2;
                    b.Dir = fx > 0 ? 1 : -1;
                    // 密着ならけり・パンチ、中くらいは氷、離れていれば雷かばくだん。
                    if (gap < 18 && Math.Abs(foe.Y + foe.H - b.Y - b.H) < 24) Melee(random.Next(2) == 0);
                    else SecondCast(gap < 54 ? 1 : random.Next(3) == 0 ? 0 : 2);
                    secondWait = 22 + random.Next(20);
                }
            }
            if (SecondInvincible > 0) SecondInvincible--;
            if (secondWait > 0) secondWait--;
            if (pad.YHit) { SecondHuman = !SecondHuman; SecondAttack = 0; }
            if (secondWait <= 0)
            {
                if (pad.BHit) { if (SecondHuman) Melee(false); else { SecondCast(0); secondWait = 28; } }
                else if (pad.XHit)
                {
                    if (SecondHuman) Melee(true);
                    else { SecondCast(secondSkill); secondSkill = (secondSkill + 1) % 3; secondWait = 28; }
                }
            }
            // ↓でためて離す(またはためてA)と高くとぶ
            bool grounded = b.OnGround, release = secondWasDown && !pad.Down;
            if (pad.Down && grounded) SecondCharge = Math.Min(20, SecondCharge + 1);
            bool charged = SecondCharge >= 20;
            bool jump = grounded && (pad.AHit || (release && charged));
            if (jump) boost = true;
            if (release && !jump) SecondCharge = 0;
            secondWasDown = pad.Down;
            var input = new SlimeButtons
            {
                Left = pad.Left && !pad.Down, Right = pad.Right && !pad.Down,
                Jump = boost || pad.A || jump, JumpHit = jump
            };
            int body = b.Hp;
            b.Step(input);
            if (b.Hp < body)
            {
                b.Heal(SlimeMotor.MaxHp);
                HurtSecond(14, b.X);
                Reunite();
                return;
            }
            if (jump)
            {
                if (charged) b.Vy *= 1.5;
                SecondCharge = 0;
            }
            if (b.Vy >= 0 && !jump) boost = false;
            b.Animate(input);

            if (SecondAttack > 0)
            {
                SecondAttack++;
                int start = SecondKick ? 9 : 3;
                if (SecondAttack == start)
                {
                    double reach = SecondKick ? 19 : 13, left = attackDir > 0 ? b.X + b.W : b.X - reach, top = b.Y - (SecondKick ? 1 : 7);
                    foreach (var e in Enemies)
                        if (!e.Dead && !e.Caught && e.Hurtable && left < e.X + e.W && left + reach > e.X && top < e.Y + e.H && top + 8 > e.Y)
                            DamageEnemy(e, SecondKick ? 22 : 10, attackDir);
                    if (BossHittable && left < Boss.X + Boss.W && left + reach > Boss.X && top < Boss.Y + Boss.H && top + 8 > Boss.Y)
                        DamageBoss(SecondKick ? 8 : 5, attackDir);
                }
                if (SecondAttack > (SecondKick ? 23 : 11)) SecondAttack = 0;
            }
            foreach (var e in Enemies)
                if (!e.Dead && !e.Caught && e.Frozen == 0 && e.Damage > 0 && Overlaps(b, e.X, e.Y, e.W, e.H)) HurtSecond(10, e.X);
            if (BossHittable && Overlaps(b, Boss.X, Boss.Y, Boss.W, Boss.H)) HurtSecond(15, Boss.X);
            foreach (var s in Shots)
                if (!s.Friend && Overlaps(b, s.X - s.R, s.Y - s.R, s.R * 2, s.R * 2)) HurtSecond(s.Damage > 0 ? s.Damage : 8, s.X);
        }

        /// <summary>その横位置の足元から3マス以内に、とげでない足場があるか。</summary>
        bool Footing(double x, double foot)
        {
            int column = TileMap.Cell(x), row = TileMap.Cell(foot + 1);
            for (int i = -1; i < 3; i++)
            {
                var t = Map.At(column, row + i);
                if (t == Tile.Spikes) return false;
                if (i >= 0 && (TileMap.Solid(t, false) || t == Tile.Ledge)) return true;
            }
            return false;
        }

        void HurtSecond(int damage, double fromX)
        {
            if (SecondInvincible > 0 || SecondHp <= 0) return;
            SecondHp = Math.Max(0, SecondHp - damage);
            SecondInvincible = 60;
            Second.Vx = Math.Sign(Second.X - fromX) * 1.8;
            Second.Vy = -2;
            if (SecondHp == 0) { secondDead = 180; SecondAttack = 0; }
        }

        Enemy Nearest(double x, double y, double reach)
        {
            Enemy best = null;
            foreach (var e in Enemies)
            {
                if (e.Dead || e.Caught || !e.Hurtable || e.Kind == EnemyKind.Dummy) continue;
                double dx = e.X + e.W / 2 - x, dy = e.Y + e.H / 2 - y, d = Math.Sqrt(dx * dx + dy * dy);
                if (d < reach) { reach = d; best = e; }
            }
            return best;
        }

        void SecondCast(int kind)
        {
            var b = Second;
            double x = b.X + b.W / 2, y = b.Y + b.H / 2;
            if (kind == 0)
                Spells.Add(new Spell { Kind = SpellKind.Bomb, X = x, Y = y, Vx = b.Dir * 2.6, Vy = -3.4, R = 3, Life = 100, Dir = b.Dir });
            else if (kind == 1) Ice(x, y, b.Dir, 12, 180);
            else Thunder(x, y, b.Dir, 190, 14, 12);
        }

        void Melee(bool kick)
        {
            if (SecondAttack > 0) return;
            SecondKick = kick;
            SecondAttack = 1;
            attackDir = Second.Dir;
            secondWait = kick ? 30 : 16;
        }

        bool SecondOn(double x, double y, double w, double h) => SecondActive && Overlaps(Second, x, y, w, h);
    }
}
