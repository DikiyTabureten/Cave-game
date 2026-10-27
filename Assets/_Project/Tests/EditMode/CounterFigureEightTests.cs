using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    public class CounterFigureEightTests
    {
        // Вторая верёвка повторяет шаги 3, 2 и 1 первой (вдоль хвоста A лежит её коренная часть).
        private const int FollowCount = 3;
        private const int FirstFollow = 4;

        private KnotDefinition _knot;

        [SetUp]
        public void SetUp()
        {
            _knot = CounterFigureEightRecipe.CreateDefinition();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_knot);
        }

        [Test]
        public void TwoStrands_FigureEightStepsThenFollowAlongAInStages()
        {
            Assert.AreEqual("Встречная восьмёрка", _knot.displayName);
            CollectionAssert.AreEqual(new[] { "A", "B" }, _knot.strands.Select(s => s.id).ToArray());
            CollectionAssert.IsEmpty(_knot.Validate());

            Assert.AreEqual(FirstFollow + FollowCount, _knot.steps.Count);
            Assert.IsTrue(_knot.steps.Take(FirstFollow).All(s => s is TraceStep && s.strandId == "A"));
            foreach (var step in _knot.steps.Skip(FirstFollow))
            {
                var follow = step as FollowStep;
                Assert.IsNotNull(follow);
                Assert.AreEqual("B", follow.strandId);
                Assert.AreEqual("A", follow.alongStrandId);
                Assert.IsTrue(follow.reverse);
            }
            Assert.IsTrue(_knot.steps.All(s => !string.IsNullOrWhiteSpace(s.hint)));
            Assert.AreEqual(FollowCount, _knot.steps.Skip(FirstFollow).Select(s => s.hint).Distinct().Count(),
                "у каждого этапа своя подсказка");
        }

        [Test]
        public void FollowStages_SplitAAtItsStepBoundaries_WithoutGapsOrOverlaps()
        {
            float[] lengths = Enumerable.Range(0, FirstFollow).Select(i => new Polyline(_knot.Trace(i).points).Length).ToArray();
            var stages = _knot.steps.Skip(FirstFollow).Cast<FollowStep>().ToArray();

            // Навстречу: хвост A пропущен, дальше шаги 3, 2, 1 первой верёвки.
            Assert.AreEqual(lengths[3], stages[0].trimStart, 0.01f);
            for (int k = 0; k < FollowCount; k++)
            {
                int aStep = 2 - k;
                float covered = lengths.Sum() - stages[k].trimStart - stages[k].trimEnd;
                Assert.AreEqual(lengths[aStep], covered, 0.01f, $"этап {k + 1} повторяет шаг {aStep + 1} первой");
                if (k > 0) Assert.AreEqual(stages[k - 1].trimStart + lengths[aStep + 1], stages[k].trimStart, 0.01f);
            }
            Assert.AreEqual(0f, stages[FollowCount - 1].trimEnd, 0.01f, "последний этап доходит до коренной части A");
        }

        [Test]
        public void EveryStageLane_LiesBesideA_IncludingItsEnds()
        {
            // На границах этапов вторая верёвка не должна ложиться на первую.
            var state = new RopeState(_knot.strands);
            foreach (var trace in _knot.TraceSteps) state.Append(trace.strandId, trace.points);
            var a = new Polyline(state.Worked("A"));

            for (int k = FirstFollow; k < _knot.steps.Count; k++)
            {
                var checker = (FollowChecker)_knot.steps[k].CreateChecker(new StepCheckerContext(1f, 0.8f));
                checker.Begin(state);
                foreach (var end in new[] { checker.Path.Start, checker.Path.End })
                {
                    a.ClosestDistance(end, 0f, a.Length, out float gap);
                    Assert.Greater(gap, 0.2f, $"этап {k - FirstFollow + 1}: конец дорожки {end} лежит на первой верёвке");
                }
            }
        }

        [Test]
        public void StrandA_ReusesFigureEightPath()
        {
            var figureEight = FigureEightRecipe.CreateDefinition();
            try
            {
                for (int i = 0; i < 4; i++)
                {
                    CollectionAssert.AreEqual(figureEight.Trace(i).points, _knot.Trace(i).points);
                }
                Assert.AreEqual(figureEight.crossings.Count, _knot.crossings.Count);
            }
            finally
            {
                Object.DestroyImmediate(figureEight);
            }
        }

        [Test]
        public void EndOfB_LiesBesideTailOfA_NotOnIt()
        {
            Vector2 endOfB = _knot.strands[1].startPath.Last();
            var tail = new Polyline(_knot.Trace(3).points);
            tail.ClosestDistance(endOfB, 0f, tail.Length, out float gap);
            Assert.AreEqual(0.26f, gap, 0.03f);
        }

        [Test]
        public void CounterFigureEight_CanBeTiedFromStartToFinish()
        {
            var session = new KnotSession(_knot);
            Assert.IsTrue(session.PointerDown(_knot.Trace(0).points[0]));
            for (int s = 0; s < 4; s++)
            {
                var points = _knot.Trace(s).points;
                for (int i = 1; i < points.Count; i++)
                {
                    session.PointerMove(points[i]);
                    Assert.IsFalse(session.IsDeviating, $"отклонение: шаг {s + 1}, точка {i}");
                }
            }

            Assert.AreEqual("B", session.CurrentStrandId);
            Assert.IsTrue(session.PointerDown(session.EndPosition));

            // Ведём кончик B точно вдоль A навстречу — по опорной линии каждого этапа, не отпуская.
            for (int stage = 0; stage < FollowCount; stage++)
            {
                int step = session.CurrentStepIndex;
                Assert.AreEqual(FirstFollow + stage, step);
                Assert.IsTrue(session.IsHolding, "между этапами конец не нужно брать заново");
                var reference = ((FollowChecker)session.CurrentChecker).Reference;
                for (float d = 0.05f; d <= reference.Length && session.CurrentStepIndex == step; d += 0.05f)
                {
                    session.PointerMove(reference.PointAt(d));
                    Assert.IsFalse(session.IsDeviating, $"отклонение на этапе {stage + 1}, {d:0.00}");
                }
            }

            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }
    }
}
