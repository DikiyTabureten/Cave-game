using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Импорт фонов из Art/Backgrounds: Sprite, Single, Full Rect, Bilinear, без mip-map,
    /// Max Size 2048, сжатие High Quality. PPU — так, чтобы кадр 1080 px по высоте
    /// совпадал с кадром камеры сцены вязки: PPU = 1080 / (2 · orthographicSize).
    /// </summary>
    public sealed class BackgroundImport : AssetPostprocessor
    {
        public const string Folder = "Assets/_Project/Art/Backgrounds/";
        public const int ReferenceHeight = 1080;
        public const int MaxSize = 2048;

        public static float PixelsPerUnit(int frameHeightPixels, float orthographicSize)
        {
            return frameHeightPixels / (2f * orthographicSize);
        }

        // Меняется вместе с правилами импорта — тогда Unity переимпортирует фоны сам.
        public override uint GetVersion() => 1;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit(ReferenceHeight, KnotPrototypeSceneBuilder.CameraOrthographicSize);
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = MaxSize;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.wrapMode = TextureWrapMode.Clamp;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);
        }
    }
}
