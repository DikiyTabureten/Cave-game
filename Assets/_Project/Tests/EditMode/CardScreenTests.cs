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
    /// тексты итога. Раскладка стола — в <see cref="CardArtTests"/>.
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
            Assert.AreEqual("Ошибки: 0", CardTexts.MistakeCounter(0));
            Assert.AreEqual("Ошибки: 3", CardTexts.MistakeCounter(3));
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
