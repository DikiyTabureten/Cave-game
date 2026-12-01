using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Шрифты Bitter и Fira Sans: ассеты на месте, подключены в настройках графики,
    /// импортированы динамическими и содержат кириллицу с «Ё/ё» и типографские знаки.
    /// </summary>
    public class FontAssetTests
    {
        private const string Sample = "«Какой узел здесь нужен? Ёж, ёлка — 1/4…»";

        private static readonly string[] FontPaths =
        {
            ArtStyleAssets.HeadingFontPath,
            ArtStyleAssets.BodyFontPath,
            ArtStyleAssets.ButtonFontPath
        };

        [TestCaseSource(nameof(FontPaths))]
        public void Font_Exists_AndHasSampleCharacters(string path)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(path);
            Assert.IsNotNull(font, $"Шрифт не найден: {path}");
            AssertHasAll(path, Sample);
        }

        [TestCaseSource(nameof(FontPaths))]
        public void Font_HasRequiredCharacterSet(string path)
        {
            AssertHasAll(path, ArtStyleSettings.RequiredCharacters);
        }

        /// <summary>Проверка самой проверки: символов, которых в шрифтах нет, она не находит.</summary>
        [TestCaseSource(nameof(FontPaths))]
        public void CmapCheck_RejectsMissingCharacters(string path)
        {
            var cmap = TrueTypeCmap.Load(path);
            Assert.IsFalse(cmap.Has('漢'));
            Assert.IsFalse(cmap.Has(''));
        }

        [TestCaseSource(nameof(FontPaths))]
        public void Font_IsDynamic_WithFontDataIncluded(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TrueTypeFontImporter;
            Assert.IsNotNull(importer, $"Нет импортёра шрифта: {path}");
            Assert.AreEqual(FontTextureCase.Dynamic, importer.fontTextureCase, "Атлас должен быть динамическим");
            Assert.IsTrue(importer.includeFontData, "Данные шрифта должны попадать в сборку (WebGL)");
        }

        [TestCaseSource(nameof(FontPaths))]
        public void Font_LicenseLiesNextToIt(string path)
        {
            string folder = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            string license = path.Contains("Bitter") ? "OFL-Bitter.txt" : "OFL-FiraSans.txt";
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<TextAsset>($"{folder}/{license}"),
                $"Лицензия {license} должна лежать рядом со шрифтом");
        }

        [Test]
        public void ArtStyleSettings_ReferencesFonts()
        {
            var settings = ArtStyleAssets.CreateOrLoadSettings();
            Assert.IsNotNull(settings);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Font>(ArtStyleAssets.HeadingFontPath), settings.headingFont);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Font>(ArtStyleAssets.BodyFontPath), settings.bodyFont);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Font>(ArtStyleAssets.ButtonFontPath), settings.buttonFont);
        }

        [Test]
        public void ArtStyleSettings_FallsBackToBuiltinFont_WhenNotAssigned()
        {
            Assert.IsNull(ArtStyleSettings.Heading(null));
            Assert.IsNull(ArtStyleSettings.Body(null));
            Assert.IsNull(ArtStyleSettings.Button(null));
        }

        // Font.HasCharacter у динамического шрифта отвечает «да» на любой символ, поэтому читаем cmap самого файла.
        private static void AssertHasAll(string path, string characters)
        {
            var cmap = TrueTypeCmap.Load(path);
            foreach (char c in characters)
            {
                if (char.IsWhiteSpace(c)) continue;
                Assert.IsTrue(cmap.Has(c), $"В шрифте {path} нет символа «{c}» (U+{(int)c:X4})");
            }
        }
    }
}
