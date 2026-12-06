using System;
using System.Collections.Generic;

namespace SlimeVania
{
    // 仕掛けと取得物。HTML版の spawnWorld / itemsUpdate / chibiUpdate と同じ数値と順序(敵を除く)。

    public enum WorldEvent { Coin, Drop, Chest, Check, Plate, Gate, Machine, Split, Merge }

    public sealed class Gate
    {
        public int Column, Top, Bottom;
        public bool Opening;
        /// <summary>見た目の開き具合 0→1。</summary>
        public double Open;
    }

    public sealed class Plate { public double X, Y; public bool On; }
    public sealed class Lock { public double X, Y; public int GateColumn = -1; public bool Done; public int Spin; }
    public sealed class Spot { public double X, Y; public bool Used; public int Column; }
    public sealed class Item
    {
        public double X, Y;
        public bool Silver, Dead;
        /// <summary>隠された遺物の番号(0〜5)。-1なら普通の雫・銀貨。</summary>
        public int Relic = -1;
    }

    public sealed partial class StageWorld
    {
        const int T = TileMap.Size;

        public readonly TileMap Map;
        public readonly SlimeMotor Player;
        public SlimeMotor Chibi { get; private set; }

        public readonly List<Gate> Gates = new List<Gate>();
        public readonly List<Plate> Plates = new List<Plate>();
        public readonly List<Lock> Locks = new List<Lock>();
        public readonly List<Platform> Lifts = new List<Platform>();
        public readonly List<Spot> Chests = new List<Spot>(), Checkpoints = new List<Spot>(),
            Fountains = new List<Spot>(), Exits = new List<Spot>();
        public readonly List<Item> Items = new List<Item>();

        public int Silver { get => Progress.Silver; private set => Progress.Silver = value; }
        public int Checkpoint { get; private set; } = -1;
        public bool Merging { get; private set; }
        public event Action<WorldEvent> Happened;

        Lock machine;
        readonly bool withEnemies;
        int machineTime, pickupRadius = 12;

        public StageWorld(TileMap map, string mapText, bool enemies = true)
        {
            withEnemies = enemies;
            Map = map;
            Player = new SlimeMotor(map, map.StartX, map.StartY);
            Player.SplitPressed = Split;
            Player.TryEnterMachine = EnterMachine;
            FindGates();
            Spawn(mapText.Replace("\r", "").TrimEnd('\n').Split('\n'));
            StartGrace();
        }

        void FindGates()
        {
            for (int x = 0; x < Map.Columns; x++)
            for (int y = 0; y < Map.Rows; y++)
            {
                if (Map.At(x, y) != Tile.Gate) continue;
                int top = y;
                while (y < Map.Rows && Map.At(x, y) == Tile.Gate) y++;
                Gates.Add(new Gate { Column = x, Top = top, Bottom = y - 1 });
            }
        }

        void Spawn(string[] rows)
        {
            for (int ty = 0; ty < rows.Length; ty++)
            for (int tx = 0; tx < rows[ty].Length; tx++)
            {
                double x = tx * T + 8, floor = (ty + 1) * T, left = tx * T;
                if (withEnemies)
                {
                    SpawnEnemy(rows[ty][tx], tx, x, floor);
                    SpawnBossMark(rows[ty][tx], x, left, floor);
                }
                switch (rows[ty][tx])
                {
                    case '$': Items.Add(new Item { X = x, Y = floor - 8, Silver = true }); break;
                    case 'd': Items.Add(new Item { X = x, Y = floor - 8 }); break;
                    case 'T': Chests.Add(new Spot { X = left, Y = floor, Column = tx }); break;
                    case 'S': Checkpoints.Add(new Spot { X = left, Y = floor }); break;
                    case 'F': Fountains.Add(new Spot { X = left, Y = floor }); break;
                    case 'E': Exits.Add(new Spot { X = left, Y = floor }); break;
                    case 'N': Plates.Add(new Plate { X = left, Y = floor - 3 }); break;
                    case 'K':
                        var gate = Gates.Find(g => g.Column > tx);
                        Locks.Add(new Lock { X = left, Y = floor - 14, GateColumn = gate?.Column ?? -1 });
                        break;
                    case 'm':
                        Lifts.Add(new Platform { X = left - 8, Y = ty * T + 12, Width = 32, Height = 5,
                            Min = left - 56, Max = left + 40 });
                        break;
                }
            }
        }

        /// <summary>固定tickを1つ進める。</summary>
        public void Step(in SlimeButtons input)
        {
            bool wasInMachine = Player.InMachine;
            var moved = input;
            PrepareMoves(ref moved);
            Player.Step(moved);
            if (wasInMachine) MachineUpdate();
            UpdateChibi();
            ChibiAttack();
            UpdateTongue(tonguePress);
            UpdateMoves(moved);
            if (withEnemies) UpdateArms();
            UpdateEnemies();
            if (withEnemies) { UpdateBoss(); UpdateHazards(); }
            MoveLifts();
            UpdateObjects();
            UpdateBalance();
            UpdateShots();
            Player.Animate(input);
            Chibi?.Animate(input);
        }

        void Split(SlimeMotor player)
        {
            if (Chibi != null)
            {
                Merging = true;
                Happened?.Invoke(WorldEvent.Merge);
                return;
            }
            Chibi = new SlimeMotor(Map, player) { Platforms = player.Platforms };
            chibiHp = 3;
            chibiShot = 40;
            player.Squash(1.3, .8);
            Happened?.Invoke(WorldEvent.Split);
        }

