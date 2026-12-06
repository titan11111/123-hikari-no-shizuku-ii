using System;

namespace SlimeVania
{
    // ひび割れ壁(隠し部屋の入口)。HTML版と同じ壊し方:
    //  1) 乗っ取った敵で叩く(hostSmash): 向いている側、足元から少し下までの32x34の箱
    //  2) 爆弾の爆発(P2_explode): 半径28
    public sealed partial class StageWorld
    {
        public int SecretsFound { get; private set; }
        /// <summary>壁が1マス壊れるたびに(列, 行)。見た目と土ぼこりを出す側が受ける。</summary>
        public event Action<int, int> TileBroken;
        /// <summary>1回の攻撃でひび割れ壁が1つ以上壊れたとき。</summary>
        public event Action SecretFound;

        int BreakCracked(int tx0, int ty0, int tx1, int ty1, Func<int, int, bool> inside = null)
        {
            int broken = 0;
            for (int ty = ty0; ty <= ty1; ty++)
            for (int tx = tx0; tx <= tx1; tx++)
            {
                if (Map.At(tx, ty) != Tile.Cracked || (inside != null && !inside(tx, ty))) continue;
                Map.Set(tx, ty, Tile.Empty);
                TileBroken?.Invoke(tx, ty);
                broken++;
            }
            if (broken > 0)
            {
                SecretsFound++;
                SecretFound?.Invoke();
            }
            return broken;
        }

        /// <summary>乗っ取った敵の一撃(HTML版 hostSmash の箱)。</summary>
        void SmashCracked(Enemy host, int dir)
        {
            double left = dir > 0 ? host.X + host.W - 4 : host.X - 28, top = host.Y + host.H - 30;
            BreakCracked(TileMap.Cell(left), TileMap.Cell(top), TileMap.Cell(left + 32), TileMap.Cell(top + 34 + 16));
        }

        /// <summary>爆発(HTML版 P2_explode: 半径28、マスの中心が円の中)。</summary>
        void BlastCracked(double x, double y, double radius = 28)
        {
            BreakCracked(TileMap.Cell(x - radius), TileMap.Cell(y - radius), TileMap.Cell(x + radius), TileMap.Cell(y + radius),
                (tx, ty) => Math.Sqrt(Math.Pow(tx * TileMap.Size + 8 - x, 2) + Math.Pow(ty * TileMap.Size + 8 - y, 2)) < radius);
        }
    }
}
