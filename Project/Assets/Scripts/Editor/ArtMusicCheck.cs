using UnityEditor;
using UnityEngine;

namespace SlimeVania.EditorTools
{
    /// <summary>Play中に実行: 面とボスの曲14本の読み込みと、武器屋・宝箱の見え方を Shots/ に書き出す。</summary>
    public static class ArtMusicCheck
    {
        [MenuItem("Titan/Art And Music Check")]
        public static void Run()
        {
            if (!EditorApplication.isPlaying) return;
            var log = new System.Text.StringBuilder();
            for (int i = 1; i <= 7; i++)
                foreach (var kind in new[] { "stage", "boss" })
                {
                    var clip = Resources.Load<AudioClip>("BGM/" + kind + i);
                    log.AppendLine(clip == null ? $"NG {kind}{i}" : $"OK {kind}{i} {clip.length:0.0}s {clip.loadType}");
                }
            var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
            var camera = Camera.main;
            var home = camera.transform.position;
            log.AppendLine($"target={camera.targetTexture.width}x{camera.targetTexture.height}");
            void Shot(string name, Vector3 at)
            {
                camera.transform.position = new Vector3(Mathf.Round(at.x), Mathf.Round(at.y) + 30, -10);
                camera.Render();
                var target = camera.targetTexture;
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                RenderTexture.active = null;
                System.IO.File.WriteAllBytes("../Shots/" + name + ".png", image.EncodeToPNG());
                Object.DestroyImmediate(image);
                log.AppendLine($"shot {name} at={at}");
            }
            var smith = GameObject.Find("Smith");
            if (smith != null) Shot("art_smith", smith.transform.position);
            foreach (var r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
                if (r.sprite != null && r.sprite.texture.width == 384 && r.sprite.pixelsPerUnit == 4) { Shot("art_chest", r.transform.position); break; }
            camera.transform.position = home;
            System.IO.File.WriteAllText("../Shots/artmusic.txt", log.ToString());
        }
    }
}
