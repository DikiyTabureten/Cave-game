using System.Collections.Generic;
using CaveGame.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    public class TwoHalfHitchesWrapTests
    {
        private const int TurnStep = 0;
        private const int HitchesStep = 1;
        private const int TailStep = 2;

        // Где кончик пересекает коренную часть в каждом полуштыке (сначала НАД, потом ПОД — правее).
        private static readonly float[] HitchX = { -2.1f, -3.5f, -4.9f };
        private const float HitchWidth = 0.6f;
        private const float HitchHeight = 0.7f;

        private KnotDefinition _knot;

        [SetUp]
        public void SetUp()
        {
            _knot = TwoHalfHitchesWrapRecipe.CreateDefinition(TwoHalfHitchesRecipe.DefaultTailLength);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_knot);
        }

        [Test]
        public void HasThreeStepsWithRussianHints_AndIsValid()
        {
            Assert.AreEqual("Штык", _knot.displayName);
            Assert.AreEqual(3, _knot.steps.Count);
            foreach (var step in _knot.steps) Assert.IsFalse(string.IsNullOrWhiteSpace(step.hint));
            StringAssert.StartsWith("Обнеси", _knot.steps[TurnStep].hint);
            StringAssert.Contains("полуштык", _knot.steps[HitchesStep].hint);
            StringAssert.StartsWith("Затяни", _knot.steps[TailStep].hint);
            CollectionAssert.IsEmpty(_knot.Validate());
        }

        [Test]
        public void HasBarAnchor()
        {
            Assert.IsTrue(_knot.HasAnchors);
            Assert.AreEqual(AnchorShapeKind.Segment, _knot.anchors[0].shape.kind);
            Assert.Greater(Vector2.Distance(_knot.anchors[0].shape.a, _knot.anchors[0].shape.b), 0f);
            Assert.Greater(_knot.anchors[0].shape.thickness, 0f);
        }

        [Test]
        public void OtherKnotsHaveNoAnchors()
        {
            var figureEight = FigureEightRecipe.CreateDefinition();
            var bowline = BowlineRecipe.CreateDefinition();
            try
            {
                Assert.IsFalse(figureEight.HasAnchors);
                Assert.IsFalse(bowline.HasAnchors);
            }
            finally
            {
                Object.DestroyImmediate(figureEight);
                Object.DestroyImmediate(bowline);
            }
        }

        [Test]
        public void TurnAroundBar_IsOneWrap()
        {
            var turn = (WrapStep)_knot.steps[TurnStep];
            Assert.AreEqual(TwoHalfHitchesRecipe.BarAnchorId, turn.targetAnchorId);
            Assert.AreEqual(1, turn.turns);
        }

        [Test]
        public void HalfHitches_AreThreeWrapsAroundStandingPart_AwayFromBar()
        {
            var hitches = (WrapStep)_knot.steps[HitchesStep];
            Assert.AreEqual("A", hitches.targetStrandId);
            Assert.IsTrue(hitches.standingPartOnly);
            Assert.AreEqual(3, hitches.turns);
            Assert.AreEqual(WrapAdvance.AwayFromPoint, hitches.advance);
            Assert.Greater(hitches.minSpacing, 0f);
        }

        [Test]
        public void Tail_FollowsStandingPart_AwayFromBar()
        {
            var tail = (FollowStep)_knot.steps[TailStep];
            Assert.AreEqual("A", tail.alongStrandId);
            Assert.IsTrue(tail.alongStandingPart);
            Assert.IsTrue(tail.reverse, "хвост идёт от перекладины вдоль коренной");
        }

        [Test]
        public void TailLength_IsControlledByParameter()
        {
            var longer = TwoHalfHitchesWrapRecipe.CreateDefinition(TwoHalfHitchesRecipe.DefaultTailLength + 1f);
            try
            {
                Assert.AreEqual(TailLength(_knot) + 1f, TailLength(longer), 0.05f);
            }
            finally
            {
                Object.DestroyImmediate(longer);
            }
        }

        [Test]
        public void WrapSteps_HaveGuides_ThatContinueEachOther()
        {
            var turn = (WrapStep)_knot.steps[TurnStep];
            var hitches = (WrapStep)_knot.steps[HitchesStep];
            Assert.Greater(turn.guidePoints.Count, 10);
            Assert.Greater(hitches.guidePoints.Count, 30);
            PolylineTests.AssertVector(_knot.StandingPart[_knot.StandingPart.Count - 1], turn.guidePoints[0]);
            PolylineTests.AssertVector(turn.guidePoints[turn.guidePoints.Count - 1], hitches.guidePoints[0]);
            CollectionAssert.IsEmpty(_knot.Validate());
        }

        [Test]
        public void TurnGuide_GoesUnderBarThenOver()
        {
            // Пунктир сам по себе засчитывается как обнос: проверка шага и подсказка согласованы.
            var session = new KnotSession(_knot);
            Assert.IsTrue(session.PointerDown(session.EndPosition));
            FollowGuide(session, "обнос");
            Assert.AreEqual(HitchesStep, session.CurrentStepIndex);
        }

        [Test]
        public void TwoHalfHitches_CanBeTiedFromStartToFinish()
        {
            var session = new KnotSession(_knot);
            Assert.IsTrue(session.PointerDown(session.EndPosition));

            FollowGuide(session, "обнос");
            Assert.AreEqual(HitchesStep, session.CurrentStepIndex, "обнос засчитан");
            FollowGuide(session, "полуштыки");
            Assert.AreEqual(TailStep, session.CurrentStepIndex, "три полуштыка засчитаны");

            var follow = (FollowChecker)session.CurrentChecker;
            for (float d = 0.05f; d <= follow.Reference.Length && session.State != KnotSessionState.Completed; d += 0.05f)
            {
                session.PointerMove(follow.Reference.PointAt(d));
                Assert.IsFalse(session.IsDeviating, $"отклонение на хвосте, {d:0.00}");
            }

            Assert.AreEqual(KnotSessionState.Completed, session.State);
        }

        [Test]
        public void HalfHitchesFreehand_NearGuide_AreCounted()
        {
            // Полуштыки не обязаны точно повторять пунктир: «прямоугольные» витки рядом с ним тоже засчитываются.
            var session = new KnotSession(_knot);
            Assert.IsTrue(session.PointerDown(session.EndPosition));
            FollowGuide(session, "обнос");

            var points = new List<Vector2> { session.EndPosition };
            foreach (float x in HitchX)
            {
                Line(points, new Vector2(x, -HitchHeight));
                Line(points, new Vector2(x, HitchHeight));
                Line(points, new Vector2(x + HitchWidth, HitchHeight));
                Line(points, new Vector2(x + HitchWidth, -HitchHeight));
                Line(points, new Vector2(x + HitchWidth * 0.5f, -1.1f));
            }
            Move(session, points, "полуштыки");
            Assert.AreEqual(TailStep, session.CurrentStepIndex, "три полуштыка засчитаны");
        }

        [Test]
        public void HalfHitchesOnTopOfEachOther_AreNotCounted()
        {
            var session = new KnotSession(_knot);
            Assert.IsTrue(session.PointerDown(session.EndPosition));
            FollowGuide(session, "обнос");
            var points = new List<Vector2> { session.EndPosition };
            foreach (float x in new[] { -2.1f, -2.1f, -2.1f })
            {
                Line(points, new Vector2(x, -HitchHeight));
                Line(points, new Vector2(x, HitchHeight));
                Line(points, new Vector2(x + HitchWidth, HitchHeight));
                Line(points, new Vector2(x + HitchWidth, -HitchHeight));
            }
            foreach (var point in points) session.PointerMove(point);

            Assert.AreEqual(HitchesStep, session.CurrentStepIndex);
            Assert.AreEqual(1, ((WrapChecker)session.CurrentChecker).CompletedTurns);
        }

        private static float TailLength(KnotDefinition knot)
        {
            var tail = (FollowStep)knot.steps[TailStep];
            var standing = new Polyline(knot.StandingPart);
            return standing.Length - tail.trimStart - tail.trimEnd;
        }

        private static void Line(List<Vector2> points, Vector2 to, float spacing = 0.05f)
        {
            Vector2 from = points[points.Count - 1];
            int count = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / spacing));
            for (int k = 1; k <= count; k++) points.Add(Vector2.Lerp(from, to, (float)k / count));
        }

        /// <summary>Ведёт кончик точно по пунктиру текущего шага, пока шаг не сменится.</summary>
        private static void FollowGuide(KnotSession session, string stage)
        {
            int step = session.CurrentStepIndex;
            var guide = session.CurrentPath;
            Assert.IsNotNull(guide, $"{stage}: у шага нет пунктира");
            for (float d = 0.05f; d <= guide.Length && session.CurrentStepIndex == step; d += 0.05f)
            {
                session.PointerMove(guide.PointAt(d));
                Assert.IsFalse(session.IsDeviating, $"отклонение: {stage}, {d:0.00}");
            }
        }

        private static void Move(KnotSession session, List<Vector2> points, string stage)
        {
            int step = session.CurrentStepIndex;
            for (int i = 1; i < points.Count && session.CurrentStepIndex == step; i++)
            {
                session.PointerMove(points[i]);
                Assert.IsFalse(session.IsDeviating, $"отклонение: {stage}, точка {points[i]}");
            }
        }
    }
}
