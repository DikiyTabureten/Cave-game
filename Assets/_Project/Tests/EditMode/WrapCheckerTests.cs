using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    public class WrapCheckerTests
    {
        private static readonly Vector2 PostCenter = new Vector2(1f, -2f);
        private const float PostRadius = 0.5f;
        private const float WrapRadius = 1.2f;

        // Перекладина вдоль оси X: «слева» от неё — сверху (y > 0), «справа» — снизу.
        private static readonly Vector2 BarStart = new Vector2(-3f, 0f);
        private static readonly Vector2 BarEnd = new Vector2(3f, 0f);
        private const float Height = 0.6f;
        private const float MinSpacing = 0.2f;

        private static readonly AnchorDefinition[] Anchors =
        {
            AnchorDefinition.Circle("post", AnchorKind.Post, PostCenter, PostRadius),
            AnchorDefinition.Segment("bar", AnchorKind.Post, BarStart, BarEnd, 0.3f)
        };

        private static WrapChecker Begin(WrapStep step, RopeState state = null)
        {
            var checker = (WrapChecker)step.CreateChecker(new StepCheckerContext(1f, 0.8f, Anchors));
            checker.Begin(state);
            return checker;
        }

        private static WrapStep AroundPost(int turns, bool clockwise = true)
        {
            return new WrapStep { targetAnchorId = "post", turns = turns, clockwise = clockwise };
        }

        private static WrapStep AroundBar(int turns, WrapAdvance advance = WrapAdvance.Any, Vector2 advancePoint = default)
        {
            return new WrapStep
            {
                targetAnchorId = "bar", turns = turns, clockwise = true, minSpacing = MinSpacing,
                advance = advance, advancePoint = advancePoint
            };
        }

        /// <summary>
        /// Один виток вокруг горизонтальной линии y = 0 при clockwise = true: сверху вниз НАД линией в x,
        /// сдвиг на <paramref name="shift"/> снизу, обратно вверх ПОД линией. Точки идут густо, как от мыши.
        /// </summary>
        private static List<Vector2> LineTurn(float x, float shift)
        {
            var points = new List<Vector2>();
            AddSegment(points, new Vector2(x, Height), new Vector2(x, -Height));
            AddSegment(points, new Vector2(x, -Height), new Vector2(x + shift, -Height));
            AddSegment(points, new Vector2(x + shift, -Height), new Vector2(x + shift, Height));
            return points;
        }

        private static void AddSegment(List<Vector2> points, Vector2 from, Vector2 to, int count = 12)
        {
            for (int i = points.Count == 0 ? 0 : 1; i <= count; i++) points.Add(Vector2.Lerp(from, to, i / (float)count));
        }

        private static List<Vector2> Join(params List<Vector2>[] parts)
        {
            var points = new List<Vector2>();
            foreach (var part in parts)
            {
                // Переход между частями — тоже густыми точками, как ведёт мышь.
                if (points.Count > 0) AddSegment(points, points[points.Count - 1], part[0]);
                points.AddRange(part);
            }
            return points;
        }

        private sealed class FeedResult
        {
            public StepStatus Status;
            public int Fed;
            public bool SawDeviation;
        }

        private static FeedResult Feed(IStepChecker checker, IEnumerable<Vector2> points)
        {
            var result = new FeedResult();
            foreach (var point in points)
            {
                result.Status = checker.OnPointer(new KnotPointerSample(PointerPhase.Moved, point));
                result.Fed++;
                result.SawDeviation |= checker.IsDeviating;
                if (result.Status != StepStatus.InProgress) break;
            }
            return result;
        }

        [Test]
        public void OneClockwiseTurnAroundPost_Completes()
        {
            var points = LoopCheckerTests.Arc(PostCenter, WrapRadius, true, 360f, 72);
            Assert.AreEqual(StepStatus.Completed, Feed(Begin(AroundPost(1)), points).Status);
        }

        [Test]
        public void HalfTurnAroundPost_InProgress()
        {
            var checker = Begin(AroundPost(1));
            var points = LoopCheckerTests.Arc(PostCenter, WrapRadius, true, 180f, 36);
            Assert.AreEqual(StepStatus.InProgress, Feed(checker, points).Status);
            Assert.AreEqual(0, checker.CompletedTurns);
        }

        [Test]
        public void TurnTheOtherWay_FailsAfterAboutNinetyDegrees()
        {
            var points = LoopCheckerTests.Arc(PostCenter, WrapRadius, false, 360f, 72);
            var result = Feed(Begin(AroundPost(1, clockwise: true)), points);

            Assert.AreEqual(StepStatus.Failed, result.Status);
            // 72 точки на 360° — по 5° на точку: 90° — это 18 отрезков, первая точка без угла.
            Assert.That(result.Fed, Is.InRange(18, 21));
        }

        [Test]
        public void TwoTurnsRequired_CompletesOnlyAfterSecond()
        {
            var checker = Begin(AroundPost(2));
            var first = LoopCheckerTests.Arc(PostCenter, WrapRadius, true, 360f, 72);
            Assert.AreEqual(StepStatus.InProgress, Feed(checker, first).Status);
            Assert.AreEqual(1, checker.CompletedTurns);

            var second = LoopCheckerTests.Arc(PostCenter, WrapRadius, true, 360f, 72, startDegrees: -360f);
            Assert.AreEqual(StepStatus.Completed, Feed(checker, second).Status);
            Assert.AreEqual(2, checker.CompletedTurns);
        }

        [Test]
        public void NoisyTurnAroundPost_Completes()
        {
            var points = LoopCheckerTests.Arc(PostCenter, WrapRadius, true, 360f, 120, startDegrees: 37f, noise: 0.1f, seed: 7);
            Assert.AreEqual(StepStatus.Completed, Feed(Begin(AroundPost(1)), points).Status);
        }

        [Test]
        public void TwoSpacedTurnsAroundLine_Complete()
        {
            var checker = Begin(AroundBar(2));
            var points = Join(LineTurn(0f, 0.25f), LineTurn(0.5f, 0.25f));

            var result = Feed(checker, points);

            Assert.AreEqual(StepStatus.Completed, result.Status);
            Assert.AreEqual(2, checker.CompletedTurns);
            Assert.IsFalse(result.SawDeviation);
        }

        [Test]
        public void SecondTurnOnTopOfFirst_IsNotCounted()
        {
            var checker = Begin(AroundBar(2));
            var points = Join(LineTurn(0f, 0.1f), LineTurn(MinSpacing * 0.5f, 0.1f));

            var result = Feed(checker, points);

            Assert.AreEqual(StepStatus.InProgress, result.Status);
            Assert.AreEqual(1, checker.CompletedTurns);
            Assert.IsTrue(result.SawDeviation, "виток на витке подсвечивается как отклонение");
        }

        [Test]
        public void TurnsAgainstAdvance_AreNotCounted()
        {
            // Витки должны идти к точке справа, а второй ложится левее первого.
            var checker = Begin(AroundBar(2, WrapAdvance.TowardPoint, new Vector2(10f, 0f)));
            var points = Join(LineTurn(0f, -0.25f), LineTurn(-0.5f, -0.25f));

            var result = Feed(checker, points);

            Assert.AreEqual(StepStatus.InProgress, result.Status);
            Assert.AreEqual(1, checker.CompletedTurns);
            Assert.IsTrue(result.SawDeviation);
        }

        [Test]
        public void TurnsWithAdvance_AreCounted()
        {
            var checker = Begin(AroundBar(2, WrapAdvance.AwayFromPoint, new Vector2(-10f, 0f)));
            var points = Join(LineTurn(0f, 0.25f), LineTurn(0.5f, 0.25f));
            Assert.AreEqual(StepStatus.Completed, Feed(checker, points).Status);
        }

        [Test]
        public void TwoOverCrossingsInARow_AreNotATurn()
        {
            // Сверху вниз НАД линией, обход вокруг её правого конца без пересечения, и снова сверху вниз — оба «над».
            var checker = Begin(AroundBar(1));
            var points = new List<Vector2>();
            AddSegment(points, new Vector2(0f, Height), new Vector2(0f, -Height));
            AddSegment(points, new Vector2(0f, -Height), new Vector2(3.5f, -Height), 40);
            AddSegment(points, new Vector2(3.5f, -Height), new Vector2(3.5f, Height));
            AddSegment(points, new Vector2(3.5f, Height), new Vector2(1f, Height), 30);
            AddSegment(points, new Vector2(1f, Height), new Vector2(1f, -Height));

            var result = Feed(checker, points);

            Assert.AreEqual(StepStatus.InProgress, result.Status);
            Assert.AreEqual(0, checker.CompletedTurns);
        }

        [Test]
        public void TurnAroundOtherStrand_UsesItsGeometry()
        {
            // Коренная часть пряди B лежит вдоль y = 0 — как перекладина в тестах выше.
            var strands = new[]
            {
                new Strand { id = "A", startPath = new List<Vector2> { new Vector2(0f, 3f), new Vector2(0f, 1f) } },
                new Strand { id = "B", fixedOnly = true, startPath = new List<Vector2> { BarStart, BarEnd } }
            };
            var step = new WrapStep { strandId = "A", targetStrandId = "B", turns = 1, clockwise = true, minSpacing = MinSpacing };
            var checker = Begin(step, new RopeState(strands));

            Assert.AreEqual(StepStatus.Completed, Feed(checker, LineTurn(0f, 0.25f)).Status);
        }

        [Test]
        public void WithoutGuide_HasNoPath()
        {
            Assert.IsNull(Begin(AroundPost(1)).Path);
        }

        [Test]
        public void Guide_IsThePath_AndProgressMovesAlongIt()
        {
            var guide = LoopCheckerTests.Arc(PostCenter, WrapRadius, true, 360f, 72);
            var step = AroundPost(1);
            step.guidePoints = guide;
            var checker = Begin(step);

            Assert.IsNotNull(checker.Path);
            PolylineTests.AssertVector(guide[0], checker.Path.Start);

            Feed(checker, guide.GetRange(0, 37));
            Assert.AreEqual(checker.Path.Length * 0.5f, checker.Distance, 0.1f, "полкруга пройдено — полпунктира");
        }

        [Test]
        public void FarFromGuide_IsDeviation_AndTurnIsNotCounted()
        {
            // Пунктир ведёт по радиусу 1.2, а кончик идёт по 1.9 — в кольце вокруг опоры, но дальше допуска от пунктира.
            var step = AroundPost(1);
            step.guidePoints = LoopCheckerTests.Arc(PostCenter, WrapRadius, true, 360f, 72);
            step.guideTolerance = 0.4f;
            var checker = Begin(step);

            var result = Feed(checker, LoopCheckerTests.Arc(PostCenter, 1.9f, true, 360f, 72));

            Assert.AreEqual(StepStatus.InProgress, result.Status);
            Assert.IsTrue(result.SawDeviation);
            Assert.AreEqual(0, checker.CompletedTurns);
        }

        [Test]
        public void AlongGuide_TurnIsCountedAsWithout()
        {
            var step = AroundPost(1);
            step.guidePoints = LoopCheckerTests.Arc(PostCenter, WrapRadius, true, 360f, 72);
            var result = Feed(Begin(step), LoopCheckerTests.Arc(PostCenter, WrapRadius, true, 360f, 120, noise: 0.1f, seed: 3));

            Assert.AreEqual(StepStatus.Completed, result.Status);
            Assert.IsFalse(result.SawDeviation);
        }

        [Test]
        public void WrapStep_AroundMissingAnchor_FailsValidation()
        {
            var knot = ScriptableObject.CreateInstance<KnotDefinition>();
            knot.strands = new List<Strand>
            {
                new Strand { id = "A", startPath = new List<Vector2> { new Vector2(-2f, 0f), Vector2.zero } }
            };
            knot.steps.Add(new WrapStep { strandId = "A", targetAnchorId = "carabiner", turns = 1 });
            try
            {
                var errors = knot.Validate();
                Assert.AreEqual(1, errors.Count);
                StringAssert.Contains("«carabiner»", errors[0]);
            }
            finally
            {
                Object.DestroyImmediate(knot);
            }
        }
    }
}
