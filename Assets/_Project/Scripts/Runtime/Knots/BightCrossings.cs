using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Пересечение двух линий в одном перехлёсте. Ветвь null — у этой стороны одна линия
    /// (одиночная прядь, опора). Расстояния — вдоль осевых цепочек.
    /// </summary>
    public readonly struct BightLineCrossing
    {
        public readonly BightBranch? MovingBranch;
        public readonly BightBranch? OtherBranch;
        public readonly Vector2 Position;
        public readonly float MovingDistance;
        public readonly float OtherDistance;
        public readonly bool IsOver;

        public BightLineCrossing(BightBranch? movingBranch, BightBranch? otherBranch, Vector2 position,
            float movingDistance, float otherDistance, bool isOver)
        {
            MovingBranch = movingBranch;
            OtherBranch = otherBranch;
            Position = position;
            MovingDistance = movingDistance;
            OtherDistance = otherDistance;
            IsOver = isOver;
        }
    }

    /// <summary>
    /// Раскрывает перехлёст осевых в пересечения настоящих линий: у пряди-петли две ветви, поэтому петля × петля —
    /// четыре пересечения, петля × одиночная линия — два. Слой у всех один — слой перехлёста осевых.
    /// </summary>
    public static class BightCrossings
    {
        // Сколько осевой брать по обе стороны от перехлёста, сверх ширины петель.
        private const float BaseWindow = 1f;

        /// <param name="movingHalfGap">Полуширина ведомой петли; 0 — одиночная линия.</param>
        /// <param name="otherHalfGap">Полуширина уложенной петли; 0 — одиночная линия.</param>
        public static List<BightLineCrossing> Expand(Polyline moving, float movingDistance, float movingHalfGap,
            Polyline other, float otherDistance, float otherHalfGap, bool isOver)
        {
            float window = BaseWindow + (movingHalfGap + otherHalfGap) * 2f;
            Vector2 center = moving.PointAt(movingDistance);
            var movingLines = Lines(moving, movingDistance, movingHalfGap, window);
            var otherLines = Lines(other, otherDistance, otherHalfGap, window);

            var result = new List<BightLineCrossing>();
            foreach (var (movingBranch, movingLine) in movingLines)
            {
                foreach (var (otherBranch, otherLine) in otherLines)
                {
                    // В окне линии могут пересечься ещё где-то на изгибе: нужен ближайший к перехлёсту проход.
                    if (!TryNearest(movingLine, otherLine, center, out Vector2 position)) continue;
                    result.Add(new BightLineCrossing(movingBranch, otherBranch, position,
                        moving.ClosestDistance(position, movingDistance - window, movingDistance + window, out _),
                        other.ClosestDistance(position, otherDistance - window, otherDistance + window, out _),
                        isOver));
                }
            }
            return result;
        }

        private static List<(BightBranch? branch, Polyline line)> Lines(Polyline centerline, float distance, float halfGap,
            float window)
        {
            var points = new List<Vector2>();
            centerline.CopyRange(distance - window, distance + window, points);
            var lines = new List<(BightBranch?, Polyline)>();
            if (halfGap <= 0f)
            {
                lines.Add((null, new Polyline(points)));
                return lines;
            }

            lines.Add((BightBranch.Left, new Polyline(FollowGeometry.Offset(points, halfGap))));
            lines.Add((BightBranch.Right, new Polyline(FollowGeometry.Offset(points, -halfGap))));
            return lines;
        }

        private static bool TryNearest(Polyline a, Polyline b, Vector2 center, out Vector2 position)
        {
            position = center;
            float best = float.MaxValue;
            foreach (var (_, _, hit) in a.FindIntersections(b))
            {
                float sqr = (hit - center).sqrMagnitude;
                if (sqr >= best) continue;
                best = sqr;
                position = hit;
            }
            return best < float.MaxValue;
        }
    }
}
