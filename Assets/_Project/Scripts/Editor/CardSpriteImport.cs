using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Импорт спрайтов карточек из Art/Cards: Sprite, Single, Full Rect, Bilinear, без mip-map и без сжатия
    /// (мелкие тени и рамки не мылятся). PPU 100 — 1 пиксель спрайта равен 1 единице холста 1920×1080.
    /// У card_* — 9-slice: L 48, R 62, T 60, B 56. Штампы — без границ.
    /// </summary>
    public sealed class CardSpriteImport : AssetPostprocessor
    {
        public const string Folder = "Assets/_Project/Art/Cards/";
        public const float PixelsPerUnit = 100f;

        /// <summary>Границы 9-slice карточки: левая, нижняя, правая, верхняя (порядок Unity).</summary>
        public static readonly Vector4 CardBorder = new Vector4(48f, 56f, 62f, 60f);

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

            bool isCard = System.IO.Path.GetFileName(assetPath).StartsWith("card_");
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spriteBorder = isCard ? CardBorder : Vector4.zero;
            importer.SetTextureSettings(settings);
        }
    }
}
