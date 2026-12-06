using System;
using System.Collections.Generic;

namespace SlimeVania
{
    // 3〜7面のボス。HTML版の eggUpdate / seraphUpdate / guardianUpdate / reaperUpdate / cultistUpdate の数値。
    //  2=奇想の巨卵 3=熾天使 4=黄昏の守護機 5=嗤う刈り手 6=教祖
    /// <summary>ボスの技で場に出るもの。X,Y は中心か足元(種類ごと)。</summary>
    public sealed class BossAttack
    {
        public string Kind;
        public double X, Y, Vx, Vy, R, Angle;
        public int Time, Life, Delay, Dir, Id;
        public bool Flag, Dead;
    }

    public sealed partial class StageWorld
    {
        static readonly string[] BossNames = { "鉄仮面の番人", "蒼炎の吸血魔", "奇想の巨卵", "熾天使", "黄昏の守護機", "嗤う刈り手", "教祖" };
        static readonly int[] NewHp = { 0, 0, 850, 1200, 1800, 2100, 3600 };

        public readonly List<BossAttack> BossAttacks = new List<BossAttack>();
        /// <summary>HTML版の状態名。絵と表示が使う。</summary>
        public string BossMove { get; private set; } = "INTRO";
        public int BossForm { get; private set; } = 1;
        public bool BossImmune { get; private set; }
        public double BeamY { get; private set; }
        /// <summary>ボスの台詞・技名・形態名を画面に出す。</summary>
        public event Action<string> BossSay;
        void Say(string text) => BossSay?.Invoke(text);
        public double ArenaMidX => (RoomLeft + RoomRight) / 2;
        public double ArenaRoofY => RoomRoof;
        /// <summary>教祖の第二形態で飛んでいく帽子(HTML b.hat)。</summary>
        public double HatX, HatY, HatVx, HatVy;
        public int HatTime = -1;
        static readonly string[] CultTitles = { "第一形態 — 赤月の司祭", "第二の相 ― ほどけた祈り", "第三の相 ― 優雅", "第四の相 ― 赤い月" };
        static readonly Dictionary<string, string> CultMoves = new Dictionary<string, string>
        {
            { "SPLIT", "惑星分裂" }, { "GATHER", "惑星集合" }, { "TIDE", "超満潮" }, { "THUNDER", "黒鐘の雷" }, { "STORM", "木星の嵐" }, { "ICE", "冥王星の氷" }
        };

        string lastMove = "", special = "";
        bool eggShell, eggHatched, seraphLanded;
        int hops, nextHop, reflectAt;
        double hopFrom, hopTo, hopHeight, lanceAngle, breathAngle, aimX;

        double RoomLeft => ArenaLeft > 0 ? (ArenaLeft + 1) * T : ArenaX0 * T + T;
        double RoomRight => ArenaRight > 0 ? ArenaRight * T : ArenaX0 * T + 24 * T;
        double RoomFloor => (ArenaBottom + 1) * T;
        double RoomRoof => ArenaTop * T;

        double Rnd(double a, double b) => a + random.NextDouble() * (b - a);

        void Move(string move)
        {
            BossMove = move;
            Boss.Time = 0;
            BossState = move == "INTRO" ? BossState.Intro : move == "STUN" || move == "REST" || move == "GSTUN" ? BossState.Stun
                : move == "DEATH" ? BossState.Death : BossState.Walk;
            if (move.EndsWith("_T") || move == "WARN") Cue(BossCue.Warn);
        }

        void StartNewBoss()
        {
            double w = 40, h = 48, x = bossSpawnX - 20, y = bossSpawnY - 72;
            switch (BossIndex)
            {
                case 2: w = 60; h = 82; x = bossSpawnX - 30; y = bossSpawnY - 82; break;
                case 3: y = RoomRoof - 100; break;
                case 4: w = 56; h = 72; x = bossSpawnX - 28; break;
                case 5: w = 32; h = 64; x = bossSpawnX - 16; y = bossSpawnY - 76; break;
                case 6: w = 36; h = 58; x = bossSpawnX - 18; y = bossSpawnY - 70; break;
            }
            Boss = new Enemy { X = x, Y = y, W = w, H = h, Hp = NewHp[BossIndex], MaxHp = NewHp[BossIndex], Heavy = true, Dir = -1 };
            bossCycle = 0;
            lastMove = "";
            BossForm = 1;
            HatTime = -1;
            BossImmune = BossIndex >= 5;
            eggShell = eggHatched = seraphLanded = false;
            nextHop = reflectAt = 0;
            Hazards.Clear();
            BossAttacks.Clear();
            Shots.Clear();
            familiars.Clear();
            Move("INTRO");
            SetArenaWall(true);
            Cue(BossCue.Start);
        }

        string Choose(List<string> list)
        {
            list.RemoveAll(s => s == lastMove);
            return lastMove = list[random.Next(list.Count)];
        }

        int Family() => familiars.FindAll(e => !e.Dead).Count;

        void Summon(EnemyKind kind, int hp, double spread, double dy)
        {
            int count = Math.Min(2, 3 - Family());
            for (int k = 0; k < count; k++)
            {
                var e = MakeEnemy(kind, Boss.X + Boss.W / 2 + (k == 1 ? spread : -spread), Boss.Y + dy + 20);
                e.Y = Boss.Y + dy;
                e.Hp = e.MaxHp = hp;
                e.HomeX = e.X;
                e.HomeY = e.Y;
                Enemies.Add(e);
                familiars.Add(e);
            }
        }

        void HurtBox(double x, double y, double w, double h, int damage)
        {
            if (!Player.Seeping && !Player.InMachine && Overlaps(Player, x, y, w, h)) Player.Hurt(damage, x + w / 2);
        }

        void HurtNear(double x, double y, double r, int damage)
        {
            double dx = Player.X + 6 - x, dy = Player.Y + 6 - y;
            if (!Player.Seeping && !Player.InMachine && dx * dx + dy * dy < r * r) Player.Hurt(damage, x);
        }

        BossAttack Add(string kind, double x, double y, int life, double vx = 0, double vy = 0, int dir = 1, double r = 5)
        {
            var a = new BossAttack { Kind = kind, X = x, Y = y, Life = life, Vx = vx, Vy = vy, Dir = dir, R = r };
            if (BossAttacks.Count < 96) BossAttacks.Add(a);
            return a;
        }

