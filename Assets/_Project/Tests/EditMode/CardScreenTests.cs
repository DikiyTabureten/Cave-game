using System.Collections.Generic;
using System.Linq;
using CaveGame.Cards;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Экран «Карточки» без сцены: каталог и настройки по умолчанию грузятся, раунд собирается,
    /// раскладка помещается на экран, тексты итога.
    /// </summary>
    public class CardScreenTests
    {
        [Test]
        public void DefaultCatalogAndSettings_Load_AndRoundBuilds()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<KnotCardCatalog>(KnotCardImageRenderer.CardCatalogPath);
            var settings = AssetDatabase.LoadAssetAtPath<CardModeSettings>(KnotPrototypeSceneBuilder.CardSettingsPath);
            Assert.IsNotNull(catalog, "каталог карточек");
            Assert.IsNotNull(settings, "настройки режима");
            Assert.AreEqual(4, settings.PairCount, "по умолчанию 4 пары");

            var round = CardRoundBuilder.Build(catalog.entries, settings.PairCount, new System.Random(1));

            Assert.AreEqual(4, round.Left.Count);
            Assert.AreEqual(4, round.Right.Count);
            foreach (var card in round.Left)
            {
                Assert.AreEqual(CardContentKind.Image, card.Content.Kind);
                Assert.IsNotNull(card.Content.Image, $"картинка {card.KnotId}");
            }
            foreach (var card in round.Right)
            {
                Assert.AreEqual(CardContentKind.Text, card.Content.Kind);
                Assert.IsFalse(string.IsNullOrEmpty(card.Content.Text), $"название {card.KnotId}");
            }
        }

        [Test]
        public void MenuScene_HasCardScreen_WithCatalogAndSettings()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene(KnotPrototypeSceneBuilder.MenuScenePath);
            try
            {
                var controller = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CardMatchController>())
                    .SingleOrDefault();
                Assert.IsNotNull(controller, "в главном меню есть экран карточек");
                var serialized = new SerializedObject(controller);
                Assert.IsNotNull(serialized.FindProperty("catalog").objectReferenceValue);
                Assert.IsNotNull(serialized.FindProperty("settings").objectReferenceValue);

                var menu = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MainMenuController>()).Single();
                Assert.AreSame(controller, new SerializedObject(menu).FindProperty("cards").objectReferenceValue,
                    "кнопка «Карточки» меню открывает этот экран");
            }
            finally
            {
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // Холст 1920×1080, Match 0.5: ПК 16:9 — 1920×1080; телефон 1080×2340 вертикально — около 978×2120.
        private static IEnumerable<TestCaseData> Screens()
        {
            yield return new TestCaseData(new Vector2(1920f, 1080f)).SetName("Layout_Fits_Pc16x9");
            yield return new TestCaseData(new Vector2(978f, 2120f)).SetName("Layout_Fits_PhonePortrait");
            yield return new TestCaseData(new Vector2(1600f, 1200f)).SetName("Layout_Fits_Tablet4x3");
        }

        [TestCaseSource(nameof(Screens))]
        public void Layout_FourPairs_FitsWithoutScrolling_AndFingerSized(Vector2 screen)
        {
            var area = CardTableLayout.TableArea(screen);
            var layout = CardTableLayout.Compute(area, 4);

            Assert.That(layout.CardSize.y, Is.GreaterThanOrEqualTo(CardTableLayout.MinCardHeight), "высота под палец");
            Assert.That(layout.CardSize.x, Is.GreaterThanOrEqualTo(CardTableLayout.MinCardHeight), "ширина под палец");
            Assert.That(layout.TableSize.x, Is.LessThanOrEqualTo(area.x + 1e-3f), "по ширине помещается");
            Assert.That(layout.TableSize.y, Is.LessThanOrEqualTo(area.y + 1e-3f), "по высоте помещается");

            // Карточки не налезают друг на друга и лежат внутри стола.
            var rects = new List<Rect>();
            for (int row = 0; row < 4; row++)
            {
                foreach (var column in new[] { CardColumn.Left, CardColumn.Right })
                {
                    var center = layout.CardCenter(column, row);
                    var rect = new Rect(center - layout.CardSize * 0.5f, layout.CardSize);
                    Assert.That(Mathf.Abs(rect.xMin), Is.LessThanOrEqualTo(layout.TableSize.x * 0.5f + 1e-3f));
                    Assert.That(Mathf.Abs(rect.yMin), Is.LessThanOrEqualTo(layout.TableSize.y * 0.5f + 1e-3f));
                    foreach (var other in rects) Assert.IsFalse(rect.Overlaps(other), "карточки не перекрываются");
                    rects.Add(rect);
                }
            }

            // Левый столбец левее правого, первая строка сверху.
            Assert.Less(layout.CardCenter(CardColumn.Left, 0).x, layout.CardCenter(CardColumn.Right, 0).x);
            Assert.Greater(layout.CardCenter(CardColumn.Left, 0).y, layout.CardCenter(CardColumn.Left, 3).y);
        }

        [Test]
        public void SummaryText_NoMistakes()
        {
            var round = TwoPairRound(out _);
            round.Select(CardColumn.Left, 0);
            round.Select(CardColumn.Right, IndexOf(round.Right, round.Left[0].KnotId));

            Assert.AreEqual("Без ошибок!", CardTexts.Confusions(round, round.Summarize()));
        }

        [Test]
        public void SummaryText_ListsUpToTwoPairs_ByTitle()
        {
            var left = new[]
            {
                new RoundCard("a", "Булинь", CardContent.FromText("")),
                new RoundCard("b", "Штык", CardContent.FromText("")),
                new RoundCard("c", "Прямой", CardContent.FromText("")),
                new RoundCard("d", "Рифовый", CardContent.FromText(""))
            };
            var right = left.Select(c => new RoundCard(c.KnotId, c.Title, CardContent.FromText(c.Title))).ToArray();
            var round = new CardRound(left, right);

            // a↔b дважды, c↔d один раз, a↔c один раз.
            Mistake(round, 0, 1);
            Mistake(round, 1, 0);
            Mistake(round, 2, 3);
            Mistake(round, 0, 2);

            string text = CardTexts.Confusions(round, round.Summarize());
            Assert.AreEqual("Чаще всего путаешь:\nБулинь и Штык\nПрямой и Рифовый", text);
        }

        [Test]
        public void MistakeCounter_Text()
        {
            Assert.AreEqual("Ошибок: 0", CardTexts.MistakeCounter(0));
            Assert.AreEqual("Ошибок: 3", CardTexts.MistakeCounter(3));
            Assert.AreEqual("1 ошибка", CardTexts.Mistakes(1));
            Assert.AreEqual("3 ошибки", CardTexts.Mistakes(3));
            Assert.AreEqual("5 ошибок", CardTexts.Mistakes(5));
        }

        private static void Mistake(CardRound round, int left, int right)
        {
            round.Select(CardColumn.Left, left);
            Assert.AreEqual(CardSelectResult.Mismatch, round.Select(CardColumn.Right, right).Result);
        }

        private static CardRound TwoPairRound(out RoundCard[] left)
        {
            left = new[]
            {
                new RoundCard("a", "Булинь", CardContent.FromText("")),
                new RoundCard("b", "Штык", CardContent.FromText(""))
            };
            var right = new[]
            {
                new RoundCard("b", "Штык", CardContent.FromText("Штык")),
                new RoundCard("a", "Булинь", CardContent.FromText("Булинь"))
            };
            return new CardRound(left, right);
        }

        private static int IndexOf(IReadOnlyList<RoundCard> cards, string knotId)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].KnotId == knotId) return i;
            }
            return -1;
        }
    }
}
