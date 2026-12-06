using System;

namespace SlimeVania
{
    // HTML版(day121)の stepBody / moveBody / seep / animBody と同じ数値と処理順。
    // 座標はHTMLのまま(右がx+、下がy+、1=1ドット、速度は1tickあたり)。Unity物理は使わない。

    public struct SlimeButtons
    {
        public bool Left, Right, Up, Down, Jump, Float;
        /// <summary>魔法ボタンで選んでいる魔法。0=指定なし(向きで決める) 1=炎 2=雷 3=氷。</summary>
        public int ElementPick;
        /// <summary>このtickでジャンプが押された(1コマ未満のタップも含む)。</summary>
        public bool JumpHit;
        /// <summary>このtickでぶんれつ/合体が押された。</summary>
        public bool SplitHit;
        /// <summary>このtickでぱくっが押された。</summary>
        public bool AttackHit;
        /// <summary>体当たり(→→)とバックステップ(V)。Unity版で追加。</summary>
        public bool DashHit, BackHit;
        /// <summary>魔法(A/S/D)。Unity版で追加。</summary>
        public bool WaveHit, ElementHit, SpecialHit, SpecialHeld;
        /// <summary>召喚(F / 右スティック押し込み)。</summary>
        public bool SummonHit;
    }

    public enum Tile : byte
    {
        Empty = 0, Stone = 1, Ledge = 2, Bars = 3, Spikes = 4, Water = 5,
        Cracked = 6, Gate = 7, Grate = 8, Wall9 = 9, Updraft = 10, Harp = 11, Branch = 12
    }

    public sealed class TileMap
    {
        public const int Size = 16;
        public readonly int Columns, Rows;
        readonly Tile[] tiles;
        public int StartX { get; private set; }
        public int StartY { get; private set; }

        TileMap(int columns, int rows)
        {
            Columns = columns;
            Rows = rows;
            tiles = new Tile[columns * rows];
        }

        public static TileMap Parse(string text)
        {
            var lines = text.Replace("\r", "").TrimEnd('\n').Split('\n');
            var map = new TileMap(lines[0].Length, lines.Length);
            for (int y = 0; y < map.Rows; y++)
            for (int x = 0; x < map.Columns; x++)
            {
                char c = lines[y][x];
                map.tiles[y * map.Columns + x] = c switch
                {
                    '#' => Tile.Stone, '=' => Tile.Ledge, '|' => Tile.Bars, '^' => Tile.Spikes,
                    'w' => Tile.Water, 'C' => Tile.Cracked, 'G' => Tile.Gate, 'g' => Tile.Grate,
                    'u' => Tile.Updraft, 'H' => Tile.Harp, 'o' => Tile.Branch, _ => Tile.Empty
                };
                if (c == 'P')
                {
                    map.StartX = x * Size + 2;
                    map.StartY = (y + 1) * Size - 11;
                }
            }
            return map;
        }

        /// <summary>ボス部屋の足場を2マス下げ、右の壁を閉じる(HTML版の開始時の状態)。</summary>
        public void PrepareArena(int left, int right, int row0, int row1)
        {
            var moved = new System.Collections.Generic.List<(int x, int y)>();
            for (int y = Math.Max(0, row0 - 3); y <= Math.Min(Rows - 1, row1); y++)
            for (int x = Math.Max(0, left); x <= Math.Min(Columns - 1, right); x++)
                if (At(x, y) == Tile.Ledge) moved.Add((x, y));
            foreach (var (x, y) in moved) Set(x, y, Tile.Empty);
            foreach (var (x, y) in moved)
            {
                int ny = Math.Min(Rows - 2, y + 2);
                if (At(x, ny) == Tile.Empty) Set(x, ny, Tile.Ledge);
                else Set(x, y, Tile.Ledge);
            }
            for (int y = row0; y <= row1; y++) Set(right, y, Tile.Stone);
        }

