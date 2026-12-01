using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Импорт спрайтов пунктира и маркеров из Art/Guide: Sprite, Single, Full Rect, Bilinear, без mip-map и без сжатия.
    /// PPU 100. У guide_dash — Wrap Mode Repeat: его тайлит LineRenderer; остальные — Clamp.
    /// </summary>
    public sealed class GuideSpriteImport : AssetPostprocessor
    {
        public const string Folder = "Assets/_Project/Art/Guide/";
        public const string DashPath = Folder + "guide_dash.png";
        public const string ChevronPath = Folder + "guide_chevron.png";
        public const string TargetPath = Folder + "guide_target.png";
        public const string EndFillPath = Folder + "rope_end_fill.png";
        public const string EndOutlinePath = Folder + "rope_end_outline.png";
        public const float PixelsPerUnit = 100f;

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
            importer.wrapMode = assetPath == DashPath ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spriteBorder = Vector4.zero;
            importer.SetTextureSettings(settings);
        }
    }
}
