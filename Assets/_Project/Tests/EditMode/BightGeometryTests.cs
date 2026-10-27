using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    public class BightGeometryTests
    {
        private const float HalfGap = 0.3f;

        private static Vector2[] Dense(params Vector2[] corners)
        {
            var points = new List<Vector2> { corners[0] };
            for (int i = 1; i < corners.Length; i++)
            {
                int count = Mathf.CeilToInt(Vector2.Distance(corners[i - 1], corners[i]) / 0.05f);
                for (int k = 1; k <= count; k++)
                {
                    points.Add(Vector2.Lerp(corners[i - 1], corners[i], (float)k / count));
                }
            }
            return points.ToArray();
        }

        [Test]
        public void StraightCenterline_GivesTwoParallelLinesJoinedByArc()
        {
            var bight = BightGeometry.Build(Dense(Vector2.zero, new Vector2(3f, 0f)), HalfGap, 8);

            foreach (var p in bight.Left) Assert.AreEqual(HalfGap, p.y, 1e-4f);
            foreach (var p in bight.Right) Assert.AreEqual(-HalfGap, p.y, 1e-4f);
            Assert.AreEqual(2f * HalfGap, bight.Left[0].y - bight.Right[0].y, 1e-4f);

            // Дуга соединяет концы линий и огибает кончик спереди.
            PolylineTests.AssertVector(bight.Left[bight.Left.Count - 1], bight.Cap[0], 1e-4f);
            PolylineTests.AssertVector(bight.Right[bight.Right.Count - 1], bight.Cap[bight.Cap.Count - 1], 1e-4f);
            PolylineTests.AssertVector(new Vector2(3f + HalfGap, 0f), bight.Cap[bight.Cap.Count / 2], 1e-4f);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void RightAngleTurn_InnerLineDoesNotSelfIntersect(bool turnLeft)
        {
            var corner = new Vector2(2f, 0f);
            var end = turnLeft ? new Vector2(2f, 2f) : new Vector2(2f, -2f);
            var bight = BightGeometry.Build(Dense(Vector2.zero, corner, end), HalfGap, 8);

            var inner = turnLeft ? bight.Left : bight.Right;
            Assert.IsEmpty(new Polyline(inner).FindSelfIntersections(), "без петель-артефактов на внутренней стороне");
            Assert.IsEmpty(new Polyline(turnLeft ? bight.Right : bight.Left).FindSelfIntersections());

            // Обе линии всё ещё на нужном расстоянии от осевой — в стороне от угла.
            Assert.AreEqual(HalfGap, Mathf.Abs(inner[0].y), 1e-4f);
        }

        [TestCase(1)]
        [TestCase(8)]
        [TestCase(16)]
        public void CapHasSegmentsPlusOnePoints(int segments)
        {
            var bight = BightGeometry.Build(Dense(Vector2.zero, new Vector2(1f, 0f)), HalfGap, segments);
            Assert.AreEqual(segments + 1, bight.Cap.Count);
        }
    }
}
