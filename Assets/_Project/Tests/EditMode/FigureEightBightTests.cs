using System.Collections.Generic;
using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Восьмёрка-проводник (схема № 1): путь обычной восьмёрки, но ведётся вершина изгиба сложенной вдвое верёвки.
    /// Типичная ошибка схемы («ветки перекрестились») в 2D не изображается: ветви изгиба всегда параллельны.
    /// </summary>
    public class FigureEightBightTests
    {
        private const int Seed = 20261118;

        private KnotDefinition _knot;
        private KnotDefinition _eight;

        [SetUp]
        public void SetUp()
        {
            _knot = FigureEightBightRecipe.CreateDefinition();
            _eight = FigureEightRecipe.CreateDefinition();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_knot);
            Object.DestroyImmediate(_eight);
        }

        [Test]
        public void OneMovingBight_FourTraceSteps_HintsFromScheme()
        {
            Assert.AreEqual("Восьмёрка-проводник", _knot.displayName);
            CollectionAssert.IsEmpty(_knot.Validate());
            var strand = _knot.strands.Single();
            Assert.IsTrue(strand.IsMovingBight);
            Assert.AreEqual(FigureEightBightRecipe.HalfGap, strand.bightHalfGap, 1e-5f);
            Assert.IsTrue(_knot.steps.All(s => s is TraceStep));
            CollectionAssert.AreEqual(
                new[] { "Петля: изгиб сверху", "Обведи сзади", "Теперь в петлю", "Расправь и затяни" },
                _knot.steps.Select(s => s.hint).ToArray());
            Assert.IsFalse(string.IsNullOrWhiteSpace(_knot.description));
        }

        [Test]
        public void Path_IsThePathOfFigureEight()
        {
            CollectionAssert.AreEqual(_eight.StandingPart, _knot.StandingPart);
            Assert.AreEqual(_eight.steps.Count, _knot.steps.Count);
            for (int s = 0; s < _eight.steps.Count; s++)
            {
                CollectionAssert.AreEqual(_eight.Trace(s).points, _knot.Trace(s).points, $"шаг {s}");
                Assert.AreEqual(_eight.Trace(s).tolerance, _knot.Trace(s).tolerance, 1e-5f);
            }
        }

        [Test]
        public void Crossings_AreTheCrossingsOfFigureEight()
        {
            Assert.AreEqual(_eight.crossings.Count, _knot.crossings.Count);
            for (int i = 0; i < _eight.crossings.Count; i++)
            {
                Assert.AreEqual(_eight.crossings[i].stepIndex, _knot.crossings[i].stepIndex);
                Assert.AreEqual(_eight.crossings[i].isOver, _knot.crossings[i].isOver);
                PolylineTests.AssertVector(_eight.crossings[i].position, _knot.crossings[i].position);
            }
        }

        [Test]
        public void Layers_FollowTheScheme()
        {
            // Шаг 2 схемы — НАД сдвоенной коренной, шаг 3 — ПОД ней, в петлю — над и под, вдоль изгиба чередуются.
            bool[] Layers(int step) => _knot.crossings.Where(c => c.stepIndex == step)
                .OrderBy(c => c.distance).Select(c => c.isOver).ToArray();

            CollectionAssert.AreEqual(new[] { true }, Layers(0));
            CollectionAssert.AreEqual(new[] { false }, Layers(1));
            CollectionAssert.AreEqual(new[] { true, false }, Layers(2));
            CollectionAssert.IsEmpty(Layers(3));
        }

        [TestCase(Seed)]
        [TestCase(Seed + 1)]
        [TestCase(Seed + 2)]
        public void IsPassedFromStartToEnd_OnNoisyTrajectory(int seed)
        {
            var session = new KnotSession(_knot);
            var trajectory = KnotTrajectories.Noisy(_knot, _knot.steps.Count, seed);

            Assert.IsTrue(session.PointerDown(trajectory[0]), "хват у вершины изгиба");
            foreach (var point in trajectory) session.PointerMove(point);

            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }

        [Test]
        public void GrabAtTail_IsSoftError()
        {
            var session = new KnotSession(_knot);
            string wrong = null;
            session.WrongStrandGrabbed += id => wrong = id;

            Assert.IsFalse(session.PointerDown(_knot.strands[0].BightTails()[0]));

            Assert.AreEqual(KnotAssetUtility.PrimaryStrandId, wrong);
            Assert.IsFalse(session.IsHolding);
        }

        [Test]
        public void FinalGeometry_IsDoubleLineAlongFigureEightPath()
        {
            var rope = new KnotLayout(_knot).Rope;
            var centerline = Enumerable.Range(0, rope.Count).Select(i => rope[i]).ToList();

            var bight = BightGeometry.Build(centerline, FigureEightBightRecipe.HalfGap, BightGeometry.DefaultCapSegments);

            // Ни одна точка не срезана на тесном повороте: обе ветви идут вдоль всей осевой.
            Assert.AreEqual(centerline.Count, bight.Left.Count, "левая ветвь");
            Assert.AreEqual(centerline.Count, bight.Right.Count, "правая ветвь");
            for (int i = 0; i < centerline.Count; i++)
            {
                Assert.AreEqual(FigureEightBightRecipe.HalfGap, Vector2.Distance(centerline[i], bight.Left[i]), 1e-3f);
                Assert.AreEqual(FigureEightBightRecipe.HalfGap, Vector2.Distance(centerline[i], bight.Right[i]), 1e-3f);
            }
        }

        [Test]
        public void EveryCrossing_ExpandsToFourLineCrossings_WithItsLayer()
        {
            var layout = new KnotLayout(_knot);
            foreach (var crossing in _knot.crossings)
            {
                var lines = layout.LineCrossings(_knot, crossing);
                Assert.AreEqual(4, lines.Count, $"перехлёст в {crossing.position}");
                Assert.IsTrue(lines.All(l => l.IsOver == crossing.isOver));
            }
        }

        [Test]
        public void Layout_IsFirstTwoStepsOfFigureEight_ForOtherBightKnots()
        {
            var layout = FigureEightBightRecipe.LayoutControls();

            Assert.AreEqual(2, layout.Count);
            Assert.AreEqual(2, FigureEightBightRecipe.LayoutHints.Count);
            for (int s = 0; s < layout.Count; s++)
            {
                CollectionAssert.AreEqual(FigureEightRecipe.PathControls[s], layout[s], $"шаг {s}");
            }
        }

        [Test]
        public void Compose_BuildsKnotFromLayoutAndItsOwnFinish()
        {
            var finish = new List<IReadOnlyList<Vector2>> { FigureEightRecipe.PathControls[2], FigureEightRecipe.PathControls[3] };

            var composed = FigureEightBightRecipe.Compose(finish, new[] { "В петлю", "Затяни" });
            try
            {
                Assert.IsTrue(composed.strands.Single().IsMovingBight);
                CollectionAssert.AreEqual(
                    new[] { "Петля: изгиб сверху", "Обведи сзади", "В петлю", "Затяни" },
                    composed.steps.Select(s => s.hint).ToArray());
                for (int s = 0; s < _knot.steps.Count; s++)
                {
                    CollectionAssert.AreEqual(_knot.Trace(s).points, composed.Trace(s).points, $"шаг {s}");
                }
            }
            finally
            {
                Object.DestroyImmediate(composed);
            }
        }
    }
}