        public Tile At(int x, int y)
        {
            if (x < 0 || x >= Columns || y < 0) return Tile.Stone;
            return y >= Rows ? Tile.Empty : tiles[y * Columns + x];
        }

        public void Set(int x, int y, Tile tile)
        {
            if (x >= 0 && x < Columns && y >= 0 && y < Rows) tiles[y * Columns + x] = tile;
        }

        public static int Cell(double v) => (int)Math.Floor(v / Size);

        public static bool Solid(Tile t, bool seeping)
        {
            if (t == Tile.Stone || t == Tile.Cracked || t == Tile.Gate) return true;
            return (t == Tile.Bars || t == Tile.Grate) && !seeping;
        }
    }

    public enum SlimeEvent { None, Jump, Land, LandSoft, Seep, Pop, Float, Spikes, Skid, Hurt }

    /// <summary>乗れる動く足場。</summary>
    public sealed class Platform
    {
        public double X, Y, Width, Height, MoveX, MoveY, Min, Max;
        public int Direction = 1;
    }

    public sealed class SlimeMotor
    {
        public const double FloatMax = 180;
        const double Height = 11;

        public double X, Y, W = 12, H = Height, Vx, Vy, FloatGauge = FloatMax;
        /// <summary>分身。少し遅く、ふわりできない。</summary>
        public readonly bool IsChibi;
        public bool InMachine;
        public System.Collections.Generic.IReadOnlyList<Platform> Platforms;
        /// <summary>しみこみ中に装置へ入れたら true。</summary>
        public Func<SlimeMotor, bool> TryEnterMachine;
        /// <summary>ぶんれつが押され、立った状態のとき。</summary>
        public Action<SlimeMotor> SplitPressed;
        Platform ride;
        public static int MaxHp => Progress.MaxHp;
        /// <summary>ジャンプの初速の倍率。高さ1.2倍 = 初速√1.2倍。HTMLとの照合テストでは1にする。</summary>
        public static double JumpScale = Math.Sqrt(1.2);
        public int Hp { get; private set; } = MaxHp;
        /// <summary>被弾後の点滅に使う残りtick。</summary>
        public int Invincible => invincible;
        /// <summary>技の間だけ被弾しない(点滅しない無敵)。</summary>
        public int Armor;
        public int Dir = 1;
        public bool OnGround, Seeping, Floating;

        // 見た目の伸び縮み(バネ)
        public double SquashX = 1, SquashY = 1, Lean, Phase;
        public int Idle, LandTimer;

        /// <summary>このtickで起きた出来事(効果音用)。</summary>
        public SlimeEvent Event;

        readonly TileMap map;
        int coyote, jumpBuffer, drop, waterJump, seepHold, harp = -1, invincible;
        bool waterJumpUsed, floatStarted, skidding, stopped;
        double runSpeed;
        double squashVx, squashVy, leanV, safeX, safeY;
        bool hasSafe;
        double checkpointX, checkpointY;

        public SlimeMotor(TileMap map, double x, double y)
        {
            this.map = map;
            X = checkpointX = x;
            Y = checkpointY = y;
        }

        /// <summary>分身を作る(9x8)。</summary>
        public SlimeMotor(TileMap map, SlimeMotor parent) : this(map, parent.X + 1, parent.Y + 3)
        {
            IsChibi = true;
            W = 9;
            H = 8;
            Vx = parent.Dir * 1.8;
            Vy = -3;
            Dir = parent.Dir;
        }

        public void SetCheckpoint(double x, double y)
        {
            checkpointX = x;
            checkpointY = y;
        }

        public void Squash(double x, double y)
        {
            SquashX = x;
            SquashY = y;
        }

        /// <summary>装置から吐き出される。</summary>
        public void Eject(double x, double y)
        {
            InMachine = false;
            Seeping = false;
            H = Height;
            X = x;
            Y = y;
            Vx = 1.6;
            Vy = -3.2;
            Squash(.7, 1.35);
            Event = SlimeEvent.Pop;
        }