        bool Any(string kind) => BossAttacks.Exists(a => a.Kind == kind);

        void Lob(double x, double y, double vx, double vy, double gravity, int r, int damage, int life, int tint, bool ghost) =>
            Shots.Add(new Shot { X = x, Y = y, Vx = vx, Vy = vy, Gravity = gravity, R = r, Damage = damage, Life = life, Tint = tint, Ghost = ghost });

        void GroundBody(Enemy b)
        {
            b.Vy = Math.Min(b.Vy + .3, 6);
            MoveEnemy(b);
            b.X = Within(b.X, RoomLeft + 2, RoomRight - b.W - 2);
        }

        // 踏めばダメージ、触れると被弾。
        void Touch(Enemy b, double insetX, double insetY, int damage, double stompReach)
        {
            var p = Player;
            if (BossMove == "INTRO" || BossImmune || p.Seeping || p.InMachine) return;
            if (!Overlaps(p, b.X + insetX, b.Y + insetY, b.W - insetX * 2, b.H - insetY)) return;
            if (p.Vy > 1 && p.Y + p.H - b.Y < stompReach)
            {
                DamageBoss(10, p.Dir);
                p.Vy = -5;
                p.Armor = Math.Max(p.Armor, 10);
            }
            else if (DashTime == 0 && GiantTime == 0 && Host == null) p.Hurt(damage, b.X + b.W / 2);
        }

        void Fight()
        {
            Move(BossIndex == 3 ? "HOVER" : BossIndex >= 5 ? "FLOAT" : "WALK");
            BossImmune = false;
            Cue(BossCue.Fight);
        }

        void UpdateNewBoss()
        {
            var b = Boss;
            bool enraged = b.Hp < b.MaxHp * .4;
            switch (BossIndex)
            {
                case 2: Egg(b, enraged); break;
                case 3: Seraph(b, enraged); break;
                case 4: Guardian(b, enraged); break;
                case 5: Reaper(b); break;
                default: Cultist(b); break;
            }
            TickBossAttacks();
        }

