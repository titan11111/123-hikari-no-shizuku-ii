using System;
using System.Collections.Generic;

namespace SlimeVania
{
    // HTML版(day121)の mkEnemy / enemiesUpdate / 各AI / damageEnemy と同じ数値と順序(STAGE 01の敵だけ)。

    public enum EnemyKind { Rat, Bat, Bars, Ghost, Knight, Dummy, VBat, Book, Candle, Shade,
        Bird, Fish, Egg, Cherub, Guard, Ophan, Crawler, Moth, Sentinel, Treant, Totem, Gargoyle, Inugami }

    public enum EnemyState { Idle, Patrol, Notice, Approach, Telegraph, Attack, Recover, Disappear, Reappear, Down }

    public sealed class Enemy
    {
        public EnemyKind Kind;
        public double X, Y, W, H, Vx, Vy, Ax, Ay;
        /// <summary>当たったときに後ろへ飛ばされる速さ(毎tick減る)。</summary>
        public double Kx;
        public int Hp, MaxHp, Damage, Dir = -1, Time, Anim, Flash, DownTime, FallTime, Frozen;
        public bool Heavy, Dead, OnGround, HitX, HitUp, Hurtable = true, WasDown, Caught;
        public EnemyState State;
        /// <summary>星の輪の中心、偵察球の視線、樹人のねらう位置など。</summary>
        public double HomeX, HomeY, Scan, Aimed;
        public bool Alternate;

        public void Set(EnemyState state) { State = state; Time = 0; }
    }

    /// <summary>敵の弾(呪い格子の鉄枷)と分身のしずく。</summary>
    public sealed class Shot
    {
        public double X, Y, Vx, Vy, Gravity, R;
        public int Damage, Life;
        public bool Friend, Dead, Ghost;
        /// <summary>ゆっくり自機を追う(天使の光)。</summary>
        public bool Seek;
        public int Age;
        /// <summary>見た目の色。0=鉄・1=蒼い火・2=呪文。</summary>
        public int Tint;
        /// <summary>武器の弾(1=ピアス 3=パチンコ 4=バズーカ)。0なら普通の弾。</summary>
        public int Arm;
        /// <summary>壁で はねる残り回数(パチンコ)。</summary>
        public int Bounce;
        /// <summary>当たると爆発する半径(バズーカ)。</summary>
        public double Blast;
        /// <summary>近くの敵へ曲がっていく(ピアスLv3〜)。</summary>
        public bool Home;
    }

    public sealed partial class StageWorld
    {
        public readonly List<Enemy> Enemies = new List<Enemy>();
        public readonly List<Shot> Shots = new List<Shot>();

        readonly Random random = new Random(121);
        int chibiHp, chibiInvincible, chibiShot;

        static Enemy MakeEnemy(EnemyKind kind, double x, double y)
        {
            var (w, h, hp, damage, heavy) = kind switch
            {
                EnemyKind.Rat => (18, 12, 20, 8, false),
                EnemyKind.Bat => (16, 12, 14, 7, false),
                EnemyKind.Bars => (28, 40, 70, 10, true),
                EnemyKind.Ghost => (16, 18, 16, 6, false),
                EnemyKind.Knight => (26, 38, 150, 14, true),
                EnemyKind.VBat => (18, 14, 30, 10, false),
                EnemyKind.Book => (18, 14, 40, 8, false),
                EnemyKind.Candle => (14, 24, 48, 10, false),
                EnemyKind.Shade => (22, 18, 44, 12, false),
                EnemyKind.Bird => (16, 22, 46, 10, false),
                EnemyKind.Fish => (20, 20, 52, 12, false),
                EnemyKind.Egg => (22, 26, 90, 12, true),
                EnemyKind.Cherub => (18, 16, 60, 12, false),
                EnemyKind.Guard => (18, 30, 110, 14, true),
                EnemyKind.Ophan => (24, 24, 90, 14, true),
                EnemyKind.Crawler => (24, 14, 80, 14, true),
                EnemyKind.Moth => (20, 14, 40, 10, false),
                EnemyKind.Sentinel => (16, 16, 60, 12, false),
                EnemyKind.Treant => (24, 44, 140, 12, true),
                EnemyKind.Totem => (18, 32, 90, 10, true),
                EnemyKind.Gargoyle => (22, 22, 80, 12, true),
                EnemyKind.Inugami => (22, 16, 50, 11, false),
                _ => (14, 26, 240, 0, true)
            };
            return new Enemy
            {
                Kind = kind, X = x - w / 2.0, Y = y - h, W = w, H = h, Hp = hp, MaxHp = hp, Damage = damage, Heavy = heavy,
                State = kind == EnemyKind.Ghost || kind == EnemyKind.VBat || kind == EnemyKind.Book || kind == EnemyKind.Shade || kind == EnemyKind.Bird
                    || kind == EnemyKind.Cherub || kind == EnemyKind.Ophan || kind == EnemyKind.Moth || kind == EnemyKind.Sentinel || kind == EnemyKind.Inugami ? EnemyState.Approach
                    : kind == EnemyKind.Rat || kind == EnemyKind.Knight || kind == EnemyKind.Candle || kind == EnemyKind.Fish || kind == EnemyKind.Egg
                    || kind == EnemyKind.Guard || kind == EnemyKind.Crawler || kind == EnemyKind.Treant ? EnemyState.Patrol : EnemyState.Idle
            };
        }