        /// <summary>分身の1tick(入力なしの移動のみ)。</summary>
        public void StepChibi()
        {
            Event = SlimeEvent.None;
            Move(default);
        }

        /// <summary>伸び縮みの更新。1tickの最後に呼ぶ。</summary>
        public void Animate(in SlimeButtons input) => UpdateSprings(input);

        public void Step(in SlimeButtons input)
        {
            Event = SlimeEvent.None;
            if (invincible > 0) invincible--;
            if (InMachine) return;
            if (Seeping)
            {
                SeepUpdate(input);
                Hazards();
            }
            else
            {
                Move(input);
                if (input.Down && OnGround && !input.Jump)
                {
                    if (++seepHold > 7) { seepHold = 0; SeepStart(); }
                }
                else seepHold = 0;
                if (input.SplitHit && !Seeping) SplitPressed?.Invoke(this);
                Hazards();
                if (Y > map.Rows * TileMap.Size + 20) { Hp = Math.Max(1, Hp - 15); Respawn(); }
                RememberSafeGround();
            }
        }

        /// <summary>やられた回数。画面側が変化を見て「やられた」画面を出す。</summary>
        public int Deaths { get; private set; }

        /// <summary>受けるダメージの倍率(ボスごとの難しさの調整)。</summary>
        public double DamageScale = 1;

        public void Heal(int amount) => Hp = Math.Min(MaxHp, Hp + amount);

        /// <summary>被弾。無敵中と装置の中は無効。fromXは相手の位置。</summary>
        public void Hurt(int damage, double fromX)
        {
            if (invincible > 0 || InMachine || Armor > 0) return;
            damage = Math.Max(1, (int)Math.Round(damage * DamageScale * Progress.GuardRate));
            Hp = Math.Max(0, Hp - damage);
            invincible = 48;
            if (!Seeping)
            {
                Vx = (X + 6 < fromX ? -1 : 1) * 2.2;
                Vy = -2.6;
            }
            SquashX = 1.16;
            SquashY = .68;
            Event = SlimeEvent.Hurt;
            // 死亡画面は後の段階。今は全回復してチェックポイントへ戻る。
            if (Hp > 0) return;
            Deaths++;
            Hp = MaxHp;
            hasSafe = false;
            Respawn();
        }

        void Move(in SlimeButtons input)
        {
            bool wet = map.At(TileMap.Cell(X + W / 2), TileMap.Cell(Y + H * .6)) == Tile.Water;
            double top = (IsChibi ? 1.2 : 1.5) * (wet ? .7 : 1) * (Floating ? 1.15 : 1);
            int mx = (input.Right ? 1 : 0) - (input.Left ? 1 : 0);
            if (mx != 0)
            {
                double turn = Vx * mx < 0 ? 1.9 : 1;
                Vx += mx * (OnGround ? .34 : .26) * turn;
                Dir = mx;
                if (Math.Abs(Vx) > top) Vx = top * Math.Sign(Vx);
            }
            else if (Math.Abs(Vx) < .2) Vx = 0;
            else Vx -= Math.Sign(Vx) * (OnGround ? .26 : .12);

            if (ride != null && ride.MoveX != 0) X += ride.MoveX;
            coyote = OnGround ? 8 : coyote - 1;
            jumpBuffer = input.JumpHit ? 9 : jumpBuffer - 1;

            if (wet) Swim(input);
            else Airborne(input);

            if (!IsChibi && OnGround) FloatGauge = Math.Min(FloatMax, FloatGauge + 3);
            if (Vy < 0) AssistCorner();
            drop = input.Down && input.JumpHit ? 8 : Math.Max(0, drop - 1);

            bool wasGround = OnGround;
            double fall = Vy;
            harp = -1;
            Collide();
            if (OnGround && harp >= 0)
            {
                Vy = -6.4 - (input.Jump ? 1 : 0);
                OnGround = false;
                coyote = 0;
                SquashX = 1.4;
                SquashY = .7;
                return;
            }
            if (!wasGround && OnGround && fall > 1.4)
            {
                double k = Math.Min(1, Math.Max(.15, (fall - 1.2) / 4.6));
                LandTimer = (int)Math.Round(6 + k * 9);
                SquashX = 1.14 + .34 * k;
                SquashY = .86 - .22 * k;
                Event = fall > 3.4 ? SlimeEvent.Land : SlimeEvent.LandSoft;
            }
        }