        // ---- 3面: 奇想の巨卵 ----
        void Egg(Enemy b, bool p2)
        {
            var p = Player;
            double speed = p2 ? 1.35 : 1, cx = b.X + b.W / 2, dx = p.X + 6 - cx, fy = b.Y + b.H;
            int t = b.Time;
            if (BossMove != "INTRO" && b.Hp <= b.MaxHp * .2 && !eggHatched && !BossMove.StartsWith("HOP") && BossMove != "CROUCH")
            {
                // 殻から眷属がかえる。
                eggHatched = true;
                var e = MakeEnemy(EnemyKind.Gargoyle, cx, b.Y + 40);
                e.Hp = e.MaxHp = 160;
                Enemies.Add(e);
                familiars.Add(e);
                Cue(BossCue.Shield);
            }
            if (BossMove != "INTRO" && p2 && !eggShell && BossMove == "WALK") { eggShell = true; Move("TRANSFORM"); t = 0; }
            if (BossMove == "WALK" && b.Hp <= b.MaxHp * .5 && b.Anim >= nextHop) { hops = 3; Move("CROUCH"); t = 0; }
            switch (BossMove)
            {
                case "INTRO":
                    b.Vx = 0;
                    if (t >= 150) Fight();
                    break;
                case "WALK":
                    b.Dir = Sign(dx, b.Dir);
                    b.Vx = b.Dir * .5 * speed;
                    if (t % (int)Math.Round(24 / speed) == 0) Cue(BossCue.Step);
                    if (t > (p2 ? 50 : 80))
                    {
                        b.Vx = 0;
                        var list = new List<string> { "NOTES", "STOMP_T", "SMOKE", "CRAWL_T", "DRONE_T", "STOMP_T", "DRONE_T" };
                        if (Family() < 2) list.Add("HATCH");
                        if (p2) list.AddRange(new[] { "BREATH_T", "BREATH_T", "CRAWL_T" });
                        Move(Choose(list));
                    }
                    break;
                case "NOTES":
                    b.Vx = 0;
                    if (t == 30 || t == 50 || p2 && t == 70)
                    {
                        int n = p2 ? 6 : 5;
                        for (int k = 0; k < n; k++)
                        {
                            double off = k - (n - 1) / 2.0;
                            Lob(cx, b.Y + 6, off * .9 + b.Dir * .4, -3.4 - Math.Abs(off) * .2, .12, 4, 12, 200, 3, false);
                        }
                        Cue(BossCue.Ring);
                    }
                    if (t > (p2 ? 90 : 70)) Move("WALK");
                    break;
                case "STOMP_T":
                    b.Vx = 0;
                    if (t > (int)Math.Round(36 / speed)) { Move("STOMP"); b.Vy = -5; }
                    break;
                case "STOMP":
                    if (t > 4 && b.OnGround) { Wave(b); Move("STUN"); }
                    break;
                case "STUN":
                    b.Vx *= .8;
                    if (t > (p2 ? 40 : 60)) Move("WALK");
                    break;
                case "HATCH":
                    if (t == 24) Summon(EnemyKind.Bird, 24, 24, 10);
                    if (t > 60) Move("WALK");
                    break;
                case "SMOKE":
                    b.Vx = 0;
                    if (t >= 8 && t <= 60 && t % 6 == 0)
                        Add("smoke", cx - b.Dir * 20 + Rnd(-10, 10), fy - 110 + Rnd(-6, 6), (int)Rnd(300, 380), Rnd(-.5, .5) - b.Dir * .25, -Rnd(.05, .25), 1, 8);
                    if (t == 50 || t == 80)
                    {
                        var puffs = BossAttacks.FindAll(a => a.Kind == "smoke");
                        for (int i = Math.Max(0, puffs.Count - 3); i < puffs.Count; i++)
                        {
                            double a = Math.Atan2(p.Y + 6 - puffs[i].Y, p.X + 6 - puffs[i].X);
                            Lob(puffs[i].X, puffs[i].Y, Math.Cos(a) * 1.4, Math.Sin(a) * 1.4, 0, 4, 10, 200, 3, true);
                        }
                        Cue(BossCue.Ring);
                    }
                    if (t > 95) Move("WALK");
                    break;
                case "CRAWL_T":
                    b.Vx = 0;
                    if (t >= (int)Math.Round(26 / speed)) Move("CRAWL");
                    break;
                case "CRAWL":
                    b.Vx = 0;
                    if (t == 4)
                    {
                        int d = Sign(dx, b.Dir);
                        Add("crawl", cx + d * 30, fy, 150, 2.3 * speed, 0, d);
                        if (p2) Add("crawl", cx - d * 30, fy, 150, 2.3 * speed, 0, -d);
                        Cue(BossCue.Crash);
                    }
                    if (t > 44) Move("WALK");
                    break;
                case "DRONE_T":
                    b.Vx = 0;
                    if (t >= (int)Math.Round(32 / speed)) Move("DRONE");
                    break;
                case "DRONE":
                {
                    b.Vx = 0;
                    int n = p2 ? 4 : 3;
                    for (int i = 0; i < n; i++)
                        if (t == 4 + i * 30)
                        {
                            foreach (int d in new[] { -1, 1 }) Add("wall", cx + d * 36, fy, 200, 2.1 * speed, 0, d).Flag = (i & 1) == 0;
                            Cue(BossCue.Wave);
                        }
                    if (t > 4 + n * 30 + 20) Move("WALK");
                    break;
                }
                case "TRANSFORM":
                    b.Vx = 0;
                    if (t == 50) { b.Flash = 8; Cue(BossCue.Crash); }
                    if (t > 120) Move("WALK");
                    break;
                case "BREATH_T":
                    b.Vx = 0;
                    b.Dir = Sign(dx, b.Dir);
                    if (t >= (int)Math.Round(34 / speed))
                    {
                        double mx = cx + b.Dir * 28, my = b.Y + b.H * .66;
                        breathAngle = Within(Math.Atan2(p.Y + 6 - my, (p.X + 6 - mx) * b.Dir), -.25, .55);
                        Move("BREATH");
                    }
                    break;
                case "BREATH":
                {
                    b.Vx = 0;
                    if (t < 56)
                    {
                        double mx = cx + b.Dir * 28, my = b.Y + b.H * .66, ca = Math.Cos(breathAngle), sa = Math.Sin(breathAngle);
                        double px = p.X + 6 - mx, py = p.Y + 6 - my, along = px * b.Dir * ca + py * sa, perp = Math.Abs(-px * b.Dir * sa + py * ca);
                        if (t % 3 == 0) Add("flame", mx, my, 16, b.Dir * ca * 6, sa * 6);
                        if (!p.Seeping && along > 0 && along < 130 && perp < 5 + along * .13) p.Hurt(13, mx);
                    }
                    if (t > 70) Move("WALK");
                    break;
                }
                case "CROUCH":
                    b.Vx = b.Vy = 0;
                    b.Y = RoomFloor - b.H;
                    if (t >= 28)
                    {
                        hopFrom = b.X;
                        double target = random.NextDouble() < .55 ? p.X + Rnd(-50, 50) : random.NextDouble() < .5 ? RoomLeft : RoomRight - b.W;
                        hopTo = Within(target, RoomLeft, RoomRight - b.W);
                        hopHeight = Math.Max(18, Math.Min(Rnd(68, 115), RoomFloor - b.H - RoomRoof - 3));
                        b.Dir = Sign(hopTo - hopFrom, 1);
                        Move("HOP");
                    }
                    break;
                case "HOP":
                {
                    double k = Math.Min(1, t / 52.0);
                    b.X = hopFrom + (hopTo - hopFrom) * k;
                    b.Y = RoomFloor - b.H - Math.Sin(k * Math.PI) * hopHeight;
                    if (k >= 1)
                    {
                        foreach (int d in new[] { -1, 1 }) Add("wave", b.X + 30, RoomFloor - 5, 130, d * 3.1);
                        Cue(BossCue.Crash);
                        if (--hops > 0) Move("CROUCH");
                        else { nextHop = b.Anim + 240; lastMove = "STOMP_T"; Move("WALK"); }
                    }
                    Touch(b, 6, 8, 15, 12);
                    return;
                }
                default:
                    Move("WALK");
                    break;
            }
            if (p2 && b.Anim % 40 == 0) Lob(ArenaX0 * T + Rnd(40, 384), arenaCamY + 4, 0, 1.6, .04, 4, 10, 200, 3, true);
            if (BossMove != "CROUCH") GroundBody(b);
            Touch(b, 6, 8, 15, 12);
        }

