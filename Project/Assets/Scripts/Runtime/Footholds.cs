using UnityEngine;

namespace SlimeVania
{
    /// <summary>ボス部屋の2段目の踏み台(元の低い板の上。左右に1つずつ)。ゲーム画面だけに置き、HTMLとの一致検証の地図は変えない。</summary>
    public static class Footholds
    {
        const int Row = 9, Width = 2;
        static readonly int[] Columns = { 189, 204 };

        public static void Add(TileMap map)
        {
            var texture = new Texture2D(Width * TileMap.Size, 6, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < 6; y++)
            for (int x = 0; x < texture.width; x++)
                texture.SetPixel(x, y, y == 5 ? new Color32(0xa8, 0x7a, 0x48, 255)
                    : y == 0 || x % 16 == 0 ? new Color32(0x2c, 0x1c, 0x14, 255) : new Color32(0x6a, 0x46, 0x2c, 255));
            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, 6), new Vector2(0, 1), 1);
            foreach (int column in Columns)
            {
                for (int i = 0; i < Width; i++) map.Set(column + i, Row, Tile.Ledge);
                var renderer = new GameObject("foothold", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingOrder = 1;
                renderer.transform.position = new Vector3(column * TileMap.Size, -Row * TileMap.Size, 0);
            }
        }
    }
}