        void Swim(in SlimeButtons input)
        {
            if (input.JumpHit) { Vy = -2.7; SquashX = .8; SquashY = 1.25; }
            Vy = Math.Min(Vy + .09, 1.3);
            bool nearTop = map.At(TileMap.Cell(X + W / 2), TileMap.Cell(Y - 8)) != Tile.Water;
            if (nearTop && (input.JumpHit || (input.Jump && Vy < 0 && !waterJumpUsed)))
            {
                Vy = -5.8;
                waterJump = 16;
                waterJumpUsed = true;
                SquashX = .72;
                SquashY = 1.34;
                Event = SlimeEvent.Jump;
            }
            if (!input.Jump) waterJumpUsed = false;
        }

        void Airborne(in SlimeButtons input)
        {
            if (jumpBuffer > 0 && coyote > 0)
            {
                Vy = (IsChibi ? -4.7 : -5.4) * JumpScale;
                jumpBuffer = 0;
                coyote = 0;
                SquashX = .74;
                SquashY = 1.32;
                Event = SlimeEvent.Jump;
            }
            if (waterJump > 0) waterJump--;
            else if (!input.Jump && Vy < -2.3) Vy = -2.3;
            bool apex = input.Jump && Math.Abs(Vy) < .9 && !OnGround;
            Vy = Math.Min(Vy + (apex ? .17 : .26), 6);

            Floating = false;
            if (!IsChibi && input.Float && !OnGround && FloatGauge > 0 && Vy > -.5)
            {
                Floating = true;
                FloatGauge--;
                if (Vy > .46) Vy = Math.Max(.46, Vy * .79);
                if (!floatStarted) { floatStarted = true; Event = SlimeEvent.Float; }
            }
            else floatStarted = false;
        }

        // 天井の角に4px以内で当たる場合は、横へずらして通す。
        void AssistCorner()
        {
            int ty = TileMap.Cell(Y + Vy), x0 = TileMap.Cell(X + .01), x1 = TileMap.Cell(X + W - .01);
            if (x0 == x1) return;
            bool left = TileMap.Solid(map.At(x0, ty), false), right = TileMap.Solid(map.At(x1, ty), false);
            double toRight = (x0 + 1) * TileMap.Size, toLeft = x1 * TileMap.Size - W;
            if (left && !right && toRight - X <= 4 && !Blocked(toRight, Y + Vy, W, H)) X = toRight;
            else if (right && !left && X + W - x1 * TileMap.Size <= 4 && !Blocked(toLeft, Y + Vy, W, H)) X = toLeft;
        }

        bool Blocked(double x, double y, double w, double h)
        {
            for (int ty = TileMap.Cell(y); ty <= TileMap.Cell(y + h - .01); ty++)
            for (int tx = TileMap.Cell(x); tx <= TileMap.Cell(x + w - .01); tx++)
                if (TileMap.Solid(map.At(tx, ty), false)) return true;
            return false;
        }

