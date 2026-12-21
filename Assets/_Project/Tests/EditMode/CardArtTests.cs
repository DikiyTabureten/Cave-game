using System.Collections.Generic;
using CaveGame.Cards;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Стиль экрана «Карточки»: сетка карточек по макету и её масштаб на узком экране, движение штампов
    /// и покачивания, импорт спрайтов карточек (9-slice), спрайты в настройках графики.
    /// </summary>
    public class CardArtTests
    {
        private static CardArtStyle Style => new CardArtStyle();

        [Test]
        public void SituationPicturesUseTheWidthAboveTheName()
        {
            var size = KnotCardImageRenderer.ImageSizeFor(Style);
            var picture = SituationLayout.Picture;
            float height = Mathf.Min(picture.height, picture.width * size.y / size.x);
            Assert.Greater(height, 150);
            Assert.LessOrEqual(picture.yMax, SituationLayout.Label.yMin);
            Assert.LessOrEqual(SituationLayout.Label.yMax, SituationLayout.Option(0).height);
        }

        [TestCase(1920, 1080)]
        [TestCase(978, 2120)]
        [TestCase(2120, 978)]
        [TestCase(1600, 1200)]
        public void SituationFitsWithQuestionFourImagesAndTieButton(int width, int height)
        {
            var layout = new SituationLayout(new Vector2(width, height), Style);
            var rects = new List<Rect> { SituationLayout.Question, SituationLayout.Tie };
            for (int i = 0; i < 4; i++) rects.Add(SituationLayout.Option(i));
            for (int i = 0; i < rects.Count; i++)
            {
                var min = layout.TopLeft + rects[i].min * layout.Scale;
                var max = layout.TopLeft + rects[i].max * layout.Scale;
                Assert.GreaterOrEqual(min.x, Style.sideMargin - .01f);
                Assert.GreaterOrEqual(min.y, Style.tableTop - .01f);
                Assert.LessOrEqual(max.x, width - Style.sideMargin + .01f);
                Assert.LessOrEqual(max.y, height);
                for (int j = 0; j < i; j++) Assert.IsFalse(rects[i].Overlaps(rects[j]));
            }
        }

        [Test]
        public void Grid_Pc16x9_MatchesMockup()
        {
            var layout = CardGridLayout.Compute(new Vector2(1920f, 1080f), 4, Style);

            Assert.AreEqual(1f, layout.Scale, 1e-4f, "на 16:9 сетка в натуральную величину");
            AssertNear(new Vector2(470f, 282f), layout.CardTopLeftOnScreen(CardColumn.Left, 0));
            AssertNear(new Vector2(1010f, 282f), layout.CardTopLeftOnScreen(CardColumn.Right, 0));
            AssertNear(new Vector2(470f, 282f + 172f), layout.CardTopLeftOnScreen(CardColumn.Left, 1));
            AssertNear(new Vector2(1010f, 282f + 3 * 172f), layout.CardTopLeftOnScreen(CardColumn.Right, 3));
            AssertNear(new Vector2(440f, 150f), layout.CardSizeOnScreen);
        }

        // Холст 1920×1080, Match 0.5: телефон 1080×2340 вертикально — около 978×2120, горизонтально — 2120×978.
        private static IEnumerable<TestCaseData> Screens()
        {
            yield return new TestCaseData(new Vector2(1920f, 1080f)).SetName("Grid_FourPairs_Fits_Pc16x9");
            yield return new TestCaseData(new Vector2(978f, 2120f)).SetName("Grid_FourPairs_Fits_Phone9x19_5");
            yield return new TestCaseData(new Vector2(2120f, 978f)).SetName("Grid_FourPairs_Fits_Phone19_5x9");
            yield return new TestCaseData(new Vector2(1600f, 1200f)).SetName("Grid_FourPairs_Fits_Tablet4x3");
        }

        [TestCaseSource(nameof(Screens))]
        public void Grid_FourPairs_FitsOnScreen_NoOverlap_FingerSized(Vector2 screen)
        {
            var style = Style;
            var layout = CardGridLayout.Compute(screen, 4, style);
            var area = CardGridLayout.TableArea(screen, style);

            Assert.That(layout.Scale, Is.GreaterThan(0f).And.LessThanOrEqualTo(style.maxGridScale + 1e-4f));
            Assert.That(layout.CardSizeOnScreen.y, Is.GreaterThanOrEqualTo(UiFactory.MinButtonHeight), "высота под палец");
            // Пропорции карточки сохраняются.
            Assert.AreEqual(style.cardSize.x / style.cardSize.y, layout.CardSizeOnScreen.x / layout.CardSizeOnScreen.y, 1e-3f);

            // Наклон ±maxTilt: прямоугольник карточки расширяется на половину проекции повёрнутой стороны.
            float tilt = style.maxTilt * Mathf.Deg2Rad;
            var size = layout.CardSizeOnScreen;
            var grow = new Vector2(size.y * Mathf.Sin(tilt), size.x * Mathf.Sin(tilt)) * 0.5f;

            var rects = new List<Rect>();
            for (int row = 0; row < 4; row++)
            {
                foreach (var column in new[] { CardColumn.Left, CardColumn.Right })
                {
                    var rect = new Rect(layout.CardTopLeftOnScreen(column, row) - grow, size + 2f * grow);
                    // Уголок наклонённой карточки может зайти в боковой отступ, но не за край экрана.
                    Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(area.xMin - grow.x - 1e-3f), "внутри стола слева");
                    Assert.That(rect.xMax, Is.LessThanOrEqualTo(area.xMax + grow.x + 1e-3f), "внутри стола справа");
                    Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(0f), "на экране");
                    Assert.That(rect.xMax, Is.LessThanOrEqualTo(screen.x), "на экране");
                    Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(area.yMin - grow.y - 1e-3f), "внутри стола сверху");
                    Assert.That(rect.yMax, Is.LessThanOrEqualTo(area.yMax + grow.y + 1e-3f), "внутри стола снизу");
                    foreach (var other in rects) Assert.IsFalse(rect.Overlaps(other), "карточки не перекрываются");
                    rects.Add(rect);
                }
            }
        }

        [Test]
        public void Grid_LargeScreen_NotLargerThanMockup()
        {
            var layout = CardGridLayout.Compute(new Vector2(3000f, 2000f), 4, Style);
            Assert.AreEqual(Style.maxGridScale, layout.Scale, 1e-4f);
        }

        [Test]
        public void Grid_FewerRows_CenteredInTable()
        {
            var style = Style;
            var screen = new Vector2(1920f, 1080f);
            var layout = CardGridLayout.Compute(screen, 2, style);
            var area = CardGridLayout.TableArea(screen, style);

            float top = layout.CardTopLeftOnScreen(CardColumn.Left, 0).y;
            float bottom = layout.CardTopLeftOnScreen(CardColumn.Left, 1).y + layout.CardSizeOnScreen.y;
            Assert.AreEqual(area.center.y, (top + bottom) * 0.5f, 1e-3f);
        }

        [Test]
        public void HeaderInset_PcMatchesMockup_NarrowShrinks()
        {
            var style = Style;
            Assert.AreEqual(style.headerInsetMax, CardGridLayout.HeaderInset(1920f, style), 1e-3f);
            float narrow = CardGridLayout.HeaderInset(978f, style);
            Assert.That(narrow, Is.LessThan(style.headerInsetMax).And.GreaterThanOrEqualTo(style.headerInsetMin));
        }

        [Test]
        public void StampScale_FromStartToOne()
        {
            Assert.AreEqual(1.4f, CardMotion.StampScale(0f, 0.12f, 1.4f), 1e-4f);
            Assert.AreEqual(1f, CardMotion.StampScale(0.12f, 0.12f, 1.4f), 1e-4f);
            Assert.AreEqual(1f, CardMotion.StampScale(1f, 0.12f, 1.4f), 1e-4f);
            Assert.AreEqual(1f, CardMotion.StampScale(0f, 0f, 1.4f), 1e-4f, "нулевая длительность — сразу на месте");
            float middle = CardMotion.StampScale(0.06f, 0.12f, 1.4f);
            Assert.That(middle, Is.GreaterThan(1f).And.LessThan(1.4f));
        }

        [Test]
        public void Shake_StartsAndEndsAtRest_WithGivenOscillations()
        {
            const float duration = 0.35f;
            const int oscillations = 3;
            Assert.AreEqual(0f, CardMotion.Shake(0f, duration, oscillations), 1e-4f);
            Assert.AreEqual(0f, CardMotion.Shake(duration, duration, oscillations), 1e-4f);
            Assert.AreEqual(0f, CardMotion.Shake(1f, duration, oscillations), 1e-4f);

            // Полное колебание — два перехода через ноль; 3 колебания — 5 смен знака внутри интервала.
            int signChanges = 0;
            float previous = 0f;
            for (int i = 1; i < 1000; i++)
            {
                float value = CardMotion.Shake(duration * i / 1000f, duration, oscillations);
                Assert.That(Mathf.Abs(value), Is.LessThanOrEqualTo(1f));
                if (previous != 0f && Mathf.Sign(value) != Mathf.Sign(previous) && value != 0f) signChanges++;
                if (value != 0f) previous = value;
            }
            Assert.AreEqual(2 * oscillations - 1, signChanges);
        }

        [Test]
        public void Tilt_WithinLimit()
        {
            var random = new System.Random(7);
            for (int i = 0; i < 200; i++)
            {
                Assert.That(Mathf.Abs(CardMotion.RandomTilt(random, 1f)), Is.LessThanOrEqualTo(1f));
            }
        }

        [Test]
        public void Counters_Text()
        {
            Assert.AreEqual("Пары: 1 / 4", CardTexts.PairsCounter(1, 4));
            Assert.AreEqual("Ошибки: 0", CardTexts.MistakeCounter(0));
        }

        private static readonly string[] CardSprites =
        {
            "card_idle", "card_selected", "card_correct", "card_wrong"
        };

        [TestCaseSource(nameof(CardSprites))]
        public void CardSprite_Imported_As9Slice(string name)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(CardSpriteImport.Folder + name + ".png");
            Assert.IsNotNull(sprite, name);
            // Vector4: левая, нижняя, правая, верхняя.
            Assert.AreEqual(new Vector4(48f, 56f, 62f, 60f), sprite.border);
            Assert.AreEqual(100f, sprite.pixelsPerUnit, 1e-3f, "1 пиксель спрайта = 1 единица холста 1920×1080");
            Assert.AreEqual(new Vector2(520f, 230f), sprite.rect.size);
        }

        [TestCase("stamp_correct")]
        [TestCase("stamp_wrong")]
        public void StampSprite_Imported(string name)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(CardSpriteImport.Folder + name + ".png");
            Assert.IsNotNull(sprite, name);
            Assert.AreEqual(Vector4.zero, sprite.border);
            Assert.AreEqual(new Vector2(80f, 80f), sprite.rect.size);
        }

        [Test]
        public void ArtStyleSettings_HasCardSpritesAndBackground()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ArtStyleSettings>(ArtStyleAssets.SettingsPath);
            Assert.IsNotNull(settings);
            Assert.IsNotNull(settings.cardsBackground, "фон");
            Assert.IsNotNull(settings.cardIdle, "card_idle");
            Assert.IsNotNull(settings.cardSelected, "card_selected");
            Assert.IsNotNull(settings.cardCorrect, "card_correct");
            Assert.IsNotNull(settings.cardWrong, "card_wrong");
            Assert.IsNotNull(settings.stampCorrect, "stamp_correct");
            Assert.IsNotNull(settings.stampWrong, "stamp_wrong");
            Assert.IsNotNull(settings.cards, "параметры карточек");
        }

        [Test]
        public void CardSpriteInset_MatchesSpriteSize()
        {
            // Карточка 440×150 в спрайте 520×230 занимает x 30…470, y 44…194.
            var style = Style;
            Assert.AreEqual(520f, style.cardSize.x + style.spriteInset.x + style.spriteInset.z, 1e-3f);
            Assert.AreEqual(230f, style.cardSize.y + style.spriteInset.y + style.spriteInset.w, 1e-3f);
        }

        private static void AssertNear(Vector2 expected, Vector2 actual)
        {
            Assert.That(Vector2.Distance(expected, actual), Is.LessThan(1e-3f), $"ожидалось {expected}, получено {actual}");
        }

        [Test]
        public void AllQuestionsAndExplanationsFitAtReadableSize()
        {
            var art = AssetDatabase.LoadAssetAtPath<ArtStyleSettings>(ArtStyleAssets.SettingsPath);
            var catalog = AssetDatabase.LoadAssetAtPath<KnotCardCatalog>(KnotCardImageRenderer.CardCatalogPath);
            var deck = new SituationDeck();
            var random = new System.Random(42);
            var label = new GameObject("Question", typeof(RectTransform)).AddComponent<UnityEngine.UI.Text>();
            try
            {
                label.font = art.buttonFont;
                label.fontSize = 26;
                label.rectTransform.sizeDelta = SituationLayout.QuestionText.size;
                for (int i = 0; i < 38; i++)
                {
                    var round = deck.Deal(catalog.entries, random);
                    foreach (var text in new[] { round.Question, round.Explanation })
                    {
                        label.text = text;
                        Assert.Greater(label.preferredHeight, 0, text);
                        Assert.LessOrEqual(label.preferredHeight, SituationLayout.QuestionText.height, text);
                    }
                }
            }
            finally { Object.DestroyImmediate(label.gameObject); }
        }

        [Test]
        public void NotebookTextHasFullInkAndRoomForTheTitle()
        {
            var saved = AssetDatabase.LoadAssetAtPath<ArtStyleSettings>(ArtStyleAssets.SettingsPath);
            foreach (var style in new[] { Style, saved.cards })
            {
                Assert.AreEqual(1f, style.subtitleAlpha);
                Assert.AreEqual(1f, style.counterAlpha);
                Assert.GreaterOrEqual(style.subtitleSize, 28);
                Assert.GreaterOrEqual(style.counterSize, 28);
                foreach (float width in new[] { 978f, 1600f, 1920f, 2120f })
                {
                    float inset = CardGridLayout.CounterInset(width, style);
                    Assert.GreaterOrEqual(inset, style.sideMargin);
                    Assert.GreaterOrEqual(width - 2 * (inset + CardGridLayout.CounterWidth), 400f);
                }
            }
        }
    }
}