        // ---- 4面: 熾天使 ----
        void Seraph(Enemy b, bool p2)
        {
            var p = Player;
            double speed = p2 ? 1.3 : 1, ax0 = ArenaX0 * T + 30, ax1 = ArenaX0 * T + 384 - 30 - b.W, floor = RoomFloor;
            double cx = b.X + b.W / 2, cy = b.Y + b.H / 2, ground = floor - b.H - 24;
            int t = b.Time;
            switch (BossMove)
            {
                case "INTRO":
                    b.Y += (RoomRoof + 26 - b.Y) * .025;
                    if (t >= 150) Fight();
                    break;
                case "HOVER":
                {
                    if (!seraphLanded && b.Hp < b.MaxHp * .2) { seraphLanded = true; BossAttacks.Clear(); Move("DESCEND"); break; }
                    if (seraphLanded) { Move("GWALK"); break; }
                    double tx = Within(p.X + 6 - b.W / 2 + Math.Sin(b.Anim * .015) * 100, ax0, ax1), ty = RoomRoof + 24 + Math.Sin(b.Anim * .04) * 10;
                    b.X += Within((tx - b.X) * .02, -1.2, 1.2) * speed;
                    b.Y += (ty - b.Y) * .05;
                    b.Dir = Sign(p.X + 6 - cx, b.Dir);
                    if (t > (p2 ? 50 : 80)) SeraphPick(p2);
                    break;
                }
                case "SPEARS":
                    if (t == 40)
                    {
                        int n = p2 ? 7 : 4;
                        for (int k = 0; k < n; k++)
                            Lob(Within(p.X + 6 + (k - (n - 1) / 2.0) * 44 + Rnd(-10, 10), ArenaX0 * T + 12, ArenaX0 * T + 372), RoomRoof, 0, 6.5, 0, 4, 16, 60, 3, true);
                        Cue(BossCue.Ring);
                    }
                    if (t > 70) Move("HOVER");
                    break;
                case "RING":
                {
                    if (t == 30) { Add("ring", cx, cy, 200, 2.4 * speed, 0, 1, 10); Cue(BossCue.Wave); }
                    if (t > (p2 ? 110 : 90)) { BossAttacks.RemoveAll(a => a.Kind == "ring"); Move(seraphLanded ? "GWALK" : "HOVER"); }
                    break;
                }
                case "BEAM":
                    if (t == 1) BeamY = Within(p.Y + 6, RoomRoof + 30, floor - 8);
                    if (t >= 46 && t < 70 && !p.Seeping && Math.Abs(p.Y + 6 - BeamY) < 9) p.Hurt(18, cx);
                    if (t == 46) Cue(BossCue.Ring);
                    if (t > (p2 ? 80 : 90)) Move("HOVER");
                    break;
                case "SUMMON":
                    if (t == 20) Summon(EnemyKind.Cherub, 30, 40, 30);
                    if (t > 60) Move("HOVER");
                    break;
                case "LANCE_T":
                {
                    int duration = (int)Math.Round((p2 ? 44 : 56) / speed);
                    if (t < duration - 16) lanceAngle = Math.Atan2(p.Y + 6 - cy, p.X + 6 - cx);
                    b.Dir = Math.Cos(lanceAngle) < 0 ? -1 : 1;
                    if (t < 14) { b.X -= b.Dir * (14 - t) * .42; b.Y -= (14 - t) * .08; }
                    if (t >= duration)
                    {
                        var a = Add("lance", cx + Math.Cos(lanceAngle) * 40, cy + Math.Sin(lanceAngle) * 40, 200,
                            Math.Cos(lanceAngle) * 8.5, Math.Sin(lanceAngle) * 8.5);
                        a.Angle = lanceAngle;
                        Move("LANCE");
                        Cue(BossCue.Charge);
                    }
                    break;
                }
                case "LANCE":
                    if (t < 10) b.X += Math.Cos(lanceAngle) * (10 - t) * .5;
                    if (t > 50) Move("HOVER");
                    break;
                case "DESCEND":
                    b.Y += (ground - b.Y) * .06;
                    if (t == 60) Cue(BossCue.Crash);
                    if (t > 80) Move("GWALK");
                    break;
                case "GWALK":
                    b.Dir = Sign(p.X + 6 - cx, b.Dir);
                    b.X += Within((p.X + 6 - cx) * .02, -.7, .7) * speed;
                    if (t > (p2 ? 30 : 45))
                    {
                        bossCycle++;
                        Move(Choose(new List<string> { "GROUND_T", "GROUND_T", "LANCE_T", "RING", "FEATHERS" }));
                    }
                    break;
                case "GROUND_T":
                    if (t == 1) b.Dir = Sign(p.X + 6 - cx, b.Dir);
                    b.X -= b.Dir * .3;
                    if (t >= 40) { Cue(BossCue.Crash); Move("GROUND"); }
                    break;
                case "GROUND":
                {
                    double tip = cx + b.Dir * 44;
                    b.X += b.Dir * (p2 ? 3.6 : 3) * speed;
                    if (t % 4 == 0) Add("spike", tip - b.Dir * 6, floor, 27);
                    if (!p.Seeping && Math.Abs(p.X + 6 - tip) < 10 && p.Y + p.H > floor - 14) p.Hurt(16, tip);
                    if (b.Dir > 0 && b.X >= ax1 || b.Dir < 0 && b.X <= ax0 || t > 90) Move("GSTUN");
                    break;
                }
                case "GSTUN":
                    if (t > (p2 ? 45 : 60)) Move("GWALK");
                    break;
                case "REFLECT":
                    if (t > (p2 ? 130 : 160)) Move("HOVER");
                    break;
                case "FEATHERS":
                    if (t >= 10 && t < 110 && t % 6 == 0)
                        for (int i = 0; i < (p2 ? 3 : 2); i++)
                            Add("feather", Rnd(ax0 - 20, ax1 + b.W + 20), RoomRoof + Rnd(-10, 10), 420, Rnd(0, 6.28), Rnd(.55, .85));
                    if (t > 150) Move(seraphLanded ? "GWALK" : "HOVER");
                    break;
                case "HALO":
                    if (t == 36)
                    {
                        double a = Math.Atan2(p.Y + 6 - cy, p.X + 6 - cx);
                        Add("halo", cx, cy - 40, 400, Math.Cos(a) * 4.2, Math.Sin(a) * 4.2, 1, 12);
                        Cue(BossCue.Charge);
                    }
                    if (t > 40 && !Any("halo") || t > 260) { BossAttacks.RemoveAll(a => a.Kind == "halo"); Move("HOVER"); }
                    break;
                default:
                    Move("HOVER");
                    break;
            }
            if (seraphLanded && BossMove != "DESCEND") b.Y += (ground - b.Y) * .25;
            b.X = Within(b.X, ArenaX0 * T + 4, ArenaX0 * T + 384 - b.W - 4);
            Touch(b, 6, 6, 15, 10);
        }

        void SeraphPick(bool p2)
        {
            bossCycle++;
            var list = new List<string> { "SPEARS", "RING", "BEAM", "LANCE_T", "FEATHERS", "REFLECT", "LANCE_T" };
            if (Family() < 2) list.Add("SUMMON");
            if (p2) list.AddRange(new[] { "HALO", "HALO", "FEATHERS" });
            Move(Choose(list));
        }

