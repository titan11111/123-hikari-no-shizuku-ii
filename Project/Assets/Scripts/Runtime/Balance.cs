using System;
using System.Collections.Generic;

namespace SlimeVania
{
    /// <summary>敵が落とす回復の玉。HTML版 killEnemy の hp / mp の玉(35%でどちらか)。</summary>
    public sealed class Pickup { public double X, Y, Vy; public bool Mana, Dead; public int Life = 900; }

    // HTML版にあってUnity版で抜けていた回復の仕組み(泉・回復の玉)と、面の始まりの無敵。
    public sealed partial class StageWorld
    {
        public readonly List<Pickup> Pickups = new List<Pickup>();
        int fountTick;

        /// <summary>面に入ってすぐ、近くの敵に削られないように少しだけ無敵。</summary>
        void StartGrace()
        {
            if (withEnemies) Player.Armor = Math.Max(Player.Armor, 120);
        }

        void DropLoot(Enemy e)
        {
            if (!withEnemies || random.NextDouble() >= .35) return;
            Pickups.Add(new Pickup { X = e.X + e.W / 2, Y = e.Y + e.H / 2, Vy = -2.5, Mana = random.NextDouble() < .5 });
        }

        void UpdateBalance()
        {
            if (!withEnemies) return;
            var p = Player;
            foreach (var o in Pickups)
            {
                if (o.Dead) continue;
                if (--o.Life <= 0) { o.Dead = true; continue; }
                o.Vy = Math.Min(4, o.Vy + .2);
                double y = o.Y + o.Vy;
                if (o.Vy > 0 && TileMap.Solid(Map.At(TileMap.Cell(o.X), TileMap.Cell(y + 4)), false)) { o.Vy = 0; y = TileMap.Cell(y + 4) * T - 4; }
                o.Y = y;
                bool near = Math.Abs(p.X + 6 - o.X) < 14 && Math.Abs(p.Y + 5 - o.Y) < 14;
                if (!near && !SecondOn(o.X - 7, o.Y - 7, 14, 14)) continue;
                o.Dead = true;
                if (o.Mana) Gauge = Math.Min(GaugeMax, Gauge + 15);
                else p.Heal(15);
                Happened?.Invoke(WorldEvent.Drop);
            }
            Pickups.RemoveAll(o => o.Dead);
            // 泉: そばにいる間、少しずつ回復(HTML: 1tickに0.5)
            if (++fountTick % 2 != 0) return;
            foreach (var f in Fountains)
                if (Math.Abs(p.X + 6 - (f.X + 8)) < 18 && Math.Abs(p.Y + p.H - f.Y) < 20)
                {
                    p.Heal(1);
                    Gauge = Math.Min(GaugeMax, Gauge + 1);
                    if (SecondActive) SecondHp = Math.Min(60, SecondHp + 1);
                }
        }
    }
}
