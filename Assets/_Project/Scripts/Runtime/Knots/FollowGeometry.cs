using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Геометрия повтора пути: опорная линия вдоль уложенной пряди и параллельная ей «дорожка»,
    /// по которой ложится вторая прядь.
    /// </summary>
    public static class FollowGeometry
    {
        /// <summary>
        /// Опорная линия: путь пряди (при <paramref name="reverse"/> — задом наперёд) без
        /// <paramref name="trimStart"/> в начале и <paramref name="trimEnd"/> в конце.
        /// </summary>
        public static Polyline Reference(IReadOnlyList<Vector2> strandPath, bool reverse, float trimStart, float trimEnd)
        {
            var points = new List<Vector2>(strandPath);
            if (reverse) points.Reverse();

            var full = new Polyline(points);
            float from = Mathf.Min(trimStart, full.Length);
            float to = Mathf.Max(from, full.Length - trimEnd);
            var trimmed = new List<Vector2>();
            full.CopyRange(from, to, trimmed);
            return new Polyline(trimmed);
        }

        /// <summary>
        /// Ломаная, сдвинутая вбок на <paramref name="offset"/>: положительный сдвиг — влево по ходу движения.
        /// Число точек то же, что у исходной: i-я точка сдвинута от i-й.
        /// </summary>
        public static List<Vector2> Offset(IReadOnlyList<Vector2> points, float offset)
        {
            var result = new List<Vector2>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 previous = points[Mathf.Max(0, i - 1)];
                Vector2 next = points[Mathf.Min(points.Count - 1, i + 1)];
                Vector2 tangent = (next - previous).normalized;
                result.Add(points[i] + new Vector2(-tangent.y, tangent.x) * offset);
            }
            return result;
        }

        public static Polyline Offset(Polyline line, float offset)
        {
            var points = new List<Vector2>(line.Count);
            for (int i = 0; i < line.Count; i++) points.Add(line[i]);
            return new Polyline(Offset(points, offset));
        }

        /// <summary>Знак сдвига дорожки по стороне: справа — отрицательный, иначе — положительный (слева).</summary>
        public static float SideSign(FollowSide side) => side == FollowSide.Right ? -1f : 1f;
    }
}
