using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    public class CounterFigureEightTests
    {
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
        public void TwoStrands_FigureEightStepsThenFollowAlongA()
        {
            Assert.AreEqual("Встречная восьмёрка", _knot.displayName);
            CollectionAssert.AreEqual(new[] { "A", "B" }, _knot.strands.Select(s => s.id).ToArray());
            CollectionAssert.IsEmpty(_knot.Validate());

            Assert.AreEqual(5, _knot.steps.Count);
            Assert.IsTrue(_knot.steps.Take(4).All(s => s is TraceStep && s.strandId == "A"));
            var follow = _knot.steps[4] as FollowStep;
            Assert.IsNotNull(follow);
            Assert.AreEqual("B", follow.strandId);
            Assert.AreEqual("A", follow.alongStrandId);
            Assert.IsTrue(follow.reverse);
            Assert.IsTrue(_knot.steps.All(s => !string.IsNullOrWhiteSpace(s.hint)));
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

            // Ведём кончик B точно вдоль A навстречу — по опорной линии шага.
            var reference = ((FollowChecker)session.CurrentChecker).Reference;
            for (float d = 0.05f; d <= reference.Length && session.State != KnotSessionState.Completed; d += 0.05f)
            {
                session.PointerMove(reference.PointAt(d));
                Assert.IsFalse(session.IsDeviating, $"отклонение на повторе пути, {d:0.00}");
            }

            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }
    }
}