        // ---- 5面: 黄昏の守護機 ----
        void Guardian(Enemy b, bool p2)
        {
            var p = Player;
            double speed = p2 ? 1.3 : 1, cx = b.X + b.W / 2, dx = p.X + 6 - cx, floor = RoomFloor;
            int t = b.Time;
            switch (BossMove)
            {
                case "INTRO":
                    if (t >= 150) Fight();
                    break;
                case "WALK":
                    b.Dir = Sign(dx, b.Dir);
                    b.Vx = b.Dir * .45 * speed;
                    if (t % (int)Math.Round(26 / speed) == 0) Cue(BossCue.Step);
                    if (t > (p2 ? 50 : 80))
                    {
                        b.Vx = 0;
                        var list = new List<string> { "BEAM", "VENT", "SLAM_T", "RING_T", "FIST_T", "RING_T" };
                        if (Family() < 2) list.Add("SUMMON");
                        if (p2 && !Any("orb")) list.AddRange(new[] { "ORBIT", "ORBIT" });
                        if (p2) list.Add("FIST_T");
                        Move(Choose(list));
                    }
                    break;
                case "BEAM":
                    b.Vx = 0;
                    bool front = b.Dir > 0 ? p.X > b.X : p.X < b.X + b.W;
                    if (t >= 40 && t < 70 && !p.Seeping && p.Y + p.H > floor - 10 && p.Y < floor - 4 && front) p.Hurt(16, cx);
                    BeamY = p2 && t >= 70 ? floor - 34 : floor - 8;
                    if (p2 && t >= 80 && t < 105 && !p.Seeping && Math.Abs(p.Y + 6 - (floor - 34)) < 8) p.Hurt(16, cx);
                    if (t == 40 || p2 && t == 80) Cue(BossCue.Ring);
                    if (t > (p2 ? 115 : 85)) Move("WALK");
                    break;
                case "VENT":
                    b.Vx = 0;
                    if (t == 1)
                    {
                        int n = p2 ? 5 : 3;
                        for (int k = 0; k < n; k++)
                            Add("steam", Within(p.X + 6 + (k - (n - 1) / 2.0) * 56, RoomLeft + 10, RoomRight - 10), floor, 76).Delay = 36;
                    }
                    if (t == 36) Cue(BossCue.Wave);
                    if (t > 70) Move("WALK");
                    break;
                case "SLAM_T":
                    b.Vx = 0;
                    if (t > (int)Math.Round(34 / speed)) { Wave(b); Move("STUN"); }
                    break;
                case "STUN":
                    b.Vx *= .8;
                    if (t > (p2 ? 40 : 60)) Move("WALK");
                    break;
                case "SUMMON":
                    b.Vx = 0;
                    if (t == 20) Summon(EnemyKind.Sentinel, 36, 50, 0);
                    if (t > 60) Move("WALK");
                    break;
                case "RING_T":
                    b.Vx = 0;
                    b.Dir = Sign(dx, b.Dir);
                    if (t >= (int)Math.Round((p2 ? 26 : 36) / speed))
                    {
                        for (int i = 0; i < (p2 ? 2 : 1); i++)
                            Add("wheel", cx + b.Dir * 30, floor - 16, 400, 3.4 * speed, 0, b.Dir, 16).Delay = i * 28;
                        Move("RING");
                        Cue(BossCue.Charge);
                    }
                    break;
                case "RING":
                    b.Vx = 0;
                    if (!Any("wheel") || t > 320) Move("WALK");
                    break;
                case "FIST_T":
                    b.Vx = 0;
                    b.Dir = Sign(dx, b.Dir);
                    if (t >= (int)Math.Round(38 / speed)) { Move("FIST"); Cue(BossCue.Charge); }
                    break;
                case "FIST":
                    b.Vx = b.Dir * 5 * speed;
                    if (b.Dir > 0 && b.X + b.W >= RoomRight - 3 || b.Dir < 0 && b.X <= RoomLeft + 3 || t > 110)
                    {
                        b.Vx = 0;
                        Wave(b);
                        Move("STUN");
                        Cue(BossCue.Crash);
                    }
                    break;
                case "ORBIT":
                    b.Vx = 0;
                    if (t == 40)
                        for (int i = 0; i < 2; i++) Add("orb", cx, b.Y, p2 ? 420 : 360).Angle = i * Math.PI;
                    if (t > 70) Move("WALK");
                    break;
                default:
                    Move("WALK");
                    break;
            }
            GroundBody(b);
            Touch(b, 6, 8, 15, 12);
        }

        // ---- 6面: 嗤う刈り手 ----
        void Reaper(Enemy b)
        {
            var p = Player;
            double floor = RoomFloor, hover = floor - b.H - 9 + Math.Sin(b.Anim * .06) * 3;
            int t = b.Time;
            if (BossMove != "INTRO" && BossMove != "TRANSFORM")
            {
                int phase = b.Hp <= b.MaxHp * .4 ? 2 : b.Hp <= b.MaxHp * .7 ? 1 : 0;
                if (phase + 1 > BossForm)
                {
                    BossForm = phase + 1;
                    BossImmune = true;
                    BossAttacks.Clear();
                    Move("TRANSFORM");
                    t = 0;
                    Cue(BossCue.Shield);
                }
            }
            bool red = BossForm == 3;
            double cx = b.X + b.W / 2;
            switch (BossMove)
            {
                case "INTRO":
                    b.Y += (hover - b.Y) * .06;
                    if (t >= 160) Fight();
                    break;
                case "TRANSFORM":
                    if (t == 24) Cue(BossCue.Crash);
                    if (t >= 72) { BossImmune = false; Move("REST"); }
                    break;
                case "FLOAT":
                {
                    b.Dir = Sign(p.X + 6 - cx, b.Dir);
                    double tx = p.X + 6 - b.Dir * 110 - b.W / 2;
                    b.X += Within((tx - b.X) * .035, -1.4, 1.4);
                    b.Y += (hover - b.Y) * .08;
                    if (t >= (red ? 32 : 52))
                    {
                        var list = new List<string> { "SWEEP", "PAPER", "BRANCH", "MOTH" };
                        if (BossForm >= 2) list.Add("CHAIN");
                        if (BossForm >= 3) list.Add("FOLD");
                        special = Choose(list);
                        aimX = p.X + 6;
                        b.Dir = Sign(aimX - cx, b.Dir);
                        Move("WARN");
                    }
                    break;
                }
                case "WARN":
                    if (special == "FOLD") b.Y += (floor - 155 - b.Y) * .08;
                    if (t >= (red ? 30 : 40)) Move("ATTACK");
                    break;
                case "ATTACK":
                    if (special == "SWEEP" || special == "CHAIN")
                    {
                        int count = special == "CHAIN" ? (red ? 5 : 3) : 1;
                        if (t % 14 == 1 && t <= count * 14) { b.X += b.Dir * 9; Slash(b, 76); }
                        if (t >= count * 14 + 14) Move("REST");
                    }
                    else if (special == "PAPER")
                    {
                        if (t == 1 || t == 25 && BossForm >= 2)
                        {
                            double th = Math.Atan2(p.Y + 6 - (b.Y + 30), p.X + 6 - cx);
                            for (int i = -2; i <= 2; i++) Add("paper", cx, b.Y + 30, 110, Math.Cos(th + i * .24) * 2.8, Math.Sin(th + i * .24) * 2.8);
                            Cue(BossCue.Ring);
                        }
                        if (t >= 124) Move("REST");
                    }
                    else if (special == "MOTH")
                    {
                        if (t == 1)
                            for (int i = 0; i < 4; i++) Add("moth", cx + (i - 1.5) * 16, b.Y - 8, 116, (i - 1.5) * .7, -.6).Id = i;
                        if (t >= 128) Move("REST");
                    }
                    else if (special == "BRANCH")
                    {
                        if (t == 1)
                        {
                            for (int i = -1; i <= 1; i++) Add("branch", Within(aimX + i * 72, RoomLeft + 20, RoomRight - 20), RoomRoof + 16, 90, 0, 2);
                            Slash(b, 85);
                        }
                        if (t >= 122) Move("REST");
                    }
                    else
                    {
                        if (t < 15) b.Y += 7;
                        if (t == 15)
                        {
                            b.Y = floor - b.H;
                            foreach (int d in new[] { -1, 1 }) Add("rwave", cx, floor - 5, 85, d * 3.3);
                            Cue(BossCue.Crash);
                        }
                        if (t >= 105) Move("REST");
                    }
                    break;
                case "REST":
                    b.Y += (hover + 7 - b.Y) * .09;
                    if (t >= (red ? 40 : 55)) { bossCycle++; Move("FLOAT"); }
                    break;
            }
            b.X = Within(b.X, RoomLeft + 4, RoomRight - b.W - 4);
            Touch(b, 5, 7, 14, 15);
        }

