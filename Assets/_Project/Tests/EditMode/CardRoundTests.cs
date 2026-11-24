using System;
using System.Collections.Generic;
using System.Linq;
using CaveGame.Cards;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CaveGame.Tests
{
    public class CardRoundTests
    {
        private Texture2D _texture;
        private Sprite _sprite;

        [SetUp]
        public void SetUp()
        {
            _texture = new Texture2D(4, 4);
            _sprite = Sprite.Create(_texture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_sprite);
            Object.DestroyImmediate(_texture);
        }

        private KnotCardEntry Entry(string id, string title, bool withImage = true, bool enabled = true)
        {
            return new KnotCardEntry
            {
                knotId = id,
                title = title,
                image = withImage ? _sprite : null,
                enabled = enabled,
            };
        }

        private List<KnotCardEntry> SixKnots()
        {
            return new List<KnotCardEntry>
            {
                Entry("bowline", "Булинь"),
                Entry("clove-hitch", "Штык"),
                Entry("square", "Прямой"),
                Entry("reef", "Рифовый"),
                Entry("figure-eight", "Восьмёрка"),
                Entry("figure-nine", "Девятка"),
            };
        }

        private static CardRound Build(IEnumerable<KnotCardEntry> catalog, int pairs = 4, int seed = 1)
        {
            return CardRoundBuilder.Build(catalog, pairs, new System.Random(seed));
        }

        private static int IndexOf(IReadOnlyList<RoundCard> column, string knotId)
        {
            for (var i = 0; i < column.Count; i++)
                if (column[i].KnotId == knotId) return i;
            throw new ArgumentException($"Узла {knotId} нет в столбце");
        }

        private static string Order(CardRound round)
        {
            return string.Join(",", round.Left.Select(c => c.KnotId)) + "|" +
                   string.Join(",", round.Right.Select(c => c.KnotId));
        }

        /// <summary>Неверная пара: слева knot, справа — первая карточка с другим узлом.</summary>
        private static void Mismatch(CardRound round, string leftKnot, string rightKnot)
        {
            round.Select(CardColumn.Left, IndexOf(round.Left, leftKnot));
            var outcome = round.Select(CardColumn.Right, IndexOf(round.Right, rightKnot));
            Assert.AreEqual(CardSelectResult.Mismatch, outcome.Result);
        }

        // 1. Раунд из 4 пар: в каждом столбце 4 разных узла, у каждой правой ровно один партнёр слева.
        [Test]
        public void Build_FourPairs_DistinctKnots_OnePartnerEach()
        {
            var round = Build(SixKnots());

            Assert.AreEqual(4, round.Left.Count);
            Assert.AreEqual(4, round.Right.Count);
            Assert.AreEqual(4, round.Left.Select(c => c.KnotId).Distinct().Count());
            Assert.AreEqual(4, round.Right.Select(c => c.KnotId).Distinct().Count());
            foreach (var right in round.Right)
                Assert.AreEqual(1, round.Left.Count(l => l.KnotId == right.KnotId), right.KnotId);

            Assert.IsTrue(round.Left.All(c => c.Content.Kind == CardContentKind.Image && c.Content.Image == _sprite));
            Assert.IsTrue(round.Right.All(c => c.Content.Kind == CardContentKind.Text));
            Assert.AreEqual("Булинь", CardRoundBuilder.Build(new[] { Entry("bowline", "Булинь"), Entry("x", "Икс") }, 2,
                new System.Random(1)).Right.First(c => c.KnotId == "bowline").Content.Text);
            Assert.AreEqual(4, round.RemainingPairs);
            Assert.AreEqual(0, round.MistakeCount);
            Assert.IsNull(round.Selected);
        }

        [Test]
        public void Build_TitleFallsBackToKnotName()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.displayName = "Булинь";
            try
            {
                var entry = Entry("bowline", null);
                entry.knot = knot;
                Assert.AreEqual("Булинь", entry.Title);
                Assert.AreEqual("Штык", Entry("clove-hitch", "Штык").Title);
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }

        // 2. С фиксированным seed порядок повторяется, с другим — отличается.
        [Test]
        public void Build_SameSeed_SameOrder_OtherSeed_DiffersSomewhere()
        {
            var catalog = SixKnots();
            Assert.AreEqual(Order(Build(catalog, seed: 42)), Order(Build(catalog, seed: 42)));

            var reference = Order(Build(catalog, seed: 42));
            var differs = Enumerable.Range(1, 10).Any(seed => Order(Build(catalog, seed: seed)) != reference);
            Assert.IsTrue(differs);
            Assert.AreNotEqual(Order(Build(catalog, seed: 1)), Order(Build(catalog, seed: 2)));
        }

        // 3. Верная пара убирается, неверная — нет; ошибка записана; выделение снято.
        [Test]
        public void Select_Match_RemovesPair()
        {
            var round = Build(SixKnots());
            var knot = round.Left[0].KnotId;
            var right = IndexOf(round.Right, knot);

            Assert.AreEqual(CardSelectResult.Selected, round.Select(CardColumn.Left, 0).Result);
            var outcome = round.Select(CardColumn.Right, right);

            Assert.AreEqual(CardSelectResult.Match, outcome.Result);
            Assert.AreEqual(0, outcome.LeftIndex);
            Assert.AreEqual(right, outcome.RightIndex);
            Assert.IsTrue(round.Left[0].Removed);
            Assert.IsTrue(round.Right[right].Removed);
            Assert.AreEqual(3, round.RemainingPairs);
            Assert.AreEqual(0, round.MistakeCount);
            Assert.IsNull(round.Selected);
        }

        [Test]
        public void Select_Mismatch_KeepsCards_RecordsMistake_ClearsSelection()
        {
            var round = Build(SixKnots());
            var shown = round.Left[0].KnotId;
            var wrong = Enumerable.Range(0, 4).First(i => round.Right[i].KnotId != shown);
            var chosen = round.Right[wrong].KnotId;

            round.Select(CardColumn.Left, 0);
            var outcome = round.Select(CardColumn.Right, wrong);

            Assert.AreEqual(CardSelectResult.Mismatch, outcome.Result);
            Assert.AreEqual(0, outcome.LeftIndex);
            Assert.AreEqual(wrong, outcome.RightIndex);
            Assert.IsFalse(round.Left[0].Removed);
            Assert.IsFalse(round.Right[wrong].Removed);
            Assert.AreEqual(4, round.RemainingPairs);
            Assert.AreEqual(1, round.MistakeCount);
            Assert.AreEqual(1, round.Mistakes.Count);
            Assert.AreEqual(shown, round.Mistakes[0].ShownKnotId);
            Assert.AreEqual(chosen, round.Mistakes[0].ChosenKnotId);
            Assert.AreEqual(CardColumn.Left, round.Mistakes[0].FirstColumn);
            Assert.IsNull(round.Selected);
        }

        [Test]
        public void Select_MismatchStartingFromRight_ShownIsStillLeftCard()
        {
            var round = Build(SixKnots());
            var chosen = round.Right[0].KnotId;
            var wrong = Enumerable.Range(0, 4).First(i => round.Left[i].KnotId != chosen);

            round.Select(CardColumn.Right, 0);
            round.Select(CardColumn.Left, wrong);

            Assert.AreEqual(round.Left[wrong].KnotId, round.Mistakes[0].ShownKnotId);
            Assert.AreEqual(chosen, round.Mistakes[0].ChosenKnotId);
            Assert.AreEqual(CardColumn.Right, round.Mistakes[0].FirstColumn);
        }

        // 4. Выделение: повторное нажатие снимает; в том же столбце переносит; «справа, потом слева».
        [Test]
        public void Select_SameCardAgain_Deselects()
        {
            var round = Build(SixKnots());
            round.Select(CardColumn.Left, 1);
            Assert.AreEqual(new CardRef(CardColumn.Left, 1), round.Selected);

            Assert.AreEqual(CardSelectResult.Deselected, round.Select(CardColumn.Left, 1).Result);
            Assert.IsNull(round.Selected);
        }

        [Test]
        public void Select_OtherCardSameColumn_MovesSelection()
        {
            var round = Build(SixKnots());
            round.Select(CardColumn.Right, 0);

            var outcome = round.Select(CardColumn.Right, 2);

            Assert.AreEqual(CardSelectResult.Moved, outcome.Result);
            Assert.AreEqual(new CardRef(CardColumn.Right, 2), round.Selected);
            Assert.AreEqual(new CardRef(CardColumn.Right, 0), outcome.Previous);
            Assert.AreEqual(0, round.MistakeCount);
        }

        [Test]
        public void Select_RightThenLeft_Matches()
        {
            var round = Build(SixKnots());
            var knot = round.Right[3].KnotId;

            round.Select(CardColumn.Right, 3);
            var outcome = round.Select(CardColumn.Left, IndexOf(round.Left, knot));

            Assert.AreEqual(CardSelectResult.Match, outcome.Result);
            Assert.AreEqual(3, outcome.RightIndex);
            Assert.AreEqual(IndexOf(round.Left, knot), outcome.LeftIndex);
            Assert.AreEqual(3, round.RemainingPairs);
        }

        [Test]
        public void Select_RemovedCard_Ignored()
        {
            var round = Build(SixKnots());
            var knot = round.Left[0].KnotId;
            round.Select(CardColumn.Left, 0);
            round.Select(CardColumn.Right, IndexOf(round.Right, knot));

            Assert.AreEqual(CardSelectResult.Ignored, round.Select(CardColumn.Left, 0).Result);
            Assert.IsNull(round.Selected);

            round.Select(CardColumn.Left, 1);
            Assert.AreEqual(CardSelectResult.Ignored, round.Select(CardColumn.Right, IndexOf(round.Right, knot)).Result);
            Assert.AreEqual(new CardRef(CardColumn.Left, 1), round.Selected);
        }

        [Test]
        public void Select_IndexOutOfRange_Throws()
        {
            var round = Build(SixKnots());
            Assert.Throws<ArgumentOutOfRangeException>(() => round.Select(CardColumn.Left, 4));
            Assert.Throws<ArgumentOutOfRangeException>(() => round.Select(CardColumn.Right, -1));
        }

        // 5. После последней верной пары — RoundComplete, дальнейшие нажатия игнорируются.
        [Test]
        public void Select_LastMatch_CompletesRound_ThenIgnores()
        {
            var round = Build(SixKnots());
            var results = new List<CardSelectResult>();
            for (var i = 0; i < 4; i++)
            {
                round.Select(CardColumn.Left, i);
                results.Add(round.Select(CardColumn.Right, IndexOf(round.Right, round.Left[i].KnotId)).Result);
            }

            CollectionAssert.AreEqual(new[]
            {
                CardSelectResult.Match, CardSelectResult.Match, CardSelectResult.Match, CardSelectResult.RoundComplete,
            }, results);
            Assert.IsTrue(round.IsComplete);
            Assert.AreEqual(0, round.RemainingPairs);
            Assert.AreEqual(CardSelectResult.Ignored, round.Select(CardColumn.Left, 0).Result);
            Assert.AreEqual(CardSelectResult.Ignored, round.Select(CardColumn.Right, 2).Result);
        }

        // 6. Итог: «булинь ↔ штык» дважды и «прямой ↔ рифовый» один раз → первой идёт «булинь, штык».
        [Test]
        public void Summary_OrdersConfusedPairsByCount()
        {
            var catalog = new[]
            {
                Entry("bowline", "Булинь"), Entry("clove-hitch", "Штык"),
                Entry("square", "Прямой"), Entry("reef", "Рифовый"),
            };
            var round = Build(catalog);

            Mismatch(round, "square", "reef");
            Mismatch(round, "bowline", "clove-hitch");
            Mismatch(round, "clove-hitch", "bowline");

            var summary = round.Summarize();

            Assert.AreEqual(3, summary.MistakeCount);
            Assert.AreEqual(2, summary.ConfusedPairs.Count);
            CollectionAssert.AreEquivalent(new[] { "bowline", "clove-hitch" },
                new[] { summary.ConfusedPairs[0].KnotA, summary.ConfusedPairs[0].KnotB });
            Assert.AreEqual(2, summary.ConfusedPairs[0].Count);
            CollectionAssert.AreEquivalent(new[] { "square", "reef" },
                new[] { summary.ConfusedPairs[1].KnotA, summary.ConfusedPairs[1].KnotB });
            Assert.AreEqual(1, summary.ConfusedPairs[1].Count);
            Assert.AreEqual("Булинь", round.TitleOf("bowline"));
        }

        [Test]
        public void Summary_NoMistakes_Empty()
        {
            var summary = Build(SixKnots()).Summarize();
            Assert.AreEqual(0, summary.MistakeCount);
            Assert.AreEqual(0, summary.ConfusedPairs.Count);
        }

        // 7. Каталог с одним узлом — понятная ошибка; без картинки и выключенные в раунд не попадают.
        [Test]
        public void Build_OnePlayableKnot_ThrowsClearError()
        {
            var catalog = new[]
            {
                Entry("bowline", "Булинь"),
                Entry("clove-hitch", "Штык", withImage: false),
                Entry("square", "Прямой", enabled: false),
            };

            var error = Assert.Throws<InvalidOperationException>(() => Build(catalog));
            StringAssert.Contains("2", error.Message);
            StringAssert.Contains("1", error.Message);
        }

        [Test]
        public void Build_SkipsDisabledAndImageless()
        {
            var catalog = new[]
            {
                Entry("bowline", "Булинь"),
                Entry("clove-hitch", "Штык", withImage: false),
                Entry("square", "Прямой", enabled: false),
                Entry("reef", "Рифовый"),
                Entry("figure-eight", "Восьмёрка"),
            };

            for (var seed = 0; seed < 20; seed++)
            {
                var round = Build(catalog, seed: seed);
                Assert.AreEqual(3, round.Left.Count, "меньше N подходящих — раунд из всех");
                CollectionAssert.AreEquivalent(new[] { "bowline", "reef", "figure-eight" },
                    round.Left.Select(c => c.KnotId));
            }
        }

        [Test]
        public void Build_DuplicateKnotId_Throws()
        {
            var catalog = new[] { Entry("bowline", "Булинь"), Entry("bowline", "Беседочный"), Entry("reef", "Рифовый") };
            Assert.Throws<ArgumentException>(() => Build(catalog));
        }

        [Test]
        public void Build_PairCountBelowTwo_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Build(SixKnots(), pairs: 1));
        }

        [Test]
        public void Build_UsesSelectionStrategy()
        {
            var strategy = new FixedStrategy("reef", "square");
            var round = CardRoundBuilder.Build(SixKnots(), 4, new System.Random(1), strategy);

            CollectionAssert.AreEquivalent(new[] { "reef", "square" }, round.Left.Select(c => c.KnotId));
            Assert.AreEqual(4, strategy.RequestedCount);
            Assert.AreEqual(6, strategy.CandidateCount);
        }

        [Test]
        public void UniformSelection_ReturnsDistinctCandidates()
        {
            var candidates = SixKnots();
            var chosen = new UniformCardSelection().Choose(candidates, 4, new System.Random(3));

            Assert.AreEqual(4, chosen.Count);
            Assert.AreEqual(4, chosen.Distinct().Count());
            Assert.IsTrue(chosen.All(candidates.Contains));
        }

        [Test]
        public void Settings_PairCountNeverBelowTwo()
        {
            var settings = ScriptableObject.CreateInstance<CardModeSettings>();
            try
            {
                Assert.AreEqual(4, settings.PairCount);
                settings.pairCount = 1;
                Assert.AreEqual(2, settings.PairCount);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        private sealed class FixedStrategy : ICardSelectionStrategy
        {
            private readonly string[] _ids;
            public int RequestedCount { get; private set; }
            public int CandidateCount { get; private set; }

            public FixedStrategy(params string[] ids) => _ids = ids;

            public IReadOnlyList<KnotCardEntry> Choose(IReadOnlyList<KnotCardEntry> candidates, int count,
                System.Random random)
            {
                RequestedCount = count;
                CandidateCount = candidates.Count;
                return candidates.Where(c => _ids.Contains(c.knotId)).ToList();
            }
        }
    }
}