        void SpawnEnemy(char c, int tx, double x, double floor)
        {
            EnemyKind kind;
            switch (c)
            {
                case 'r': kind = EnemyKind.Rat; break;
                case 'b': kind = EnemyKind.Bat; break;
                case 'x': kind = EnemyKind.Bars; break;
                case 'h': kind = EnemyKind.Ghost; break;
                case 'k': kind = EnemyKind.Knight; break;
                case 'D': kind = EnemyKind.Dummy; break;
                case 'v': kind = EnemyKind.VBat; break;
                case 'q': kind = EnemyKind.Book; break;
                case 'c': kind = EnemyKind.Candle; break;
                case 'z': kind = EnemyKind.Shade; break;
                case 'y': kind = EnemyKind.Bird; break;
                case 'n': kind = EnemyKind.Fish; break;
                case 'j': kind = EnemyKind.Egg; break;
                case 'a': kind = EnemyKind.Cherub; break;
                case 'e': kind = EnemyKind.Guard; break;
                case 'i': kind = EnemyKind.Ophan; break;
                case 'R': kind = EnemyKind.Crawler; break;
                case 'Y': kind = EnemyKind.Moth; break;
                case 'Q': kind = EnemyKind.Sentinel; break;
                case 'J': kind = EnemyKind.Treant; break;
                case 'O': kind = EnemyKind.Totem; break;
                case 'V': kind = EnemyKind.Gargoyle; break;
                case 'I': kind = EnemyKind.Inugami; break;
                default: return;
            }
            double y = floor;
            if (kind != EnemyKind.Bat && !Floats(kind))
            {
                int ty = TileMap.Cell(floor - 8);
                while (ty < Map.Rows && !TileMap.Solid(Map.At(tx, ty), false)) ty++;
                y = ty * T;
            }
            var enemy = MakeEnemy(kind, x, y);
            if (kind == EnemyKind.Bat)
            {
                int ty = TileMap.Cell(floor) - 1;
                while (ty > 0 && !TileMap.Solid(Map.At(tx, ty - 1), false)) ty--;
                enemy.Y = ty * T;
            }
            enemy.Anim = random.Next(60);
            enemy.HomeX = enemy.X;
            enemy.HomeY = enemy.Y;
            Enemies.Add(enemy);
        }

        void UpdateEnemies()
        {
            foreach (var e in Enemies)
            {
                if (e.Dead || e.Caught) continue;
                if (e.Flash > 0) e.Flash--;
                e.Anim++;
                e.Time++;
                if (e.Kind == EnemyKind.Dummy)
                {
                    if (e.FallTime > 0 && --e.FallTime == 0) { e.Hp = e.MaxHp; e.Hurtable = true; }
                    continue;
                }
                if (e.DownTime > 0)
                {
                    // ひざをついた騎士。のっとりは次の段階。時間切れで崩れる。
                    e.DownTime--;
                    Fall(e);
                    if (e.DownTime <= 0) Kill(e);
                    continue;
                }
                if (e.Frozen > 0) { e.Frozen--; continue; }
                switch (e.Kind)
                {
                    case EnemyKind.Rat: Rat(e); break;
                    case EnemyKind.Bat: Bat(e); break;
                    case EnemyKind.Bars: IronBars(e); break;
                    case EnemyKind.Ghost: Ghost(e); break;
                    case EnemyKind.Knight: Knight(e); break;
                    case EnemyKind.VBat: VBat(e); break;
                    case EnemyKind.Book: Book(e); break;
                    case EnemyKind.Candle: Candle(e); break;
                    case EnemyKind.Shade: Shade(e); break;
                    case EnemyKind.Bird: Bird(e); break;
                    case EnemyKind.Fish: Fish(e); break;
                    case EnemyKind.Egg: Egg(e); break;
                    case EnemyKind.Cherub: Cherub(e); break;
                    case EnemyKind.Guard: Guard(e); break;
                    case EnemyKind.Ophan: Ophan(e); break;
                    case EnemyKind.Crawler: Crawler(e); break;
                    case EnemyKind.Moth: Moth(e); break;
                    case EnemyKind.Sentinel: Sentinel(e); break;
                    case EnemyKind.Treant: Treant(e); break;
                    case EnemyKind.Totem: Totem(e); break;
                    case EnemyKind.Gargoyle: Gargoyle(e); break;
                    case EnemyKind.Inugami: Inugami(e); break;
                }
                Knock(e);
                Contact(e);
            }
        }

        void Knock(Enemy e)
        {
            if (Math.Abs(e.Kx) < .1) { e.Kx = 0; return; }
            double edge = e.Kx > 0 ? e.X + e.W + e.Kx : e.X + e.Kx;
            bool wall = TileMap.Solid(Map.At(TileMap.Cell(edge), TileMap.Cell(e.Y + 2)), false)
                || TileMap.Solid(Map.At(TileMap.Cell(edge), TileMap.Cell(e.Y + e.H - 2)), false);
            if (!wall) e.X += e.Kx;
            e.Kx = wall ? 0 : e.Kx * .78;
        }

        // 接触: 上から踏めば10ダメージ、それ以外は被弾。
        void Contact(Enemy e)
        {
            var p = Player;
            if (e.Damage == 0 || e.Dead) return;
            if (!p.Seeping && !p.InMachine && Overlaps(p, e.X + 2, e.Y + 2, e.W - 4, e.H - 4 + 2))
            {
                // 騎士と鉄格子は体で押し返す(無敵中でもすり抜けない)。体当たり・巨大化・乗っ取り中は除く。
                bool stomping = p.Vy > 1 && p.Y + p.H - e.Y < 9 && e.Kind != EnemyKind.Bars;
                if (e.Heavy && !stomping && DashTime == 0 && GiantTime == 0 && Host == null) PushOut(p, e.X, e.W, 1.6);
                if (p.Vy > 1 && p.Y + p.H - e.Y < 9 && e.Kind != EnemyKind.Bars)
                {
                    DamageEnemy(e, 10, p.Dir, true);
                    p.Vy = -4.2;
                    p.Squash(1.3, .75);
                }
                else p.Hurt(e.Damage, e.X + e.W / 2);
            }
            if (Chibi != null && !Merging && chibiInvincible <= 0 && Overlaps(Chibi, e.X, e.Y, e.W, e.H))
            {
                chibiInvincible = 40;
                Chibi.Vy = -2.5;
                Chibi.Vx = Math.Sign(Chibi.X - e.X) * 1.6;
                if (--chibiHp <= 0) Chibi = null;
            }
        }

        (double dx, double dy) ToPlayer(Enemy e) => (Player.X + 6 - (e.X + e.W / 2), Player.Y + Player.H - (e.Y + e.H));

        static int Sign(double v, int fallback) => v > 0 ? 1 : v < 0 ? -1 : fallback;
        static double Limit(double v, double max) => v < -max ? -max : v > max ? max : v;

        void Fall(Enemy e)
        {
            e.Vy = Math.Min(e.Vy + .26, 6);
            MoveEnemy(e);
        }