        void Slash(Enemy b, double radius)
        {
            double r = Math.Min(radius * 2, (RoomRight - RoomLeft) * .46), x = b.X + b.W / 2, y = b.Y + b.H - 32 * 1.55;
            double left = Math.Max(RoomLeft, b.Dir > 0 ? x : x - r), width = Math.Min(r, b.Dir > 0 ? RoomRight - x : x - RoomLeft);
            Add("arc", x, y, 15, 0, 0, b.Dir, r);
            HurtBox(left, y - r * .65, width, r * 1.3, 17);
            Cue(BossCue.Charge);
        }

        // ---- 7面: 教祖 ----
        void Cultist(Enemy b)
        {
            var p = Player;
            double floor = RoomFloor, left = RoomLeft, right = RoomRight;
            int t = b.Time;
            if (BossMove != "INTRO" && BossMove != "TRANSFORM")
            {
                int form = b.Hp <= b.MaxHp * .12 ? 4 : b.Hp <= b.MaxHp * .4 ? 3 : b.Hp <= b.MaxHp * .7 ? 2 : 1;
                if (form > BossForm)
                {
                    BossForm = form;
                    BossImmune = true;
                    BossAttacks.Clear();
                    Shots.Clear();
                    if (form == 4) { b.W = b.H = 72; b.X = (left + right) / 2 - 36; b.Y = RoomRoof + 12; }
                    if (form == 2) { HatX = b.X + b.W / 2; HatY = b.Y - 8; HatVx = 2; HatVy = -3.3; HatTime = 0; }
                    Say(CultTitles[form - 1]);
                    Move("TRANSFORM");
                    t = 0;
                    Cue(BossCue.Shield);
                }
            }
            if (HatTime >= 0) { HatTime++; HatX += HatVx; HatY += HatVy; HatVy += .045; if (HatTime > 110) HatTime = -1; }
            int f = BossForm;
            if (BossMove != "TRANSFORM" && BossMove != "INTRO")
            {
                double tx = (left + right) / 2 - b.W / 2 + Math.Sin(b.Anim * (f == 3 ? .018 : .011)) * ((right - left) * .29);
                double ty = floor - b.H - (f == 4 ? 40 : f == 3 ? 48 : 12) + Math.Cos(b.Anim * (f == 3 ? .018 : .035)) * (f == 3 ? 24 : 5);
                b.X += f == 3 ? (tx - b.X) * .025 : Within((tx - b.X) * .035, -1.5, 1.5);
                b.Y += (ty - b.Y) * .045;
                if (f == 2) { b.X += Math.Sin(b.Anim * .17) * .48; b.Y += Math.Cos(b.Anim * .11) * .32; }
                b.Dir = Sign(p.X + 6 - b.X - b.W / 2, b.Dir);
            }
            double x = b.X + b.W / 2, y = b.Y + b.H * .45;
            switch (BossMove)
            {
                case "INTRO":
                    if (t >= 160) Fight();
                    break;
                case "TRANSFORM":
                    if (t == 40) Cue(BossCue.Crash);
                    if (f == 3) b.Y -= .3;
                    if (t >= 104) { BossImmune = false; Move("REST"); }
                    break;
                case "FLOAT":
                    if (t >= (f == 4 ? 20 : f == 2 ? 42 + bossCycle % 3 * 9 : 44))
                    {
                        var specials = f == 1 ? new[] { "TIDE" } : f == 2 ? new[] { "TIDE", "ICE" }
                            : f == 3 ? new[] { "THUNDER", "STORM" } : new[] { "TIDE", "THUNDER", "STORM", "ICE" };
                        string move = bossCycle % 2 == 0 ? (f >= 3 ? "GATHER" : "SPLIT") : specials[bossCycle / 2 % specials.Length];
                        if (move == lastMove) move = "SPLIT";
                        special = lastMove = move;
                        Say(CultMoves[move]);
                        aimX = Within(p.X + 6, left + 26, right - 26);
                        Move("WARN");
                    }
                    break;
                case "WARN":
                    if (t == 1) Marks(f);
                    if (t >= (f == 4 ? 40 : 48)) Move("CAST");
                    break;
                case "CAST":
                    if (special == "SPLIT" && (t == 1 || t == 40))
                    {
                        double aim = Math.Atan2(p.Y + 6 - y, p.X + 6 - x);
                        for (int i = -1; i <= 1; i++) Planet(x, y, aim + i * .3, (bossCycle * 3 + i + 9) % 8, false);
                        Cue(BossCue.Ring);
                    }
                    if (special == "GATHER" && t == 46) { Planet(x, y, Math.Atan2(p.Y + 6 - y, p.X + 6 - x), 4, true); Cue(BossCue.Crash); }
                    if (t >= (special == "SPLIT" ? 220 : special == "GATHER" ? 198 : special == "STORM" ? 280 : special == "TIDE" ? 182 : 176))
                    {
                        BossAttacks.Clear();
                        Move("REST");
                    }
                    break;
                case "REST":
                    if (t >= (f == 4 ? 30 : 52)) { bossCycle++; Move("FLOAT"); }
                    break;
            }
            b.X = Within(b.X, left + 5, right - b.W - 5);
            b.Y = Within(b.Y, RoomRoof + 12, floor - b.H - 3);
            Touch(b, 5, 5, 16, 15);
        }

