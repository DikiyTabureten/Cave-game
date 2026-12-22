using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Подсказка шага и кнопка «Меню» на карточках: значения стиля, раскладка при 16:9 и на узком экране,
    /// высота карточки по содержимому, анимации, импорт спрайтов скотча и плашки, длина текстов шагов.
    /// </summary>
    public class HudLayoutTests
    {
        [TestCase(true, "#1A2227")]
        [TestCase(false, "#FFF2D3")]
        public void ActionLabel_ContrastsWithFill(bool primary, string expected)
        {
            Color fill = primary ? new Color32(249, 183, 65, 255) : UiFactory.ButtonColor;
            var button = UiFactory.CreateButton(null, "Action", "К карте", 32, fill, () => { });
            try
            {
                var label = button.GetComponentInChildren<UnityEngine.UI.Text>();
                Assert.AreEqual(expected, "#" + ColorUtility.ToHtmlStringRGB(label.color));
                Assert.AreEqual(fill, button.colors.selectedColor);
                Assert.AreNotEqual(fill, button.colors.pressedColor);
                Assert.IsFalse(label.raycastTarget);
            }
            finally { Object.DestroyImmediate(button.gameObject); }
        }

        private static readonly Vector2 Wide = new Vector2(1920f, 1080f);

        /// <summary>Холст телефона 9:19.5 в портрете (1080×2340) после CanvasScaler: Match 0.5.</summary>
        private static Vector2 Phone => HudLayout.CanvasSize(new Vector2(1080f, 2340f));

        [Test]
        public void Defaults_MatchStyleSheet()
        {
            var style = new HudStyle();
            Assert.AreEqual(820f, style.hintWidth);
            Assert.AreEqual(170f, style.hintMinHeight);
            Assert.AreEqual(-1f, style.hintRotation);
            Assert.AreEqual(new Vector2(236f, 96f), style.hintPosition);
            Assert.AreEqual(new Vector4(30f, 24f, 30f, 26f), style.hintPadding);
            Assert.AreEqual(46, style.titleSize);
            Assert.AreEqual(22, style.pillTextSize);
            Assert.AreEqual(26, style.hintTextSize);
            Assert.AreEqual(22, style.hintTextMinSize);
            Assert.AreEqual(1.3f, style.hintLineSpacing, 1e-5f);
            Assert.AreEqual(3, style.hintMaxLines);
            Assert.AreEqual(34f, style.pillHeight);
            Assert.AreEqual((Color)new Color32(0x2F, 0x7A, 0x3B, 0xFF), style.pillColor);
            Assert.AreEqual((Color)new Color32(0x2E, 0x28, 0x1D, 0xFF), style.ink);
            Assert.AreEqual(new Vector2(200f, 74f), style.menuSize);
            Assert.AreEqual(new Vector2(1610f, 105f), style.menuPosition);
            Assert.AreEqual(1.5f, style.menuRotation);
            Assert.AreEqual(30, style.menuTextSize);
            Assert.AreEqual(new Vector2(130f, 34f), style.tapeSize);
            Assert.Greater(style.typeSpeed, 0f);
        }

        [Test]
        public void CanvasSize_16x9_IsReference()
        {
            var size = HudLayout.CanvasSize(Wide);
            Assert.AreEqual(1920f, size.x, 0.5f);
            Assert.AreEqual(1080f, size.y, 0.5f);
        }

        [Test]
        public void Wide_PlacesCardsLikeReferenceFrame()
        {
            var layout = HudLayout.Compute(Wide, new HudStyle(), 200f);
            Assert.IsFalse(layout.Narrow);
            Assert.AreEqual(236f, layout.Hint.x, 0.5f);
            Assert.AreEqual(96f, layout.Hint.y, 0.5f);
            Assert.AreEqual(820f, layout.Hint.width, 0.5f);
            Assert.AreEqual(200f, layout.Hint.height, 0.5f);
            Assert.AreEqual(-1f, layout.HintRotation);
            Assert.AreEqual(1610f, layout.Menu.x, 0.5f);
            Assert.AreEqual(105f, layout.Menu.y, 0.5f);
            Assert.AreEqual(1.5f, layout.MenuRotation);
        }

        [Test]
        public void Narrow_HintFullWidth_NoRotation()
        {
            var style = new HudStyle();
            var canvas = Phone;
            var layout = HudLayout.Compute(canvas, style, 260f);
            Assert.IsTrue(layout.Narrow);
            Assert.AreEqual(style.narrowMargin, layout.Hint.x, 0.5f);
            Assert.AreEqual(canvas.x - 2f * style.narrowMargin, layout.Hint.width, 0.5f);
            Assert.AreEqual(0f, layout.HintRotation);
            Assert.AreEqual(canvas.x - style.narrowMargin, layout.Menu.xMax, 0.5f);
        }

        [TestCase(1920f, 1080f)]
        [TestCase(1080f, 2340f)]
        [TestCase(2340f, 1080f)]
        [TestCase(1440f, 1080f)]
        [TestCase(1280f, 800f)]
        public void HintAndMenu_DoNotOverlap_AndStayOnScreen(float screenW, float screenH)
        {
            var style = new HudStyle();
            var canvas = HudLayout.CanvasSize(new Vector2(screenW, screenH));
            var layout = HudLayout.Compute(canvas, style, 300f);

            Assert.IsFalse(layout.Hint.Overlaps(layout.Menu), $"{layout.Hint} / {layout.Menu}");
            var screen = new Rect(0f, 0f, canvas.x, canvas.y);
            AssertInside(screen, layout.Hint);
            AssertInside(screen, layout.Menu);
        }

        [Test]
        public void CardHeight_FollowsContent_WithMinimum()
        {
            var style = new HudStyle();
            // 24 + 55 + 8 + 34 + 12 + 68 + 26 = 227
            Assert.AreEqual(227f, HudLayout.HintHeight(style, 55f, 68f), 1e-3f);
            Assert.AreEqual(style.hintMinHeight, HudLayout.HintHeight(style, 10f, 0f), 1e-3f);
        }

        [Test]
        public void ContentOffsets_StackTopDown()
        {
            var style = new HudStyle();
            HudLayout.HintOffsets(style, 55f, out float pillTop, out float textTop);
            Assert.AreEqual(24f + 55f + 8f, pillTop, 1e-3f);
            Assert.AreEqual(24f + 55f + 8f + 34f + 12f, textTop, 1e-3f);
        }

        [Test]
        public void Typewriter_RevealsCharactersOverTime()
        {
            var style = new HudStyle { typeSpeed = 40f };
            Assert.AreEqual(0, HudLayout.TypedCount(style, 0f, 100));
            Assert.AreEqual(20, HudLayout.TypedCount(style, 0.5f, 100));
            Assert.AreEqual(100, HudLayout.TypedCount(style, 10f, 100));
            Assert.AreEqual(100, HudLayout.TypedCount(new HudStyle { typeSpeed = 0f }, 0f, 100), "0 — без анимации");
        }

        [Test]
        public void Typewriter_HidesRestButKeepsItForWrapping()
        {
            // Невидимый хвост остаётся в тексте: строки переносятся сразу как у полного текста, слова не «прыгают».
            Assert.AreEqual("Ве<color=#00000000>ди</color>", HudLayout.TypedText("Веди", 2));
            Assert.AreEqual("Веди", HudLayout.TypedText("Веди", 4));
            Assert.AreEqual("<color=#00000000>Веди</color>", HudLayout.TypedText("Веди", 0));
        }

        [Test]
        public void PillPop_ShrinksBackToOne()
        {
            var style = new HudStyle();
            Assert.AreEqual(style.pillPopScale, HudLayout.PillPop(style, 0f), 1e-4f);
            Assert.AreEqual(1f, HudLayout.PillPop(style, style.pillPopDuration), 1e-4f);
            Assert.AreEqual(1f, HudLayout.PillPop(style, 10f), 1e-4f);
        }

        [Test]
        public void LongestStepHint_FitsThreeLines()
        {
            var style = new HudStyle();
            var font = AssetDatabase.LoadAssetAtPath<Font>(ArtStyleAssets.BodyFontPath);
            Assert.IsNotNull(font);

            var hints = AssetDatabase.FindAssets("t:KnotDefinition", new[] { "Assets/_Project/Data/Knots" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<KnotDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .SelectMany(knot => knot.steps.Select(step => (knot.name, step.hint)))
                .Where(item => !string.IsNullOrEmpty(item.hint))
                .ToList();
            Assert.IsNotEmpty(hints);

            // Самая узкая карточка: 16:9 (820) и телефон 9:19.5 (во всю ширину).
            float width = Mathf.Min(style.hintWidth, Phone.x - 2f * style.narrowMargin)
                          - style.hintPadding.x - style.hintPadding.z;
            foreach (var (knot, hint) in hints)
            {
                // Печать прячет хвост тегом <color>: в самих текстах угловых скобок быть не должно.
                Assert.IsFalse(hint.Contains("<") || hint.Contains(">"), $"{knot}: «{hint}»");
                int lines = HudText.LineCount(font, hint, style.hintTextSize, width, style.hintLineSpacing);
                Assert.LessOrEqual(lines, style.hintMaxLines, $"{knot}: «{hint}» — {lines} строк");
            }
        }

        [Test]
        public void UiSprites_Imported_PillIsNineSliced()
        {
            var pill = (TextureImporter)AssetImporter.GetAtPath(UiSpriteImport.PillPath);
            var tape = (TextureImporter)AssetImporter.GetAtPath(UiSpriteImport.TapePath);
            Assert.IsNotNull(pill);
            Assert.IsNotNull(tape);
            foreach (var importer in new[] { pill, tape })
            {
                Assert.AreEqual(TextureImporterType.Sprite, importer.textureType);
                Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode);
                Assert.IsFalse(importer.mipmapEnabled);
            }
            Assert.AreEqual(new Vector4(20f, 18f, 20f, 18f), pill.spriteBorder);
            Assert.AreEqual(Vector4.zero, tape.spriteBorder);
        }

        [Test]
        public void SettingsAsset_HasHudSprites()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ArtStyleSettings>(ArtStyleAssets.SettingsPath);
            Assert.IsNotNull(settings);
            Assert.IsNotNull(settings.hud);
            Assert.IsNotNull(settings.hud.tape);
            Assert.IsNotNull(settings.hud.pill);
            Assert.IsNotNull(settings.cardIdle);
            Assert.IsNotNull(settings.cardSelected);
        }

        private static void AssertInside(Rect outer, Rect inner)
        {
            Assert.GreaterOrEqual(inner.xMin, outer.xMin - 0.5f, inner.ToString());
            Assert.GreaterOrEqual(inner.yMin, outer.yMin - 0.5f, inner.ToString());
            Assert.LessOrEqual(inner.xMax, outer.xMax + 0.5f, inner.ToString());
            Assert.LessOrEqual(inner.yMax, outer.yMax + 0.5f, inner.ToString());
        }
    }
}
