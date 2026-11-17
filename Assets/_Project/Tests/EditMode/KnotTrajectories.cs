using System.Collections.Generic;
using UnityEngine;

namespace CaveGame.Tests
{
    /// <summary>Сгенерированные траектории игрока для тестов прохождения узлов.</summary>
    public static class KnotTrajectories
    {
        /// <summary>
        /// Путь первых <paramref name="stepCount"/> шагов (все — ход по точкам), сдвинутый поперёк на случайную
        /// величину в пределах трети допуска (фиксированный seed). Начало и конец — без шума: там хват и стык шагов.
        /// </summary>
        public static List<Vector2> Noisy(KnotDefinition knot, int stepCount, int seed)
        {
            var random = new System.Random(seed);
            var result = new List<Vector2>();
            for (int s = 0; s < stepCount; s++)
            {
                var step = knot.Trace(s);
                var points = step.points;
                float amplitude = step.tolerance / 3f;
                for (int i = s == 0 ? 0 : 1; i < points.Count; i++)
                {
                    Vector2 along = points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)];
                    Vector2 normal = new Vector2(-along.y, along.x).normalized;
                    bool edge = (s == 0 && i == 0) || (s == stepCount - 1 && i == points.Count - 1);
                    float offset = edge ? 0f : ((float)random.NextDouble() * 2f - 1f) * amplitude;
                    result.Add(points[i] + normal * offset);
                }
            }
            return result;
        }
    }
}