        // HTMLの moveBody(e,true)。X → Y の順、動く足場には乗らない。
        void MoveEnemy(Enemy e)
        {
            e.HitX = e.HitUp = e.OnGround = false;
            if (e.Vx != 0)
            {
                e.X += e.Vx;
                int d = e.Vx > 0 ? 1 : -1;
                int tx = TileMap.Cell(d > 0 ? e.X + e.W : e.X);
                for (int ty = TileMap.Cell(e.Y); ty <= TileMap.Cell(e.Y + e.H - .01); ty++)
                {
                    if (!TileMap.Solid(Map.At(tx, ty), false)) continue;
                    e.X = d > 0 ? tx * T - e.W : (tx + 1) * T;
                    e.Vx = 0;
                    e.HitX = true;
                    break;
                }
            }
            double bottom = e.Y + e.H;
            e.Y += e.Vy;
            int x0 = TileMap.Cell(e.X + .01), x1 = TileMap.Cell(e.X + e.W - .01);
            int row = TileMap.Cell(e.Vy >= 0 ? e.Y + e.H : e.Y);
            for (int tx = x0; tx <= x1; tx++)
            {
                var t = Map.At(tx, row);
                bool oneWay = e.Vy >= 0 && (t == Tile.Ledge || t == Tile.Harp || t == Tile.Branch) && bottom <= row * T + .01;
                if (!TileMap.Solid(t, false) && t != Tile.Wall9 && !oneWay) continue;
                if (e.Vy >= 0) { e.Y = row * T - e.H; e.OnGround = true; }
                else { e.Y = (row + 1) * T; e.HitUp = true; }
                e.Vy = 0;
                break;
            }
        }

        bool EdgeAhead(Enemy e)
        {
            var t = Map.At(TileMap.Cell(e.X + (e.Dir > 0 ? e.W + 2 : -2)), TileMap.Cell(e.Y + e.H + 2));
            return !(TileMap.Solid(t, false) || t == Tile.Ledge || t == Tile.Branch || t == Tile.Wall9);
        }

        bool WallAhead(Enemy e) =>
            TileMap.Solid(Map.At(TileMap.Cell(e.X + (e.Dir > 0 ? e.W + 2 : -2)), TileMap.Cell(e.Y + e.H - 4)), false);

        void Rat(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            bool sees = Math.Abs(dx) < 120 && Math.Abs(dy) < 28 && !Player.Seeping;
            switch (e.State)
            {
                case EnemyState.Patrol:
                    e.Vx = e.Dir * .55;
                    if (WallAhead(e) || EdgeAhead(e)) e.Dir *= -1;
                    if (sees && e.Time > 20) { e.Set(EnemyState.Notice); e.Dir = Sign(dx, e.Dir); }
                    break;
                case EnemyState.Notice:
                    e.Vx = 0;
                    if (e.Time == 1) e.Vy = -1.8;
                    if (e.Time > 16) e.Set(EnemyState.Telegraph);
                    break;
                case EnemyState.Telegraph:
                    e.Vx = 0;
                    e.Dir = Sign(dx, e.Dir);
                    if (e.Time > 22) e.Set(EnemyState.Attack);
                    break;
                case EnemyState.Attack:
                    e.Vx = e.Dir * 3;
                    if (WallAhead(e) || EdgeAhead(e) || e.Time > 42) e.Set(EnemyState.Recover);
                    break;
                case EnemyState.Recover:
                    e.Vx *= .8;
                    if (e.Time > 44) e.Set(EnemyState.Patrol);
                    break;
            }
            Fall(e);
        }

        void Bat(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            double d = Math.Sqrt(dx * dx + (dy + 8) * (dy + 8));
            switch (e.State)
            {
                case EnemyState.Idle:
                    e.Vx = e.Vy = 0;
                    if (d < 130 && e.Time > 30) e.Set(EnemyState.Notice);
                    break;
                case EnemyState.Notice:
                    e.Vy = .8;
                    if (e.Time > 14) e.Set(EnemyState.Approach);
                    break;
                case EnemyState.Approach:
                    double tx = Player.X + 6 - e.W / 2 - Math.Sign(dx) * 36, ty = Player.Y - 40;
                    e.Vx += Limit((tx - e.X) * .004, .08);
                    e.Vy += Limit((ty - e.Y) * .004, .08) + Math.Sin(e.Anim * .12) * .05;
                    e.Vx *= .96;
                    e.Vy *= .96;
                    e.Dir = Sign(dx, e.Dir);
                    if (e.Time > 80 && d < 110) e.Set(EnemyState.Telegraph);
                    break;
                case EnemyState.Telegraph:
                    e.Vx *= .85;
                    e.Vy *= .85;
                    if (e.Time == 20) { Aim(e, 3.2); e.Set(EnemyState.Attack); }
                    break;
                case EnemyState.Attack:
                    e.Vx = e.Ax;
                    e.Vy = e.Ay;
                    if (e.Time > 30 || e.HitX || e.OnGround || e.HitUp) e.Set(EnemyState.Recover);
                    break;
                case EnemyState.Recover:
                    e.Vx *= .9;
                    e.Vy = -.9;
                    if (e.Time > 40) e.Set(EnemyState.Approach);
                    break;
            }
            MoveEnemy(e);
        }

        void Aim(Enemy e, double speed)
        {
            double a = Math.Atan2(Player.Y + 6 - (e.Y + e.H / 2), Player.X + 6 - (e.X + e.W / 2));
            e.Ax = Math.Cos(a) * speed;
            e.Ay = Math.Sin(a) * speed;
        }

        void IronBars(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            double d = Math.Abs(dx);
            e.Dir = Sign(dx, e.Dir);
            switch (e.State)
            {
                case EnemyState.Idle:
                    if (d < 160 && Math.Abs(dy) < 90) e.Set(EnemyState.Notice);
                    break;
                case EnemyState.Notice:
                    if (e.Time > 10) e.Set(EnemyState.Telegraph);
                    break;
                case EnemyState.Telegraph:
                    if (e.Time > 36) e.Set(EnemyState.Attack);
                    break;
                case EnemyState.Attack:
                    if (e.Time == 1)
                        Shots.Add(new Shot
                        {
                            X = e.X + e.W / 2, Y = e.Y + 12, Vx = Limit(dx / 40, 3.4), Vy = -3.2,
                            Gravity = .15, R = 4, Damage = 10, Life = 140
                        });
                    if (e.Time > 8) e.Set(EnemyState.Recover);
                    break;
                case EnemyState.Recover:
                    if (e.Time > 80) e.Set(d < 160 ? EnemyState.Telegraph : EnemyState.Idle);
                    break;
            }
            Fall(e);
        }

