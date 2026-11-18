using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Пересечение двух линий в одном перехлёсте. Ветвь null — у этой стороны одна линия
    /// (одиночная прядь, опора). Ухо None — эта сторона не лежит ушами. Расстояния — вдоль осевых цепочек.
    /// </summary>
    public readonly struct BightLineCrossing
    {
        public readonly BightBranch? MovingBranch;
        public readonly BightBranch? OtherBranch;
        public readonly BightEar MovingEar;
        public readonly BightEar OtherEar;
        public readonly Vector2 Position;
        public readonly float MovingDistance;
        public readonly float OtherDistance;
        public readonly bool IsOver;

        public BightLineCrossing(BightBranch? movingBranch, BightBranch? otherBranch, Vector2 position,
            float movingDistance, float otherDistance, bool isOver, BightEar movingEar = BightEar.None,
            BightEar otherEar = BightEar.None)
        {
            MovingBranch = movingBranch;
            OtherBranch = otherBranch;
            MovingEar = movingEar;
            OtherEar = otherEar;
            Position = position;
            MovingDistance = movingDistance;
            OtherDistance = otherDistance;
            IsOver = isOver;
        }
    }

    /// <summary>
    /// Раскрывает перехлёст осевых в пересечения настоящих линий: у пряди-петли две ветви, поэтому петля × петля —
    /// четыре пересечения, петля × одиночная линия — два. Участок ушами — две петли рядом, каждая со своими ветвями.
    /// Слой у всех один — слой перехлёста осевых.
    /// </summary>
    public static class BightCrossings
    {
        // Сколько осевой брать по обе стороны от перехлёста, сверх ширины петель.
        private const float BaseWindow = 1f;

        /// <param name="movingHalfGap">Полуширина ведомой петли; 0 — одиночная линия.</param>
        /// <param name="otherHalfGap">Полуширина уложенной петли; 0 — одиночная линия.</param>
        /// <param name="movingEarOffset">Ведомый участок лежит ушами на таком расстоянии от пути; 0 — ушей нет.</param>
        /// <param name="otherEarOffset">Уложенный участок лежит ушами на таком расстоянии от пути; 0 — ушей нет.</param>
        /// <param name="otherEar">С каким ухом уложенного перехлёст; None — с обоими.</param>
        public static List<BightLineCrossing> Expand(Polyline moving, float movingDistance, float movingHalfGap,
            Polyline other, float otherDistance, float otherHalfGap, bool isOver, float movingEarOffset = 0f,
            float otherEarOffset = 0f, BightEar otherEar = BightEar.None)
        {
            float window = BaseWindow + (movingHalfGap + otherHalfGap + movingEarOffset + otherEarOffset) * 2f;
            Vector2 center = moving.PointAt(movingDistance);
            var movingLines = Lines(moving, movingDistance, movingHalfGap, window, movingEarOffset, BightEar.None);
            var otherLines = Lines(other, otherDistance, otherHalfGap, window, otherEarOffset, otherEar);

            var result = new List<BightLineCrossing>();
            foreach (var (movingSide, movingBranch, movingLine) in movingLines)
            {
                foreach (var (otherSide, otherBranch, otherLine) in otherLines)
                {
                    // В окне линии могут пересечься ещё где-то на изгибе: нужен ближайший к перехлёсту проход.
                    if (!TryNearest(movingLine, otherLine, center, out Vector2 position)) continue;
                    result.Add(new BightLineCrossing(movingBranch, otherBranch, position,
                        moving.ClosestDistance(position, movingDistance - window, movingDistance + window, out _),
                        other.ClosestDistance(position, otherDistance - window, otherDistance + window, out _),
                        isOver, movingSide, otherSide));
                }
            }
            return result;
        }

        private static List<(BightEar ear, BightBranch? branch, Polyline line)> Lines(Polyline centerline, float distance,
            float halfGap, float window, float earOffset, BightEar onlyEar)
        {
            var points = new List<Vector2>();
            centerline.CopyRange(distance - window, distance + window, points);
            var lines = new List<(BightEar, BightBranch?, Polyline)>();
            if (earOffset <= 0f)
            {
                AddBranches(lines, BightEar.None, points, halfGap);
                return lines;
            }

            foreach (var ear in new[] { BightEar.Left, BightEar.Right })
            {
                if (onlyEar != BightEar.None && onlyEar != ear) continue;
                AddBranches(lines, ear, FollowGeometry.Offset(points, earOffset * LeadForms.EarSign(ear)), halfGap);
            }
            return lines;
        }

        private static void AddBranches(List<(BightEar, BightBranch?, Polyline)> lines, BightEar ear,
            List<Vector2> points, float halfGap)
        {
            if (halfGap <= 0f)
            {
                lines.Add((ear, null, new Polyline(points)));
                return;
            }

            lines.Add((ear, BightBranch.Left, new Polyline(FollowGeometry.Offset(points, halfGap))));
            lines.Add((ear, BightBranch.Right, new Polyline(FollowGeometry.Offset(points, -halfGap))));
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