        void Marks(int form)
        {
            double floor = RoomFloor, left = RoomLeft, right = RoomRight;
            if (special == "THUNDER" || special == "ICE")
                for (int i = 0; i < 3; i++)
                {
                    bool ice = special == "ICE";
                    Add(ice ? "ice" : "thunder", Within(aimX + (i - 1) * 74, left + 20, right - 20), ice ? RoomRoof + 6 : floor,
                        ice ? 175 : 130, 0, 0, 1, 7).Delay = 40 + i * (form == 4 ? 12 : 20);
                }
            else if (special == "TIDE")
                foreach (int d in new[] { -1, 1 }) Add("tide", d > 0 ? left + 5 : right - 5, floor, 220, d * (form == 4 ? 3.1 : 2.25)).Delay = 40;
            else if (special == "STORM")
            {
                bool leftHalf = Boss.X + Boss.W / 2 < (left + right) / 2;
                Add("storm", leftHalf ? right - 25 : left + 25, floor - 22, 310, leftHalf ? -1.15 : 1.15).Delay = 40;
            }
        }

        void Planet(double x, double y, double th, int id, bool big)
        {
            var a = Add("planet", x, y, 145, Math.Cos(th) * (big ? 3.2 : 2.25), Math.Sin(th) * (big ? 3.2 : 2.25), 1, big ? 12 : 6);
            a.Id = id % 8;
            a.Flag = big;
        }

