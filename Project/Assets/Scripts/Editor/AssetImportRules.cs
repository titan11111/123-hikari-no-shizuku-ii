using UnityEditor;
using UnityEngine;

namespace SlimeVania.EditorTools
{
    /// <summary>書き出した素材の取り込み設定を固定する。絵はにじませず圧縮しない。</summary>
    public sealed class AssetImportRules : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Art/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 1;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 4096;
            importer.alphaIsTransparency = true;
        }

        void OnPreprocessAudio()
        {
            bool stageMusic = assetPath.StartsWith("Assets/Resources/BGM/");
            if (!assetPath.StartsWith("Assets/Audio/") && !stageMusic) return;
            var importer = (AudioImporter)assetImporter;
            var settings = importer.defaultSampleSettings;
            bool music = stageMusic || assetPath.StartsWith("Assets/Audio/BGM/");
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            settings.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            importer.defaultSampleSettings = settings;
        }
    }
}