        // X → Y の順にタイルと衝突を解く。
        void Collide()
        {
            const int T = TileMap.Size;
            if (Vx != 0)
            {
                X += Vx;
                int d = Vx > 0 ? 1 : -1;
                int tx = TileMap.Cell(d > 0 ? X + W : X);
                for (int ty = TileMap.Cell(Y); ty <= TileMap.Cell(Y + H - .01); ty++)
                {
                    if (!TileMap.Solid(map.At(tx, ty), Seeping)) continue;
                    X = d > 0 ? tx * T - W : (tx + 1) * T;
                    Vx = 0;
                    break;
                }
            }
            double previousBottom = Y + H;
            Y += Vy;
            OnGround = false;
            ride = null;
            int x0 = TileMap.Cell(X + .01), x1 = TileMap.Cell(X + W - .01);
            if (Vy >= 0)
            {
                int ty = TileMap.Cell(Y + H);
                for (int tx = x0; tx <= x1; tx++)
                {
                    var t = map.At(tx, ty);
                    bool oneWay = (t == Tile.Ledge || t == Tile.Harp || t == Tile.Branch)
                                  && previousBottom <= ty * T + .01 && drop == 0;
                    if (!TileMap.Solid(t, Seeping) && t != Tile.Wall9 && !oneWay) continue;
                    Y = ty * T - H;
                    Vy = 0;
                    OnGround = true;
                    harp = t == Tile.Harp ? tx : -1;
                    break;
                }
                if (!OnGround && !Seeping && Platforms != null) Land(previousBottom);
            }
            else
            {
                int ty = TileMap.Cell(Y);
                for (int tx = x0; tx <= x1; tx++)
                {
                    var t = map.At(tx, ty);
                    if (!TileMap.Solid(t, Seeping) && t != Tile.Wall9) continue;
                    Y = (ty + 1) * T;
                    Vy = 0;
                    break;
                }
            }
        }

        void Land(double previousBottom)
        {
            foreach (var p in Platforms)
            {
                if (X + W > p.X + 1 && X < p.X + p.Width - 1 && Y + H >= p.Y
                    && previousBottom <= p.Y + 4 + Math.Max(0, p.MoveY))
                {
                    Y = p.Y - H;
                    Vy = 0;
                    OnGround = true;
                    ride = p;
                    return;
                }
            }
        }

        void SeepStart()
        {
            Seeping = true;
            Y += H - 4;
            H = 4;
            Vx *= .5;
            Event = SlimeEvent.Seep;
        }

        void SeepUpdate(in SlimeButtons input)
        {
            int mx = (input.Right ? 1 : 0) - (input.Left ? 1 : 0);
            if (mx != 0) Dir = mx;
            Vx = mx * 1.05;
            Vy = Math.Min(Vy + .26, 5);
            Collide();
            if (TryEnterMachine != null && TryEnterMachine(this))
            {
                InMachine = true;
                return;
            }
            if (input.Down) return;
            double ny = Y + H - Height;
            if (!Blocked(X, ny, W, Height))
            {
                Stand(ny);
                SquashX = .7;
                SquashY = 1.35;
                return;
            }
            // 真上が塞がっている場合は、立てる隣の位置を探す。
            foreach (int dx in new[] { -16, 16, -32, 32 })
            {
                if (Blocked(X + dx, ny, W, Height)) continue;
                X += dx;
                Stand(ny);
                break;
            }
        }

        void Stand(double y)
        {
            Y = y;
            H = Height;
            Seeping = false;
            Event = SlimeEvent.Pop;
        }

        void Hazards()
        {
            for (int ty = TileMap.Cell(Y + 2); ty <= TileMap.Cell(Y + H - 1); ty++)
            for (int tx = TileMap.Cell(X + 2); tx <= TileMap.Cell(X + W - 2); tx++)
            {
                if (map.At(tx, ty) != Tile.Spikes || Y + H <= ty * TileMap.Size + 6) continue;
                if (invincible == 0)
                {
                    invincible = 48;
                    SquashX = 1.16;
                    SquashY = .68;
                    Event = SlimeEvent.Spikes;
                    Hp = Math.Max(0, Hp - 14);
                    if (Hp == 0) { Deaths++; Hp = MaxHp; hasSafe = false; }
                }
                Respawn();
                return;
            }
        }