        void Ghost(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            double d = Math.Sqrt(dx * dx + dy * dy);
            e.Dir = Sign(dx, e.Dir);
            switch (e.State)
            {
                case EnemyState.Approach:
                    e.Vx += (Math.Sign(dx) * .45 - e.Vx) * .05;
                    e.Vy += (Math.Sign(dy - 6) * .3 - e.Vy) * .05;
                    e.Vy += Math.Sin(e.Anim * .08) * .08;
                    if (d < 64 && e.Time > 40) e.Set(EnemyState.Telegraph);
                    break;
                case EnemyState.Telegraph:
                    e.Vx *= .9;
                    e.Vy *= .9;
                    if (e.Time > 24) { Aim(e, 2.4); e.Set(EnemyState.Attack); }
                    break;
                case EnemyState.Attack:
                    e.Vx = e.Ax;
                    e.Vy = e.Ay;
                    if (e.Time > 26) e.Set(EnemyState.Disappear);
                    break;
                case EnemyState.Disappear:
                    e.Vx *= .9;
                    e.Vy *= .9;
                    e.Hurtable = e.Time < 20;
                    if (e.Time > 56)
                    {
                        e.X = Player.X + 6 + (random.Next(2) == 0 ? -1 : 1) * (60 + random.NextDouble() * 30) - e.W / 2;
                        e.Y = Player.Y - (20 + random.NextDouble() * 20);
                        e.Hurtable = true;
                        e.Set(EnemyState.Reappear);
                    }
                    break;
                case EnemyState.Reappear:
                    e.Vx = e.Vy = 0;
                    if (e.Time > 30) e.Set(EnemyState.Approach);
                    break;
            }
            e.X += e.Vx;
            e.Y += e.Vy;
        }

        void Knight(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            double d = Math.Abs(dx);
            switch (e.State)
            {
                case EnemyState.Patrol:
                    e.Vx = e.Dir * .35;
                    if (WallAhead(e) || EdgeAhead(e)) e.Dir *= -1;
                    if (d < 150 && Math.Abs(dy) < 40) e.Set(EnemyState.Approach);
                    break;
                case EnemyState.Approach:
                    e.Dir = Sign(dx, e.Dir);
                    e.Vx = e.Dir * .5;
                    if (EdgeAhead(e) || WallAhead(e)) e.Vx = 0;
                    if (d < 46 && Math.Abs(dy) < 30) e.Set(EnemyState.Telegraph);
                    if (d > 200) e.Set(EnemyState.Patrol);
                    break;
                case EnemyState.Telegraph:
                    e.Vx = 0;
                    if (e.Time > 30) e.Set(EnemyState.Attack);
                    break;
                case EnemyState.Attack:
                    e.Vx = e.Time < 6 ? e.Dir * 1.6 : 0;
                    if (e.Time >= 4 && e.Time <= 10)
                    {
                        double left = e.Dir > 0 ? e.X + e.W - 4 : e.X - 30;
                        if (!Player.Seeping && !Player.InMachine && Overlaps(Player, left, e.Y + 4, 34, 34))
                            Player.Hurt(18, e.X + e.W / 2);
                        if (Chibi != null && Overlaps(Chibi, left, e.Y + 4, 34, 34)) Chibi = null;
                    }
                    if (e.Time > 14) e.Set(EnemyState.Recover);
                    break;
                case EnemyState.Recover:
                    e.Vx = 0;
                    if (e.Time > 48) e.Set(EnemyState.Approach);
                    break;
            }
            Fall(e);
        }

        static bool Floats(EnemyKind k) => k == EnemyKind.Ghost || k == EnemyKind.VBat || k == EnemyKind.Book || k == EnemyKind.Shade
            || k == EnemyKind.Bird || k == EnemyKind.Cherub || k == EnemyKind.Ophan || k == EnemyKind.Moth || k == EnemyKind.Sentinel
            || k == EnemyKind.Gargoyle || k == EnemyKind.Inugami;

        // ここから3〜7面の敵。数値は HTML の各AI。
        double AngleToPlayer(double x, double y) => Math.Atan2(Player.Y + 6 - y, Player.X + 6 - x);

        void Throw(double x, double y, double angle, double speed, int damage, int life, bool ghost, int tint) =>
            Fire(x, y, Math.Cos(angle) * speed, Math.Sin(angle) * speed, 0, damage, life, ghost, tint);

        // 地面を歩いて、壁と端で向きを変える。
        void Walk(Enemy e, double speed)
        {
            e.Vx = e.Dir * speed;
            if (WallAhead(e) || EdgeAhead(e)) e.Dir *= -1;
        }

        void Bird(Enemy e)
        {
            var (dx, _) = ToPlayer(e);
            e.Dir = Sign(dx, e.Dir);
            switch (e.State)
            {
                case EnemyState.Approach:
                    double tx = Player.X + 6 - e.W / 2 - Math.Sign(dx) * 70, ty = Player.Y - 60;
                    e.Vx += Limit((tx - e.X) * .005, .09);
                    e.Vy += Limit((ty - e.Y) * .005, .09) + Math.Sin(e.Anim * .09) * .05;
                    e.Vx *= .95;
                    e.Vy *= .95;
                    if (e.Time > 100 && Math.Abs(dx) < 190) e.Set(EnemyState.Telegraph);
                    break;
                case EnemyState.Telegraph:
                    e.Vx *= .85;
                    e.Vy *= .85;
                    if (e.Time == 28)
                    {
                        Throw(e.X + e.W / 2, e.Y + 8, AngleToPlayer(e.X + e.W / 2, e.Y + 8), 3.6, 11, 100, false, 0);
                        e.Set(EnemyState.Recover);
                    }
                    break;
                case EnemyState.Recover:
                    e.Vy = -.5;
                    e.Vx *= .9;
                    if (e.Time > 60) e.Set(EnemyState.Approach);
                    break;
            }
            e.X += e.Vx;
            e.Y += e.Vy;
        }

