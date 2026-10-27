using System.Linq;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    public class FigureEightFollowThroughTests
    {
        private KnotDefinition _knot;
        private KnotDefinition _figureEight;

        [SetUp]
        public void SetUp()
        {
            _knot = FigureEightFollowThroughRecipe.CreateDefinition();
            _figureEight = FigureEightRecipe.CreateDefinition();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_knot);
            Object.DestroyImmediate(_figureEight);
        }

        [Test]
        public void IsValid_WithRussianTexts()
        {
            Assert.AreEqual("Восьмёрка одним концом", _knot.displayName);
            Assert.IsFalse(string.IsNullOrWhiteSpace(_knot.description));
            foreach (var step in _knot.steps) Assert.IsFalse(string.IsNullOrWhiteSpace(step.hint));
            CollectionAssert.IsEmpty(_knot.Validate());
        }

        [Test]
        public void ReusesFigureEightPath()
        {
            int count = _figureEight.steps.Count;
            Assert.AreEqual(count, _knot.TraceSteps.Count);
            for (int i = 0; i < count; i++)
            {
                CollectionAssert.AreEqual(_figureEight.Trace(i).points, _knot.Trace(i).points, $"шаг {i + 1}");
            }
            CollectionAssert.AreEqual(_figureEight.StandingPart, _knot.StandingPart);
        }

        [Test]
        public void ThenWrapsCarabiner_ThenFollowsTheEightBack()
        {
            int traceCount = _figureEight.steps.Count;
            Assert.AreEqual(traceCount + 2, _knot.steps.Count);

            var wrap = (WrapStep)_knot.steps[traceCount];
            var carabiner = _knot.FindAnchor(wrap.targetAnchorId);
            Assert.AreEqual(AnchorKind.Carabiner, carabiner.kind);
            Assert.AreEqual(AnchorShapeKind.Circle, carabiner.shape.kind);
            Assert.AreEqual(1, wrap.turns);

            var follow = (FollowStep)_knot.steps[traceCount + 1];
            Assert.AreEqual("A", follow.strandId);
            Assert.AreEqual("A", follow.alongStrandId);
            Assert.AreEqual(traceCount, follow.alongSteps, "вдоль уложенной восьмёрки, без обноса");
            Assert.IsTrue(follow.reverse);
        }

        [Test]
        public void CarabinerIsBeyondTheTail_WithinReach()
        {
            Vector2 tailEnd = _knot.TraceSteps.Last().points.Last();
            var wrap = (WrapStep)_knot.steps[_figureEight.steps.Count];
            var carabiner = _knot.FindAnchor(wrap.targetAnchorId).shape;
            float distance = Vector2.Distance(tailEnd, carabiner.center);
            Assert.Greater(distance, carabiner.radius, "конец хвоста не внутри карабина");
            Assert.Less(distance, carabiner.radius + wrap.reach, "с конца хвоста можно сразу обносить");
        }

        [Test]
        public void WrapGuide_StartsAtTailEnd_AndGoesAroundCarabiner()
        {
            var wrap = (WrapStep)_knot.steps[_figureEight.steps.Count];
            var carabiner = _knot.FindAnchor(wrap.targetAnchorId).shape;
            Vector2 tailEnd = _knot.TraceSteps.Last().points.Last();

            Assert.Greater(wrap.guidePoints.Count, 30);
            PolylineTests.AssertVector(tailEnd, wrap.guidePoints[0]);
            foreach (var point in wrap.guidePoints)
            {
                Assert.Greater(Vector2.Distance(point, carabiner.center), carabiner.radius, "пунктир не заходит в карабин");
            }
        }

        [Test]
        public void FigureEightFollowThrough_CanBeTiedFromStartToFinish()
        {
            var session = new KnotSession(_knot);
            Assert.IsTrue(session.PointerDown(_knot.Trace(0).points[0]));
            for (int s = 0; s < _knot.TraceSteps.Count; s++)
            {
                var points = _knot.Trace(s).points;
                for (int i = 1; i < points.Count; i++)
                {
                    session.PointerMove(points[i]);
                    Assert.IsFalse(session.IsDeviating, $"отклонение: шаг {s + 1}, точка {i}");
                }
            }

            // Обнос карабина по пунктиру: от конца хвоста по часовой вокруг и обратно снизу.
            int wrapStep = _knot.TraceSteps.Count;
            Assert.AreEqual(wrapStep, session.CurrentStepIndex);
            var guide = session.CurrentPath;
            Assert.IsNotNull(guide, "у обноса есть пунктир");
            for (float d = 0.05f; d <= guide.Length && session.CurrentStepIndex == wrapStep; d += 0.05f)
            {
                session.PointerMove(guide.PointAt(d));
                Assert.IsFalse(session.IsDeviating, $"отклонение при обносе, {d:0.00}");
            }
            Assert.AreEqual(wrapStep + 1, session.CurrentStepIndex, "обнос засчитан");

            // Обратно вдоль восьмёрки.
            var follow = (FollowChecker)session.CurrentChecker;
            for (float d = 0.05f; d <= follow.Reference.Length && session.State != KnotSessionState.Completed; d += 0.05f)
            {
                session.PointerMove(follow.Reference.PointAt(d));
                Assert.IsFalse(session.IsDeviating, $"отклонение на повторе пути, {d:0.00}");
            }

            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }
    }
}
