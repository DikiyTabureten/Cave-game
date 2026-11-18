using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Девятка (схема № 2): раскладка восьмёрки-проводника и лишний полуоборот вокруг сдвоенной коренной перед проходом в петлю.
    /// </summary>
    public class FigureNineTests
    {
        private const int Seed = 20261118;

        // Перехлёсты осевой: петля над коренной, обвод под ней, лишний полуоборот над ней, вход в петлю и выход из неё.
        private const int ExpectedCrossings = 5;

        // Точек на последнем участке сплайна шага перед стыком со следующим шагом (с запасом).
        private const int JoinPoints = 40;

        private KnotDefinition _knot;
        private KnotDefinition _eightBight;

        [SetUp]
        public void SetUp()
        {
            _knot = FigureNineRecipe.CreateDefinition();
            _eightBight = FigureEightBightRecipe.CreateDefinition();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_knot);
            Object.DestroyImmediate(_eightBight);
        }

        [Test]
        public void OneMovingBight_FiveTraceSteps_HintsFromScheme()
        {
            Assert.AreEqual("Девятка", _knot.displayName);
            CollectionAssert.IsEmpty(_knot.Validate());
            Assert.IsTrue(_knot.strands.Single().IsMovingBight);
            Assert.IsTrue(_knot.steps.All(s => s is TraceStep));
            CollectionAssert.AreEqual(
                new[]
                {
                    "Сделай петлю", "Обведи вокруг", "Ещё один оборот — это и есть девятка", "Теперь в петлю",
                    "Расправь и затяни"
                },
                _knot.steps.Select(s => s.hint).ToArray());
            Assert.IsFalse(string.IsNullOrWhiteSpace(_knot.description));
        }

        [Test]
        public void Layout_IsTheLayoutOfFigureEightBight()
        {
            CollectionAssert.AreEqual(_eightBight.StandingPart, _knot.StandingPart);
            CollectionAssert.AreEqual(_eightBight.Trace(0).points, _knot.Trace(0).points, "шаг 0");

            // Последний участок сплайна зависит от следующей контрольной точки, а она у девятки своя.
            var eight = _eightBight.Trace(1).points;
            var nine = _knot.Trace(1).points;
            CollectionAssert.AreEqual(eight.Take(eight.Count - JoinPoints), nine.Take(eight.Count - JoinPoints), "шаг 1");
            PolylineTests.AssertVector(eight[eight.Count - 1], nine[nine.Count - 1]);
        }

        [Test]
        public void HasMoreCrossingsThanFigureEightBight()
        {
            Assert.AreEqual(ExpectedCrossings, _knot.crossings.Count);
            Assert.Greater(_knot.crossings.Count, _eightBight.crossings.Count);
        }

        [Test]
        public void Layers_AlternateAlongTheBight()
        {
            bool[] Layers(int step) => _knot.crossings.Where(c => c.stepIndex == step)
                .OrderBy(c => c.distance).Select(c => c.isOver).ToArray();

            CollectionAssert.AreEqual(new[] { true }, Layers(0));
            CollectionAssert.AreEqual(new[] { false }, Layers(1));
            CollectionAssert.AreEqual(new[] { true }, Layers(2));
            CollectionAssert.AreEqual(new[] { false, true }, Layers(3));
            CollectionAssert.IsEmpty(Layers(4));
        }

        [Test]
        public void ExtraTurn_CrossesStandingPart_BeyondTheFirstTurn()
        {
            var firstTurn = _knot.crossings.Single(c => c.stepIndex == 1);
            var extraTurn = _knot.crossings.Single(c => c.stepIndex == 2);

            Assert.AreEqual(0f, extraTurn.position.y, 0.01f, "лишний полуоборот идёт вокруг коренной");
            Assert.Less(extraTurn.position.x, firstTurn.position.x, "витки идут вдоль коренной и не ложатся друг на друга");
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
        public void GoingIntoTheLoopWithoutExtraTurn_DoesNotPassTheStep()
        {
            var session = new KnotSession(_knot);
            var trajectory = KnotTrajectories.Noisy(_eightBight, _eightBight.steps.Count, Seed);

            session.PointerDown(trajectory[0]);
            foreach (var point in trajectory) session.PointerMove(point);

            Assert.AreEqual(KnotSessionState.InProgress, session.State);
            Assert.AreEqual(2, session.CurrentStepIndex, "застревает на лишнем полуобороте");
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
    }
}
