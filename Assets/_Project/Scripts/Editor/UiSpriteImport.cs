using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Импорт спрайтов интерфейса из Art/UI: Sprite, Single, Full Rect, Bilinear, без mip-map и без сжатия, PPU 100.
    /// У pill — 9-slice: L/R 20, T/B 18. Скотч — без границ.
    /// </summary>
    public sealed class UiSpriteImport : AssetPostprocessor
    {
        public const string Folder = "Assets/_Project/Art/UI/";
        public const string TapePath = Folder + "tape.png";
        public const string PillPath = Folder + "pill.png";
        public const float PixelsPerUnit = 100f;

        /// <summary>Границы 9-slice плашки: левая, нижняя, правая, верхняя (порядок Unity).</summary>
        public static readonly Vector4 PillBorder = new Vector4(20f, 18f, 20f, 18f);

        public override uint GetVersion() => 1;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spriteBorder = assetPath == PillPath ? PillBorder : Vector4.zero;
            importer.SetTextureSettings(settings);
        }
    }
}