        void Respawn()
        {
            X = hasSafe ? safeX : checkpointX;
            Y = hasSafe ? safeY : checkpointY;
            Vx = Vy = 0;
            if (Seeping) { Seeping = false; H = Height; }
            invincible = 60;
        }

        void RememberSafeGround()
        {
            if (!OnGround || Seeping || ride != null) return;
            int tx = TileMap.Cell(X + 6), ty = TileMap.Cell(Y + H + 2);
            for (int i = -1; i <= 1; i++)
            {
                var below = map.At(tx + i, ty);
                if (below != Tile.Stone && below != Tile.Branch) return;
                if (map.At(tx + i, ty - 1) == Tile.Spikes) return;
            }
            safeX = X;
            safeY = Y;
            hasSafe = true;
        }

        void UpdateSprings(in SlimeButtons input)
        {
            if (LandTimer > 0) LandTimer--;
            squashVx = (squashVx + (1 - SquashX) * .2) * .72;
            SquashX = Math.Min(1.65, Math.Max(.5, SquashX + squashVx));
            squashVy = (squashVy + (1 - SquashY) * .2) * .72;
            SquashY = Math.Min(1.65, Math.Max(.5, SquashY + squashVy));
            if (!IsChibi && !Seeping && !InMachine && OnGround) Jiggle((input.Right ? 1 : 0) - (input.Left ? 1 : 0));
            double lean = Seeping ? 0 : Math.Min(2.6, Math.Max(-2.6, Vx * 1.5));
            leanV = (leanV + (lean - Lean) * .18) * .78;
            Lean += leanV;
            bool moving = Math.Abs(Vx) > .15 || (!OnGround && !Seeping);
            bool pressed = input.Left || input.Right || input.Jump || input.Down || input.Up || input.Float;
            Idle = moving || pressed || Seeping ? 0 : Idle + 1;
            if (OnGround && !Seeping && Math.Abs(Vx) > .2) Phase += Math.Abs(Vx) * .5;
        }

        // 地上で切り返した瞬間と、走りから止まった瞬間のぷるん。
        void Jiggle(int direction)
        {
            runSpeed = Math.Max(Math.Abs(Vx), runSpeed * .9);
            if (direction != 0 && Vx * direction < -.6)
            {
                if (!skidding) { skidding = true; SquashX += .1; SquashY -= .07; Event = SlimeEvent.Skid; }
            }
            else if (direction == 0 || Vx * direction > .3) skidding = false;
            if (runSpeed > 1 && Math.Abs(Vx) < .45)
            {
                if (!stopped) { stopped = true; SquashX += .07; SquashY -= .05; }
            }
            else if (Math.Abs(Vx) > .7) stopped = false;
        }

        /// <summary>描画する伸び縮みの倍率(HTML版 bodyScale)。</summary>
        public void BodyScale(int tick, out double sx, out double sy)
        {
            sx = SquashX;
            sy = SquashY;
            if (Seeping) return;
            if (Floating) { sx *= 1.38; sy *= .72; }
            else if (OnGround)
            {
                double speed = Math.Abs(Vx);
                if (speed > .3)
                {
                    double wobble = Math.Sin(Phase * .75) * .07 * Math.Min(1, speed / 1.2);
                    sx *= 1 + wobble;
                    sy *= 1 - wobble;
                }
                else
                {
                    bool asleep = Idle > 700;
                    double breath = Math.Sin(tick * (asleep ? .035 : .08)) * (asleep ? .06 : .035);
                    sy *= 1 + breath;
                    sx *= 1 - breath * .5;
                }
            }
            else
            {
                double k = Math.Min(1, Math.Abs(Vy) / 6) * .18;
                sy *= 1 + k;
                sx *= 1 - k * .8;
            }
        }
    }
}
