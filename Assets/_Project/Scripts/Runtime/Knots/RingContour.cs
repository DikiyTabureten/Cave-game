using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Опора-кольцо (<see cref="AnchorKind.Carabiner"/>, <see cref="AnchorKind.Ring"/>) в виде сверху: в неё можно
    /// продеть верёвку. Тело кольца — полоса шириной <see cref="BodyWidthFraction"/> радиуса у внешнего края круга;
    /// контур — её осевая окружность. Путь сквозь кольцо пересекает контур дважды: над одной стороной, под другой.
    /// </summary>
    public static class RingContour
    {
        /// <summary>Ширина тела кольца относительно его радиуса (так же рисует <c>KnotAnchorView</c>).</summary>
        public const float BodyWidthFraction = 0.35f;

        private const int Segments = 64;
        // Пересечения ближе этого вдоль пути — одно и то же (попали точно в вершину контура).
        private const float SameCrossingDistance = 1e-3f;

        /// <summary>В эту опору продевают, а не только обносят вокруг неё.</summary>
        public static bool IsRing(AnchorDefinition anchor)
        {
            return anchor != null && anchor.shape.kind == AnchorShapeKind.Circle &&
                   (anchor.kind == AnchorKind.Carabiner || anchor.kind == AnchorKind.Ring);
        }

        /// <summary>Радиус осевой окружности тела кольца.</summary>
        public static float ContourRadius(AnchorShape shape)
        {
            return shape.radius * (1f - BodyWidthFraction * 0.5f);
        }

        /// <summary>Осевая окружность тела кольца: замкнутая ломаная.</summary>
        public static Polyline Contour(AnchorShape shape)
        {
            float radius = ContourRadius(shape);
            var points = new List<Vector2>(Segments + 1);
            for (int i = 0; i <= Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                points.Add(shape.center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
            return new Polyline(points);
        }

        /// <summary>
        /// Пересечения пути с контуром кольца по порядку вдоль пути. Расстояние — вдоль пути. Слои чередуются:
        /// продетая верёвка идёт над одной стороной кольца и под другой.
        /// </summary>
        /// <param name="firstOver">Первое пересечение — НАД кольцом.</param>
        public static List<WrapCrossing> Crossings(Polyline path, AnchorDefinition ring, bool firstOver = true)
        {
            var result = new List<WrapCrossing>();
            var contour = Contour(ring.shape);
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector2 from = path[i];
                foreach (var (_, position) in contour.FindIntersections(from, path[i + 1]))
                {
                    float distance = path.DistanceAt(i) + Vector2.Distance(from, position);
                    if (result.Exists(c => Mathf.Abs(c.Distance - distance) < SameCrossingDistance)) continue;
                    result.Add(new WrapCrossing(distance, position, false));
                }
            }

            result.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            for (int i = 0; i < result.Count; i++)
            {
                result[i] = new WrapCrossing(result[i].Distance, result[i].Position, (i % 2 == 0) == firstOver);
            }
            return result;
        }
    }
}