        void UpdateChibi()
        {
            if (Chibi == null) return;
            if (!Merging)
            {
                Chibi.StepChibi();
                return;
            }
            // 合体: 壁を無視して本体へ吸い寄せられる。
            double dx = Player.X - Chibi.X, dy = Player.Y + 3 - Chibi.Y;
            Chibi.Dir = dx < 0 ? -1 : 1;
            Chibi.X += Math.Max(-4, Math.Min(4, dx * .18));
            Chibi.Y += Math.Max(-4, Math.Min(4, dy * .18));
            if (Math.Abs(dx) >= 4 || Math.Abs(dy) >= 6) return;
            Chibi = null;
            Merging = false;
            Player.Heal(5);
            Player.Squash(1.35, .75);
            Happened?.Invoke(WorldEvent.Merge);
        }

        bool EnterMachine(SlimeMotor player)
        {
            foreach (var l in Locks)
            {
                if (l.Done || !Overlaps(player, l.X, l.Y, 16, 14)) continue;
                l.Done = true;
                machine = l;
                machineTime = 60;
                Happened?.Invoke(WorldEvent.Machine);
                return true;
            }
            return false;
        }

        // 歯車が回り、40tick目で扉が開き、60tickで吐き出される。
        void MachineUpdate()
        {
            machineTime--;
            if (machineTime == 40)
            {
                var gate = Gates.Find(g => g.Column == machine.GateColumn);
                if (gate != null) OpenGate(gate);
                machine.Spin = 1;
            }
            if (machineTime <= 0) Player.Eject(machine.X + 16 + 2, machine.Y + 14 - 11);
        }

        void MoveLifts()
        {
            Player.Platforms = Lifts;
            if (Chibi != null) Chibi.Platforms = Lifts;
            foreach (var l in Lifts)
            {
                double previous = l.X;
                l.X += l.Direction * .6;
                if (l.X > l.Max || l.X < l.Min) l.Direction *= -1;
                l.MoveX = l.X - previous;
            }
        }

        void UpdateObjects()
        {
            var p = Player;
            foreach (var item in Items)
            {
                if (item.Dead || ((Math.Abs(p.X + 6 - item.X) >= pickupRadius || Math.Abs(p.Y + 5 - item.Y) >= pickupRadius)
                    && !SecondOn(item.X - 6, item.Y - 6, 12, 12)))
                    continue;
                item.Dead = true;
                if (item.Relic >= 0) { Progress.GiveItem(item.Relic); if (item.Relic == 0 || item.Relic == 2 || item.Relic == 3) Player.Heal(30); RelicFound?.Invoke(item.Relic); }
                if (item.Silver) Silver += 5;
                Happened?.Invoke(item.Silver ? WorldEvent.Coin : WorldEvent.Drop);
            }
            foreach (var chest in Chests)
            {
                if (chest.Used || Math.Abs(p.X + 6 - (chest.X + 8)) >= 14 || Math.Abs(p.Y + p.H - chest.Y) >= 10) continue;
                chest.Used = true;
                // 列92の宝箱は吸い寄せ範囲が広がる装備(W02)。他の贈り物と画面表示は後のPhase。
                if (chest.Column == 92) pickupRadius = 18;
                else if (chest.Column != 42) Silver += 30;
                Happened?.Invoke(WorldEvent.Chest);
            }
            for (int i = 0; i < Checkpoints.Count; i++)
            {
                var c = Checkpoints[i];
                if (Math.Abs(p.X + 6 - (c.X + 8)) >= 14 || Math.Abs(p.Y + p.H - c.Y) >= 20 || Checkpoint == i) continue;
                Checkpoint = i;
                c.Used = true;
                p.SetCheckpoint(c.X + 2, c.Y - 11);
                Happened?.Invoke(WorldEvent.Check);
            }
            bool allOn = Plates.Count > 0;
            foreach (var plate in Plates)
            {
                bool was = plate.On;
                double x = plate.X + 2, y = plate.Y - 2;
                plate.On = (!p.Seeping && Overlaps(p, x, y, T - 4, 6)) || (Chibi != null && Overlaps(Chibi, x, y, T - 4, 6)) || SecondOn(x, y, T - 4, 6);
                if (plate.On && !was) Happened?.Invoke(WorldEvent.Plate);
                allOn &= plate.On;
            }
            if (allOn)
            {
                // HTML版と同じく、踏み続ける間は次の閉じた扉も順に開く。
                var gate = Gates.Find(g => g.Column > Plates[0].X / T && !g.Opening);
                if (gate != null) OpenGate(gate);
            }
            foreach (var l in Locks)
                if (l.Spin > 0) l.Spin++;
            foreach (var gate in Gates)
                if (gate.Opening) gate.Open = Math.Min(1, gate.Open + .025);
        }

        void OpenGate(Gate gate)
        {
            if (gate.Opening) return;
            gate.Opening = true;
            for (int y = gate.Top; y <= gate.Bottom; y++) Map.Set(gate.Column, y, Tile.Empty);
            Happened?.Invoke(WorldEvent.Gate);
        }

        static bool Overlaps(SlimeMotor m, double x, double y, double w, double h) =>
            m.X < x + w && m.X + m.W > x && m.Y < y + h && m.Y + m.H > y;
    }
}