        void Fish(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            switch (e.State)
            {
                case EnemyState.Patrol:
                    Walk(e, .6);
                    if (Math.Abs(dx) < 130 && Math.Abs(dy) < 50 && e.Time > 30) { e.Set(EnemyState.Telegraph); e.Dir = Sign(dx, e.Dir); }
                    break;
                case EnemyState.Telegraph:
                    e.Vx = 0;
                    if (e.Time > 20) { e.Vy = -5.2; e.Vx = Limit(dx / 34, 2.6); e.Set(EnemyState.Attack); }
                    break;
                case EnemyState.Attack:
                    if (e.OnGround && e.Time > 4) e.Set(EnemyState.Recover);
                    break;
                case EnemyState.Recover:
                    e.Vx *= .8;
                    if (e.Time > 40) e.Set(EnemyState.Patrol);
                    break;
            }
            Fall(e);
        }

        void Egg(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            switch (e.State)
            {
                case EnemyState.Patrol:
                    Walk(e, .3);
                    if (Math.Abs(dx) < 170 && Math.Abs(dy) < 90 && e.Time > 50) { e.Set(EnemyState.Telegraph); e.Dir = Sign(dx, e.Dir); }
                    break;
                case EnemyState.Telegraph:
                    e.Vx = 0;
                    if (e.Time > 32)
                    {
                        for (int k = 0; k < 3; k++) Fire(e.X + e.W / 2, e.Y + 4, e.Dir * (1 + k * .7), -3.2, .13, 9, 160, false, 3);
                        e.Set(EnemyState.Recover);
                    }
                    break;
                case EnemyState.Recover:
                    if (e.Time > 80) e.Set(EnemyState.Patrol);
                    break;
            }
            Fall(e);
        }

        void Cherub(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            e.Dir = Sign(dx, e.Dir);
            switch (e.State)
            {
                case EnemyState.Approach:
                    double tx = Player.X + 6 - e.W / 2 - Math.Sign(dx) * 80, ty = Player.Y - 50 + Math.Sin(e.Anim * .03) * 20;
                    e.X += Limit((tx - e.X) * .015, .8);
                    e.Y += Limit((ty - e.Y) * .015, .8);
                    if (e.Time > 120 && Math.Sqrt(dx * dx + dy * dy) < 200) e.Set(EnemyState.Telegraph);
                    break;
                case EnemyState.Telegraph:
                    if (e.Time > 34)
                    {
                        Shots.Add(new Shot { X = e.X + e.W / 2, Y = e.Y + e.H / 2, Vx = Math.Sign(dx) * 1.2, R = 4, Damage = 12, Life = 220, Ghost = true, Seek = true, Tint = 3 });
                        e.Set(EnemyState.Recover);
                    }
                    break;
                case EnemyState.Recover:
                    if (e.Time > 70) e.Set(EnemyState.Approach);
                    break;
            }
        }

        void Guard(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            switch (e.State)
            {
                case EnemyState.Patrol:
                    Walk(e, .45);
                    if (Math.Abs(dx) < 120 && Math.Abs(dy) < 30) { e.Set(EnemyState.Telegraph); e.Dir = Sign(dx, e.Dir); }
                    break;
                case EnemyState.Telegraph:
                    e.Vx = 0;
                    if (e.Time > 26) e.Set(EnemyState.Attack);
                    break;
                case EnemyState.Attack:
                    e.Vx = e.Time < 8 ? e.Dir * 3 : 0;
                    if (EdgeAhead(e)) e.Vx = 0;
                    // 突き出した槍の当たり。
                    if (e.Time >= 3 && e.Time <= 10 && !Player.Seeping && !Player.InMachine
                        && Overlaps(Player, e.Dir > 0 ? e.X + e.W - 2 : e.X - 26, e.Y + 10, 28, 10)) Player.Hurt(16, e.X + e.W / 2);
                    if (e.Time > 16) e.Set(EnemyState.Recover);
                    break;
                case EnemyState.Recover:
                    e.Vx = 0;
                    if (e.Time > 44) e.Set(EnemyState.Patrol);
                    break;
            }
            Fall(e);
        }

        void Ophan(Enemy e)
        {
            e.X = e.HomeX + Math.Sin(e.Anim * .012) * 60;
            e.Y = e.HomeY + Math.Sin(e.Anim * .02) * 10;
            switch (e.State)
            {
                case EnemyState.Approach:
                    if (e.Time > 140 && Math.Abs(Player.Y - e.Y) < 180) e.Set(EnemyState.Telegraph);
                    break;
                case EnemyState.Telegraph:
                    if (e.Time > 30)
                    {
                        int count = e.Alternate ? 8 : 4;
                        e.Alternate = !e.Alternate;
                        for (int k = 0; k < count; k++) Throw(e.X + e.W / 2, e.Y + e.H / 2, (double)k / count * 6.28, 2.6, 12, 120, true, 3);
                        e.Set(EnemyState.Recover);
                    }
                    break;
                case EnemyState.Recover:
                    if (e.Time > 40) e.Set(EnemyState.Approach);
                    break;
            }
        }

        void Crawler(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            switch (e.State)
            {
                case EnemyState.Patrol:
                    Walk(e, .5);
                    if (Math.Abs(dx) < 140 && Math.Abs(dy) < 30 && e.Time > 40) { e.Set(EnemyState.Telegraph); e.Dir = Sign(dx, e.Dir); }
                    break;
                case EnemyState.Telegraph:
                    e.Vx = 0;
                    if (e.Time > 24) e.Set(EnemyState.Attack);
                    break;
                case EnemyState.Attack:
                    e.Vx = e.Dir * 3.2;
                    if (WallAhead(e) || EdgeAhead(e) || e.Time > 40) e.Set(EnemyState.Recover);
                    break;
                case EnemyState.Recover:
                    e.Vx = 0;
                    if (e.Time > 50) e.Set(EnemyState.Patrol);
                    break;
            }
            Fall(e);
        }

        void Moth(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            e.Dir = Sign(dx, e.Dir);
            e.X += Math.Sin(e.Anim * .02) * .6 + Math.Sign(dx) * .15;
            e.Y += Math.Sin(e.Anim * .05) * .4 + Math.Sign(dy - 40) * .1;
            if (e.State == EnemyState.Approach && e.Time > 150 && Math.Sqrt(dx * dx + dy * dy) < 160) e.Set(EnemyState.Telegraph);
            if (e.State == EnemyState.Telegraph && e.Time > 30)
            {
                for (int k = 0; k < 4; k++)
                    Fire(e.X + e.W / 2, e.Y + e.H / 2, random.NextDouble() * 1.6 - .8, .2 + random.NextDouble() * .6, 0, 8, 160, true, 2);
                e.Set(EnemyState.Approach);
            }
        }