        // ---- 場の攻撃 ----
        void TickBossAttacks()
        {
            var p = Player;
            var b = Boss;
            double floor = RoomFloor;
            for (int i = BossAttacks.Count - 1; i >= 0; i--)
            {
                if (i >= BossAttacks.Count) continue;
                var o = BossAttacks[i];
                o.Time++;
                int age = o.Time - o.Delay;
                switch (o.Kind)
                {
                    case "smoke": o.X += o.Vx; o.Y += o.Vy; o.R = Math.Min(44, o.R + .35); break;
                    case "flame": o.X += o.Vx; o.Y += o.Vy; break;
                    case "crawl":
                        o.X += o.Dir * o.Vx;
                        HurtBox(o.X - 6, o.Y - 13, 12, 13, 12);
                        if (TileMap.Solid(Map.At(TileMap.Cell(o.X + o.Dir * 8), TileMap.Cell(o.Y - 4)), false)) o.Dead = true;
                        break;
                    case "wall":
                    {
                        o.X += o.Dir * o.Vx;
                        double y0 = o.Flag ? o.Y - 16 : o.Y - 62, y1 = o.Flag ? o.Y : o.Y - 28;
                        HurtBox(o.X - 3, y0, 6, y1 - y0, 11);
                        if (TileMap.Solid(Map.At(TileMap.Cell(o.X + o.Dir * 6), TileMap.Cell(y1 - 2)), false)) o.Dead = true;
                        break;
                    }
                    case "wave": o.X += o.Vx; HurtBox(o.X - 5, o.Y - 5, 10, 10, 12); if (o.X < RoomLeft || o.X > RoomRight) o.Dead = true; break;
                    case "ring":
                    {
                        o.R += o.Vx;
                        double dx = p.X + 6 - o.X, dy = p.Y + 6 - o.Y;
                        if (!p.Seeping && Math.Abs(Math.Sqrt(dx * dx + dy * dy) - o.R) < 6) p.Hurt(14, o.X);
                        break;
                    }
                    case "spike":
                    {
                        o.R = o.Time < 6 ? o.Time * 9 : o.Time < 18 ? 54 : Math.Max(0, 54 - (o.Time - 18) * 6);
                        if (!p.Seeping && Math.Abs(p.X + 6 - o.X) < 6 && p.Y + p.H > floor - o.R) p.Hurt(14, o.X);
                        break;
                    }
                    case "lance":
                        if (!o.Flag)
                        {
                            o.X += o.Vx;
                            o.Y += o.Vy;
                            HurtNear(o.X, o.Y, 9, 16);
                            if (o.Y >= floor - 2 || TileMap.Solid(Map.At(TileMap.Cell(o.X), TileMap.Cell(o.Y)), false) || o.Time > 90)
                            {
                                o.Flag = true;
                                o.Y = Math.Min(o.Y, floor - 2);
                                o.Life = o.Time + 46;
                            }
                        }
                        else
                        {
                            int stuck = 46 - (o.Life - o.Time);
                            if (stuck >= 16 && stuck < 40 && !p.Seeping && Math.Abs(p.X + 6 - o.X) < 9) p.Hurt(14, o.X);
                        }
                        break;
                    case "feather":
                        o.Y += o.Vy;
                        o.X += Math.Sin(o.Time * .05 + o.Vx) * .6;
                        if (!p.Seeping && Math.Abs(p.X + 6 - o.X) < 6 && Math.Abs(p.Y + 6 - o.Y) < 6) { p.Hurt(8, o.X); o.Dead = true; }
                        if (o.Y > floor - 2) o.Dead = true;
                        break;
                    case "halo":
                    {
                        if (o.Time < 50) { o.X += o.Vx; o.Y += o.Vy; o.Vx *= .985; o.Vy *= .985; o.R = Math.Min(22, o.R + .25); }
                        else
                        {
                            double tx = b.X + b.W / 2, ty = b.Y + b.H / 2 - 40, a = Math.Atan2(ty - o.Y, tx - o.X), s = Math.Min(5, 1 + (o.Time - 50) * .08);
                            o.X += Math.Cos(a) * s;
                            o.Y += Math.Sin(a) * s;
                            if ((tx - o.X) * (tx - o.X) + (ty - o.Y) * (ty - o.Y) < 64) o.Dead = true;
                        }
                        if (o.Y > floor - 10) { o.Y = floor - 10; o.Vy = -Math.Abs(o.Vy); }
                        double hx = (p.X + 6 - o.X) / o.R, hy = (p.Y + 6 - o.Y) / (o.R * .35), d = Math.Sqrt(hx * hx + hy * hy);
                        if (!p.Seeping && d > .7 && d < 1.3) p.Hurt(12, o.X);
                        break;
                    }
                    case "steam":
                        if (age > 0) HurtBox(o.X - 7, o.Y - 60, 14, 60, 14);
                        break;
                    case "wheel":
                        if (age < 0) break;
                        if (!o.Flag)
                        {
                            o.X += o.Dir * o.Vx;
                            if (o.X < RoomLeft + o.R || o.X > RoomRight - o.R) { o.Flag = true; o.Dir *= -1; }
                        }
                        else
                        {
                            o.X += o.Dir * o.Vx * 1.15;
                            if (Math.Abs(o.X - (b.X + b.W / 2)) < 16) o.Dead = true;
                        }
                        HurtNear(o.X, o.Y, o.R + 3, 14);
                        break;
                    case "orb":
                        o.Angle += .045;
                        o.X = b.X + b.W / 2 + Math.Cos(o.Angle) * 78;
                        o.Y = b.Y + b.H - 110 + Math.Sin(o.Angle) * 78 * .55;
                        HurtNear(o.X, o.Y, 14, 13);
                        break;
                    case "moth":
                        if (o.Time > 30 && o.Time < 72)
                        {
                            o.Vx += Within(p.X + 6 - o.X, -100, 100) * .0009;
                            o.Vy += Within(p.Y + 6 - o.Y, -80, 80) * .0012;
                        }
                        o.Vx = Within(o.Vx, -2.2, 2.2);
                        o.Vy = Within(o.Vy, -2, 2);
                        o.X += o.Vx;
                        o.Y += o.Vy + Math.Sin(o.Time * .18 + o.Id) * .4;
                        HurtBox(o.X - 5, o.Y - 4, 10, 8, 11);
                        break;
                    case "paper": o.X += o.Vx; o.Y += o.Vy; HurtBox(o.X - 4, o.Y - 3, 8, 6, 12); break;
                    case "branch":
                        o.Vy += .15;
                        o.Y += o.Vy;
                        if (o.Y >= floor - 7)
                        {
                            foreach (int d in new[] { -1, 1 }) Add("rwave", o.X, floor - 5, 65, d * 2.6);
                            o.Dead = true;
                        }
                        else HurtBox(o.X - 16, o.Y - 3, 32, 6, 15);
                        break;
                    case "rwave": o.X += o.Vx; HurtBox(o.X - 14, floor - 26, 28, 26, 13); break;
                    case "planet":
                        o.X += o.Vx;
                        o.Y += o.Vy;
                        if (o.Flag && o.Time == 42)
                        {
                            double th = Math.Atan2(o.Vy, o.Vx);
                            int n = BossForm >= 2 ? 4 : 3;
                            for (int j = 0; j < n; j++)
                            {
                                double q = th + (j - (n - 1) / 2.0) * .3;
                                Add("planet", o.X, o.Y, 105, Math.Cos(q) * 2.7, Math.Sin(q) * 2.7, 1, 4).Id = (o.Id + j) % 8;
                            }
                            o.Dead = true;
                        }
                        else HurtBox(o.X - o.R, o.Y - o.R, o.R * 2, o.R * 2, o.R > 8 ? 22 : 12);
                        break;
                    case "tide": if (age > 0) { o.X += o.Vx; HurtBox(o.X - 9, floor - 21, 18, 21, 16); } break;
                    case "thunder": if (age > 0 && age < 22) HurtBox(o.X - 7, RoomRoof, 14, floor - RoomRoof, 19); break;
                    case "ice":
                        if (age <= 0) break;
                        o.Vy = Math.Min(10, o.Vy + .48);
                        o.Y += o.Vy;
                        HurtBox(o.X - 5, o.Y - 20, 10, 30, 18);
                        if (o.Y >= floor - 3)
                        {
                            foreach (int d in new[] { -1, 1 }) Add("shard", o.X, floor - 5, 65, d * 2.7, 0, d, 4);
                            o.Dead = true;
                        }
                        break;
                    case "shard": o.X += o.Vx; HurtBox(o.X - 5, floor - 8, 10, 8, 12); break;
                    case "storm":
                        if (age <= 0) break;
                        o.X += o.Vx;
                        if (!p.Seeping && Math.Abs(p.X + 6 - o.X) < 95 && p.Y + p.H > floor - 100) p.Vx += Within((o.X - p.X - 6) * .0013, -.10, .10);
                        HurtBox(o.X - 15, floor - 31, 30, 31, 17);
                        break;
                }
                if (o.Dead || o.Time >= o.Life + (o.Kind == "wheel" ? o.Delay : 0) || o.X < RoomLeft - 40 || o.X > RoomRight + 40 || o.Y > floor + 25)
                    BossAttacks.Remove(o);
            }
        }

        /// <summary>熾天使の「はねかえし」。受けずに撃ち返す。</summary>
        bool Reflected()
        {
            if (BossIndex != 3 || BossMove != "REFLECT") return false;
            var b = Boss;
            if (b.Anim - reflectAt >= 8)
            {
                reflectAt = b.Anim;
                double cx = b.X + b.W / 2, cy = b.Y + b.H / 2, a = Math.Atan2(Player.Y + 6 - cy, Player.X + 6 - cx);
                Lob(cx + Math.Cos(a) * 30, cy + Math.Sin(a) * 30, Math.Cos(a) * 2.6, Math.Sin(a) * 2.6, 0, 3, 10, 140, 3, true);
            }
            return true;
        }
    }
}
