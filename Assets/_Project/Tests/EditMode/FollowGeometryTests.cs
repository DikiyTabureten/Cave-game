using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    public class FollowGeometryTests
    {
        [Test]
        public void Offset_WithDuplicatedEndPoints_StillShiftsEveryPoint()
        {
            // Обрезка по вершине даёт почти совпадающие точки на конце: направление там не должно обнуляться.
            var points = new List<Vector2>
            {
                new Vector2(0f, 0f), new Vector2(0.000001f, 0f), new Vector2(1f, 0f), new Vector2(2f, 0f),
                new Vector2(2f - 0.000001f, 0f), new Vector2(2f, 0f)
            };

            var lane = FollowGeometry.Offset(points, 0.3f);

            Assert.AreEqual(points.Count, lane.Count, "число точек сохраняется");
            for (int i = 0; i < lane.Count; i++)
            {
                Assert.AreEqual(0.3f, lane[i].y, 1e-4f, $"точка {i} сдвинута влево на 0.3");
            }
        }
    }
}