        void Sentinel(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            e.Y += Math.Sin(e.Anim * .04) * .3;
            e.Scan += .02;
            double look = Math.Sin(e.Scan) * 1.2 + (dx < 0 ? Math.PI : 0);
            e.Dir = Sign(dx, e.Dir);
            if (e.State == EnemyState.Approach)
            {
                double d = Math.Atan2(dy - 6, dx) - look;
                while (d > Math.PI) d -= 6.28;
                while (d < -Math.PI) d += 6.28;
                if (Math.Abs(d) < .35 && Math.Sqrt(dx * dx + dy * dy) < 170 && e.Time > 60) e.Set(EnemyState.Telegraph);
            }
            if (e.State == EnemyState.Telegraph && e.Time > 26)
            {
                Throw(e.X + 8, e.Y + 8, AngleToPlayer(e.X + 8, e.Y + 8), 4.2, 12, 90, true, 4);
                e.Set(EnemyState.Recover);
            }
            if (e.State == EnemyState.Recover && e.Time > 60) e.Set(EnemyState.Approach);
        }

        void Treant(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            switch (e.State)
            {
                case EnemyState.Patrol:
                    Walk(e, .32);
                    if (Math.Abs(dx) < 150 && Math.Abs(dy) < 56 && e.Time > 50 && !Player.Seeping)
                    { e.Set(EnemyState.Telegraph); e.Dir = Sign(dx, e.Dir); e.Aimed = Player.X + 6; }
                    break;
                case EnemyState.Telegraph:
                    e.Vx = 0;
                    if (e.Time < 30) e.Aimed += Limit(Player.X + 6 - e.Aimed, 1.4);
                    if (e.Time > 40)
                    {
                        // 地面から突き出る根(その場に残る当たりを4つ積む)。
                        for (int k = 0; k < 4; k++)
                            Shots.Add(new Shot { X = e.Aimed, Y = Player.Y + Player.H - 4 - k * 7, R = 5, Damage = 14, Life = 40, Ghost = true, Tint = 5 });
                        e.Set(EnemyState.Attack);
                    }
                    break;
                case EnemyState.Attack:
                    e.Vx = 0;
                    if (e.Time > 30) e.Set(EnemyState.Recover);
                    break;
                case EnemyState.Recover:
                    e.Vx = 0;
                    if (e.Time > 60) e.Set(EnemyState.Patrol);
                    break;
            }
            Fall(e);
        }

        // 待機は Idle。
        void Totem(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            e.Vx = 0;
            if (e.State != EnemyState.Idle && e.State != EnemyState.Telegraph) e.Set(EnemyState.Idle);
            if (e.State == EnemyState.Idle && e.Time > 100 && Math.Abs(dx) < 210 && Math.Abs(dy) < 100) e.Set(EnemyState.Telegraph);
            if (e.State == EnemyState.Telegraph)
            {
                e.Dir = Sign(dx, e.Dir);
                for (int i = 0; i < 3; i++)
                    if (e.Time == 30 + i * 8)
                    {
                        double sx = e.X + e.W / 2 + e.Dir * 7, sy = e.Y + e.H - 27 + i * 10;
                        Throw(sx, sy, AngleToPlayer(sx, sy), 1.9, 10, 160, false, 4);
                    }
                if (e.Time > 60) e.Set(EnemyState.Idle);
            }
            Fall(e);
        }

        // 止まり木=Idle、目覚め=Notice、浮遊=Approach、急降下=Attack。
        void Gargoyle(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            bool Blocked() =>
                TileMap.Solid(Map.At(TileMap.Cell(e.X), TileMap.Cell(e.Y)), false) || TileMap.Solid(Map.At(TileMap.Cell(e.X + e.W - 1), TileMap.Cell(e.Y)), false)
                || TileMap.Solid(Map.At(TileMap.Cell(e.X), TileMap.Cell(e.Y + e.H - 1)), false)
                || TileMap.Solid(Map.At(TileMap.Cell(e.X + e.W - 1), TileMap.Cell(e.Y + e.H - 1)), false);
            switch (e.State)
            {
                case EnemyState.Idle:
                    e.Vx = e.Vy = 0;
                    if (Math.Sqrt(dx * dx + dy * dy) < 120 && e.Time > 30) e.Set(EnemyState.Notice);
                    break;
                case EnemyState.Notice:
                    if (e.Time > 26) e.Set(EnemyState.Approach);
                    break;
                case EnemyState.Approach:
                    double tx = Player.X + 6 - e.W / 2 - Sign(dx, 1) * 52, ty = Player.Y - 58, ox = e.X, oy = e.Y;
                    e.X += Limit((tx - e.X) * .03, 1.4);
                    e.Y += Limit((ty - e.Y) * .04, 1.2);
                    if (Blocked()) { e.X = ox; e.Y = oy - .6; }
                    e.Dir = Sign(dx, e.Dir);
                    if (e.Time > 80) e.Set(EnemyState.Telegraph);
                    break;
                case EnemyState.Telegraph:
                    e.Y -= .3;
                    if (e.Time > 20) { Aim(e, 3.6); e.Set(EnemyState.Attack); }
                    break;
                case EnemyState.Attack:
                    e.X += e.Ax;
                    e.Y += e.Ay;
                    if (Blocked()) { e.X -= e.Ax; e.Y -= e.Ay; e.Set(EnemyState.Approach); }
                    else if (e.Time > 40) e.Set(EnemyState.Approach);
                    break;
            }
        }

