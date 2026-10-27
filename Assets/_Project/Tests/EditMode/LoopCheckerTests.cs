using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    public class LoopCheckerTests
    {
        private static readonly Vector2 Center = new Vector2(1f, -2f);
        private const float MinRadius = 0.5f;
        private const float MaxRadius = 2f;
        private const float Radius = 1.2f;

        private static LoopChecker Begin(bool clockwise)
        {
            var step = new LoopStep
            {
                center = Center, minRadius = MinRadius, maxRadius = MaxRadius, clockwise = clockwise, requiredTurn = 300f
            };
            var checker = (LoopChecker)step.CreateChecker(new StepCheckerContext(1f, 0.8f));
            checker.Begin(null);
            return checker;
        }

        /// <summary>
        /// Точки по дуге вокруг центра. По часовой на экране — отрицательный угол (ось Y смотрит вверх).
        /// </summary>
        /// <param name="noise">Разброс радиуса, доля от радиуса; шум с фиксированным seed.</param>
        public static List<Vector2> Arc(Vector2 center, float radius, bool clockwise, float degrees, int count,
            float startDegrees = 0f, float noise = 0f, int seed = 12345)
        {
            var random = new System.Random(seed);
            var points = new List<Vector2>(count + 1);
            float sign = clockwise ? -1f : 1f;
            for (int i = 0; i <= count; i++)
            {
                float angle = (startDegrees + sign * degrees * i / count) * Mathf.Deg2Rad;
                float r = radius * (1f + noise * (float)(random.NextDouble() * 2.0 - 1.0));
                points.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r);
            }
            return points;
        }

        private static StepStatus Feed(IStepChecker checker, IEnumerable<Vector2> points)
        {
            var status = StepStatus.InProgress;
            foreach (var point in points)
            {
                status = checker.OnPointer(new KnotPointerSample(PointerPhase.Moved, point));
                if (status != StepStatus.InProgress) break;
            }
            return status;
        }

        [Test]
        public void FullCircleClockwise_WhenClockwise_Completes()
        {
            Assert.AreEqual(StepStatus.Completed, Feed(Begin(true), Arc(Center, Radius, true, 360f, 72)));
        }

        [Test]
        public void FullCircleCounterClockwise_WhenCounterClockwise_Completes()
        {
            Assert.AreEqual(StepStatus.Completed, Feed(Begin(false), Arc(Center, Radius, false, 360f, 72)));
        }

        [Test]
        public void CounterClockwise_WhenClockwise_FailsAfterAboutQuarterTurn()
        {
            var checker = Begin(true);
            var points = Arc(Center, Radius, false, 360f, 72);

            // До 80° — ещё не провал.
            Assert.AreEqual(StepStatus.InProgress, Feed(checker, points.GetRange(0, 17)));

            Assert.AreEqual(StepStatus.Failed, Feed(checker, points.GetRange(17, 4)), "провал к ~90°");
        }

        [Test]
        public void HalfCircleInRightDirection_StaysInProgress()
        {
            var checker = Begin(true);
            Assert.AreEqual(StepStatus.InProgress, Feed(checker, Arc(Center, Radius, true, 180f, 36)));
            Assert.AreEqual(-180f, checker.Turn, 1f);
        }

        [Test]
        public void CircleOutsideRing_IsIgnored()
        {
            var checker = Begin(true);
            Assert.AreEqual(StepStatus.InProgress, Feed(checker, Arc(Center, MaxRadius * 1.5f, true, 360f, 72)));
            Assert.AreEqual(0f, checker.Turn, 1e-4f);
        }

        [Test]
        public void CrossingPlusMinus180SeveralTimes_AccumulatesWithoutJumps()
        {
            // Начало в третьей четверти, полтора оборота против часовой: ±180° пересекается дважды.
            var checker = Begin(false);
            var points = Arc(Center, Radius, false, 270f, 54, startDegrees: 200f);
            Feed(checker, points);

            Assert.AreEqual(270f, checker.Turn, 1f);
            Assert.AreEqual(StepStatus.InProgress, checker.OnPointer(
                new KnotPointerSample(PointerPhase.Moved, points[points.Count - 1])));
        }

        [Test]
        public void NoisyCircle_Completes()
        {
            var points = Arc(Center, Radius, true, 360f, 120, startDegrees: 45f, noise: 0.1f, seed: 7);
            Assert.AreEqual(StepStatus.Completed, Feed(Begin(true), points));
        }
    }
}
