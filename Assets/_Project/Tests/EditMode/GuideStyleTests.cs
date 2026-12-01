using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>Стиль пунктира: значения по умолчанию из задачи, спрайты в настройках и их импорт.</summary>
    public class GuideStyleTests
    {
        private static readonly string[] SpritePaths =
        {
            GuideSpriteImport.DashPath, GuideSpriteImport.ChevronPath, GuideSpriteImport.TargetPath,
            GuideSpriteImport.EndFillPath, GuideSpriteImport.EndOutlinePath
        };

        [Test]
        public void Defaults_MatchStyleSheet()
        {
            var style = new GuideStyle();
            Assert.AreEqual((Color)new Color32(0x1F, 0x5F, 0xB0, 0xFF), style.lineColor);
            Assert.AreEqual(0.55f, style.underlayColor.a, 1e-4f);
            Assert.AreEqual(14f, style.underlayWidth);
            Assert.AreEqual(6f, style.dashWidth);
            Assert.AreEqual(32f, style.dashPeriod);
            Assert.AreEqual(40f, style.dashSpeed);
            Assert.AreEqual(26f, style.chevronSize);
            Assert.AreEqual(48f, style.targetSize);
            Assert.AreEqual(44f, style.endDiameter);
        }

        [Test]
        public void Error_StaysRedAndFarFromGuideBlue()
        {
            var visuals = new KnotVisualSettings();
            var style = new GuideStyle();
            Color.RGBToHSV(visuals.errorColor, out float errorHue, out _, out _);
            Color.RGBToHSV(style.lineColor, out float guideHue, out _, out _);
            float distance = Mathf.Abs(Mathf.DeltaAngle(errorHue * 360f, guideHue * 360f));
            Assert.Greater(distance, 90f);
        }

        [Test]
        public void Sprites_ImportedAsSingleSprites_DashRepeats()
        {
            foreach (var path in SpritePaths)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.IsNotNull(importer, path);
                Assert.AreEqual(TextureImporterType.Sprite, importer.textureType, path);
                Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode, path);
                Assert.IsFalse(importer.mipmapEnabled, path);
                Assert.AreEqual(FilterMode.Bilinear, importer.filterMode, path);
                Assert.AreEqual(path == GuideSpriteImport.DashPath ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                    importer.wrapMode, path);
            }
        }

        [Test]
        public void SettingsAsset_HasAllGuideSprites()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ArtStyleSettings>(ArtStyleAssets.SettingsPath);
            Assert.IsNotNull(settings);
            Assert.IsNotNull(settings.guide);
            Assert.IsNotNull(settings.guide.dash);
            Assert.IsNotNull(settings.guide.chevron);
            Assert.IsNotNull(settings.guide.target);
            Assert.IsNotNull(settings.guide.endFill);
            Assert.IsNotNull(settings.guide.endOutline);
        }
    }
}