        // 突進(LUNGE)は Attack。
        void Inugami(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            switch (e.State)
            {
                case EnemyState.Approach:
                    e.Dir = Sign(dx, e.Dir);
                    e.X += Limit(dx * .01, .7);
                    e.Y += Limit((dy - 8) * .012, .6) + Math.Sin(e.Anim * .07) * .3;
                    if (Math.Sqrt(dx * dx + dy * dy) < 110 && e.Time > 60) e.Set(EnemyState.Telegraph);
                    break;
                case EnemyState.Telegraph:
                    e.X -= e.Dir * .3;
                    if (e.Time > 28) { Aim(e, 4.4); e.Dir = Sign(e.Ax, e.Dir); e.Set(EnemyState.Attack); }
                    break;
                case EnemyState.Attack:
                    e.X += e.Ax;
                    e.Y += e.Ay;
                    e.Ax *= .97;
                    e.Ay *= .97;
                    if (e.Time > 34) e.Set(EnemyState.Recover);
                    break;
                case EnemyState.Recover:
                    e.Y += Math.Sin(e.Anim * .07) * .3;
                    if (e.Time > 40) e.Set(EnemyState.Approach);
                    break;
            }
            e.X = Math.Max(16, Math.Min(Map.Columns * T - 40, e.X));
            e.Y = Math.Max(36, Math.Min(Map.Rows * T - 60, e.Y));
        }

        // ここから2面の敵。数値は HTML の vbatAI / bookAI / candleAI / shadeAI。
        void Fire(double x, double y, double vx, double vy, double gravity, int damage, int life, bool ghost, int tint) =>
            Shots.Add(new Shot { X = x, Y = y, Vx = vx, Vy = vy, Gravity = gravity, R = 3, Damage = damage, Life = life, Ghost = ghost, Tint = tint });

        void VBat(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            double d = Math.Sqrt(dx * dx + (dy + 8) * (dy + 8));
            e.Dir = Sign(dx, e.Dir);
            switch (e.State)
            {
                case EnemyState.Approach:
                    double tx = Player.X + 6 - e.W / 2 - Math.Sign(dx) * 60, ty = Player.Y - 54;
                    e.Vx += Limit((tx - e.X) * .005, .1);
                    e.Vy += Limit((ty - e.Y) * .005, .1) + Math.Sin(e.Anim * .1) * .06;
                    e.Vx *= .95;
                    e.Vy *= .95;
                    if (e.Time > 90 && d < 170) e.Set(EnemyState.Telegraph);
                    break;
                case EnemyState.Telegraph:
                    e.Vx *= .85;
                    e.Vy *= .85;
                    if (e.Time == 24)
                    {
                        double a = Math.Atan2(Player.Y + 6 - (e.Y + e.H / 2), Player.X + 6 - (e.X + e.W / 2));
                        foreach (double da in new[] { -.22, 0, .22 })
                            Fire(e.X + e.W / 2, e.Y + e.H / 2, Math.Cos(a + da) * 2.1, Math.Sin(a + da) * 2.1, 0, 9, 120, true, 1);
                        e.Set(EnemyState.Recover);
                    }
                    break;
                case EnemyState.Recover:
                    e.Vy = -.6;
                    e.Vx *= .9;
                    if (e.Time > 50) e.Set(EnemyState.Approach);
                    break;
            }
            e.X += e.Vx;
            e.Y += e.Vy;
        }

        void Book(Enemy e)
        {
            var (dx, _) = ToPlayer(e);
            e.Dir = Sign(dx, e.Dir);
            void Rune() => Fire(e.X + e.W / 2, e.Y + e.H / 2, e.Ax, e.Ay, 0, 8, 110, true, 2);
            switch (e.State)
            {
                case EnemyState.Approach:
                    double tx = Player.X + 6 - e.W / 2 - Math.Sign(dx) * 96, ty = Player.Y - 30 + Math.Sin(e.Anim * .04) * 14;
                    e.X += Limit((tx - e.X) * .02, .7);
                    e.Y += Limit((ty - e.Y) * .02, .6);
                    if (e.Time > 110 && Math.Abs(dx) < 200) e.Set(EnemyState.Telegraph);
                    break;
                case EnemyState.Telegraph:
                    if (e.Time > 34) { Aim(e, 2.6); Rune(); e.Set(EnemyState.Recover); }
                    break;
                case EnemyState.Recover:
                    if (e.Time == 8 || e.Time == 16) Rune();
                    if (e.Time > 60) e.Set(EnemyState.Approach);
                    break;
            }
        }

        void Candle(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            switch (e.State)
            {
                case EnemyState.Patrol:
                    e.Vx = e.Dir * .4;
                    if (WallAhead(e) || EdgeAhead(e)) e.Dir *= -1;
                    if (Math.Abs(dx) < 150 && Math.Abs(dy) < 60 && e.Time > 40) { e.Set(EnemyState.Telegraph); e.Dir = Sign(dx, e.Dir); }
                    break;
                case EnemyState.Telegraph:
                    e.Vx = 0;
                    if (e.Time > 30)
                    {
                        Fire(e.X + e.W / 2, e.Y, Limit(dx / 42, 2.6), -3.4, .16, 10, 150, false, 1);
                        e.Set(EnemyState.Recover);
                    }
                    break;
                case EnemyState.Recover:
                    if (e.Time > 70) e.Set(EnemyState.Patrol);
                    break;
            }
            Fall(e);
        }

        void Shade(Enemy e)
        {
            var (dx, dy) = ToPlayer(e);
            double d = Math.Sqrt(dx * dx + dy * dy);
            e.Dir = Sign(dx, e.Dir);
            switch (e.State)
            {
                case EnemyState.Approach:
                    e.Vx += (Math.Sign(dx) * .7 - e.Vx) * .04;
                    e.Vy += (Math.Sign(dy - 40) * .5 - e.Vy) * .04;
                    if (d < 120 && e.Time > 60) e.Set(EnemyState.Telegraph);
                    break;
                case EnemyState.Telegraph:
                    e.Vx *= .88;
                    e.Vy *= .88;
                    if (e.Time > 26) { Aim(e, 3.4); e.Set(EnemyState.Attack); }
                    break;
                case EnemyState.Attack:
                    e.Vx = e.Ax;
                    e.Vy = e.Ay;
                    if (e.Time > 28) e.Set(EnemyState.Recover);
                    break;
                case EnemyState.Recover:
                    e.Vx *= .9;
                    e.Vy += (-1 - e.Vy) * .1;
                    if (e.Time > 50) e.Set(EnemyState.Approach);
                    break;
            }
            e.X += e.Vx;
            e.Y += e.Vy;
        }

