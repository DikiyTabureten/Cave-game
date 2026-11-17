using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>
    /// Шкотовый (схема № 8): верёвка A сложена петлёй и неподвижна, конец B идёт снизу в петлю, обводит её
    /// сзади и уходит под себя. Режим «Обучение» — ход по точкам. Брамшкотовый (схема № 9, 2 оборота) — тот же рецепт.
    /// </summary>
    [TestFixture(1)]
    [TestFixture(2)]
    public class SheetBendTests
    {
        private const int Seed = 20261118;

        private readonly int _turns;
        private KnotDefinition _knot;

        public SheetBendTests(int turns)
        {
            _turns = turns;
        }

        private int TuckStep => _knot.steps.Count - 2;
        private int LastStep => _knot.steps.Count - 1;
        private Strand Bight => _knot.strands.Single(s => s.id == SheetBendRecipe.BightStrandId);
        private Strand Moving => _knot.strands.Single(s => s.id == SheetBendRecipe.MovingStrandId);

        [SetUp]
        public void SetUp()
        {
            _knot = SheetBendRecipe.CreateDefinition(_turns);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_knot);
        }

        [Test]
        public void BightIsFixed_BMovesByTracing()
        {
            CollectionAssert.IsEmpty(_knot.Validate());
            Assert.IsTrue(Bight.fixedOnly && Bight.isBight, "A — неподвижная петля");
            Assert.IsFalse(Moving.fixedOnly);
            Assert.AreEqual(Moving, _knot.PrimaryStrand, "главная прядь — ведомая B");

            // «Снизу в петлю», «обведи сзади», по шагу на каждый следующий оборот, «под себя», «затяни».
            Assert.AreEqual(3 + _turns, _knot.steps.Count);
            Assert.IsTrue(_knot.steps.All(s => s is TraceStep && s.strandId == "B"));
            foreach (var step in _knot.steps.Cast<TraceStep>())
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(step.hint));
                Assert.Greater(step.points.Count, 5);
                Assert.Greater(step.tolerance, 0f);
            }
            Assert.IsFalse(string.IsNullOrWhiteSpace(_knot.description));
        }

        [Test]
        public void StepsAreContinuous()
        {
            PolylineTests.AssertVector(Moving.startPath.Last(), _knot.Trace(0).points[0]);
            for (int i = 1; i < _knot.steps.Count; i++)
            {
                PolylineTests.AssertVector(_knot.Trace(i - 1).points.Last(), _knot.Trace(i).points[0]);
            }
        }

        [Test]
        public void CanBeTiedOnNoisyTrajectory()
        {
            var session = new KnotSession(_knot);
            var path = KnotTrajectories.Noisy(_knot, _knot.steps.Count, Seed);
            Assert.IsTrue(session.PointerDown(path[0]));
            for (int i = 1; i < path.Count; i++)
            {
                session.PointerMove(path[i]);
                Assert.IsFalse(session.IsDeviating, $"отклонение в точке {i}: {path[i]}");
            }

            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }

        [Test]
        public void OverUnder_FollowsScheme()
        {
            // Шаг 1: ПОД вершиной петли в окно, наружу НАД короткой веткой.
            AssertLayers(0, (false, "A"), (true, "A"));
            // Шаг 2: сзади вокруг обеих веток — ПОД короткой, ПОД длинной.
            AssertLayers(1, (false, "A"), (false, "A"));
            // Следующие обороты: спереди НАД обеими ветками, сзади ПОД обеими.
            for (int t = 1; t < _turns; t++) AssertLayers(1 + t, (true, "A"), (true, "A"), (false, "A"), (false, "A"));
            // «Под себя»: НАД петлёй, ПОД своей веткой шага 1.
            AssertLayers(TuckStep, (true, "A"), (false, "B"));
            var tuck = _knot.crossings.Single(c => c.stepIndex == TuckStep && _knot.OtherStrandOf(c) == "B");
            Assert.AreEqual(0, tuck.otherStepIndex, "конец уходит под ту свою ветку, что вышла из петли");
            // «Затяни»: хвост выходит НАД короткой веткой.
            AssertLayers(LastStep, (true, "A"));
        }

        [Test]
        public void TailsOnOneSide_BTailOnSideOfFreeBranchOfA()
        {
            var axis = Bight.startPath;
            Vector2 start = axis[0];
            Vector2 forward = (axis[axis.Count - 1] - start).normalized;
            Vector2 tail = _knot.Trace(LastStep).points.Last();
            float side = forward.x * (tail - start).y - forward.y * (tail - start).x;

            // Свободный конец A — левая ветвь петли по ходу от коренной части к кончику.
            Assert.AreEqual(BightBranch.Left, SheetBendRecipe.FreeBranch);
            Assert.Greater(side, Bight.bightHalfGap, "хвост B выходит с той же стороны, что и свободный конец A");

            // Коренные части тянут в разные стороны: A — назад от кончика петли, B — вперёд.
            Vector2 bStanding = Moving.startPath[0];
            Assert.Greater(Vector2.Dot(bStanding - axis[axis.Count - 1], forward), 0f);
        }

        [Test]
        public void TypicalMistake_TailsOnDifferentSides_DoesNotPass()
        {
            // Обвести петлю в другую сторону (отражение всех шагов после первого) — хвост B уйдёт на другую сторону.
            var session = new KnotSession(_knot);
            var first = _knot.Trace(0).points;
            Assert.IsTrue(session.PointerDown(Moving.startPath.Last()));
            foreach (var point in first.Skip(1)) session.PointerMove(point);
            Assert.AreEqual(1, session.CurrentStepIndex);

            var axis = Bight.startPath;
            float mirror = axis[0].y;
            bool deviated = false;
            for (int s = 1; s < _knot.steps.Count; s++)
            {
                foreach (var point in _knot.Trace(s).points)
                {
                    session.PointerMove(new Vector2(point.x, 2f * mirror - point.y));
                    deviated |= session.IsDeviating;
                }
            }

            Assert.IsTrue(deviated, "уход с пути подсвечивается");
            Assert.AreNotEqual(KnotSessionState.Completed, session.State);
            Assert.AreEqual(1, session.CurrentStepIndex, "оборот в другую сторону не засчитан");
        }

        [Test]
        public void GrabbingBight_IsWrongStrand()
        {
            var session = new KnotSession(_knot);
            Assert.IsFalse(session.PointerDown(Bight.startPath.Last()));
            Assert.AreEqual("A", session.WrongStrandId);
        }

        private void AssertLayers(int step, params (bool over, string other)[] expected)
        {
            var actual = _knot.crossings
                .Where(c => c.stepIndex == step)
                .OrderBy(c => c.distance)
                .Select(c => (c.isOver, _knot.OtherStrandOf(c)))
                .ToArray();
            CollectionAssert.AreEqual(expected, actual, $"шаг {step + 1}");
        }
    }
}