        /// <summary>敵へのダメージ。検証からも呼べる。</summary>
        public void DamageEnemy(Enemy e, int damage, int dir, bool stomp = false)
        {
            if (e.Dead || e.DownTime > 0 || !e.Hurtable) return;
            double rate = Progress.AttackRate;
            if (e.Kind == EnemyKind.Knight)
            {
                bool open = e.State == EnemyState.Recover || e.State == EnemyState.Telegraph || e.State == EnemyState.Attack;
                if (!open && dir == -e.Dir && !stomp) rate = .25; // 正面の盾
                if (e.State == EnemyState.Recover) rate *= 1.5;
            }
            int dealt = Math.Max(1, (int)Math.Floor(damage * rate + .5));
            e.Hp -= dealt;
            AddGauge(dealt);
            Emit(Strike.Hit, e.X + e.W / 2, e.Y + e.H / 2, dealt, dir);
            e.Flash = 6;
            // ノックバック: 強い攻撃ほど遠くへ。重い敵は少しだけ。
            if (e.Kind != EnemyKind.Dummy && e.Kind != EnemyKind.Bars) e.Kx = dir * Math.Min(5.5, 2.4 + dealt * .07) * (e.Heavy ? .45 : 1);
            if (!e.Heavy)
            {
                e.Vx += dir * 1.1;
                if (e.Kind != EnemyKind.Bat && !Floats(e.Kind)) e.Vy = Math.Min(e.Vy, -1.4);
            }
            if (e.Hp > 0) return;
            if (e.Kind == EnemyKind.Dummy) { e.Hp = 0; e.FallTime = 70; e.Hurtable = false; return; }
            if (e.Kind == EnemyKind.Knight && !e.WasDown)
            {
                e.WasDown = true;
                e.DownTime = 420;
                e.Hp = 1;
                e.Set(EnemyState.Down);
                e.Hurtable = false;
                return;
            }
            Kill(e);
        }

        void Kill(Enemy e)
        {
            e.Dead = true;
            Emit(Strike.Kill, e.X + e.W / 2, e.Y + e.H / 2, 0, e.Dir);
            DropLoot(e);
            Silver += 5 * (e.Kind == EnemyKind.Knight ? 6 : e.Kind == EnemyKind.Bars ? 4 : 1); // 落ちる銀貨は直接加算
            Happened?.Invoke(WorldEvent.Coin);
        }

        // 分身は近くの敵へしずくを撃つ。
        void ChibiAttack()
        {
            if (Chibi == null || Merging) return;
            if (chibiInvincible > 0) chibiInvincible--;
            if (--chibiShot > 0) return;
            chibiShot = 70;
            Enemy best = null;
            double near = 110;
            foreach (var e in Enemies)
            {
                if (e.Dead || !e.Hurtable) continue;
                double d = Math.Abs(e.X + e.W / 2 - Chibi.X) + Math.Abs(e.Y + e.H / 2 - Chibi.Y);
                if (d < near) { near = d; best = e; }
            }
            if (best == null) return;
            double a = Math.Atan2(best.Y + best.H / 2 - (Chibi.Y + 4), best.X + best.W / 2 - (Chibi.X + 4));
            Shots.Add(new Shot
            {
                X = Chibi.X + 4, Y = Chibi.Y + 3, Vx = Math.Cos(a) * 3.4, Vy = Math.Sin(a) * 3.4,
                R = 2, Damage = 6, Life = 60, Friend = true
            });
        }

        void UpdateShots()
        {
            for (int i = Shots.Count - 1; i >= 0; i--)
            {
                if (i >= Shots.Count) continue;
                var s = Shots[i];
                s.Vy += s.Gravity;
                if (s.Seek && ++s.Age % 4 == 0)
                {
                    double a = Math.Atan2(Player.Y + 6 - s.Y, Player.X + 6 - s.X);
                    s.Vx += Math.Cos(a) * .12;
                    s.Vy += Math.Sin(a) * .12;
                    double speed = Math.Sqrt(s.Vx * s.Vx + s.Vy * s.Vy);
                    if (speed > 1.6) { s.Vx *= 1.6 / speed; s.Vy *= 1.6 / speed; }
                }
                if (s.Home && ++s.Age % 3 == 0) ArmHome(s);
                if (s.Bounce > 0 && !s.Ghost)
                {
                    // はね返り: 横と縦を別々に見て、ぶつかった向きだけ反転
                    bool hitX = TileMap.Solid(Map.At(TileMap.Cell(s.X + s.Vx), TileMap.Cell(s.Y)), false);
                    bool hitY = TileMap.Solid(Map.At(TileMap.Cell(s.X), TileMap.Cell(s.Y + s.Vy)), false);
                    if (hitX || hitY) { if (hitX) s.Vx = -s.Vx; if (hitY) s.Vy = -s.Vy; s.Bounce--; }
                }
                s.X += s.Vx;
                s.Y += s.Vy;
                if ((!s.Ghost && TileMap.Solid(Map.At(TileMap.Cell(s.X), TileMap.Cell(s.Y)), false)) || --s.Life <= 0)
                {
                    s.Dead = true;
                    if (s.Blast > 0) ArmBlast(s);
                }
                else if (s.Friend)
                {
                    if (BossHittable && s.X > Boss.X && s.X < Boss.X + Boss.W && s.Y > Boss.Y && s.Y < Boss.Y + Boss.H)
                    {
                        if (s.Blast > 0) ArmBlast(s); else DamageBoss(s.Damage, Sign(s.Vx, 1));
                        s.Dead = true;
                    }
                    else
                    foreach (var e in Enemies)
                    {
                        if (e.Dead || !e.Hurtable || !(s.X + s.R > e.X && s.X - s.R < e.X + e.W
                            && s.Y + s.R > e.Y && s.Y - s.R < e.Y + e.H)) continue;
                        if (s.Blast > 0) ArmBlast(s); else DamageEnemy(e, s.Damage, Sign(s.Vx, 1));
                        s.Dead = true;
                        break;
                    }
                }
                else if (Overlaps(Player, s.X - s.R, s.Y - s.R, s.R * 2, s.R * 2))
                {
                    Player.Hurt(s.Damage, s.X);
                    s.Dead = true;
                }
                // 当たった先(ボスの形態変化など)で Shots が片づけられることがあるので、位置を探して消す
                if (s.Dead) { int at = i < Shots.Count && Shots[i] == s ? i : Shots.IndexOf(s); if (at >= 0) Shots.RemoveAt(at); }
            }
        }
    }
}
