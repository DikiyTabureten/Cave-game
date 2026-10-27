using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Геометрия петли (изгиба сложенной вдвое верёвки): две параллельные линии по бокам от осевой
    /// и полукруг на кончике. Проверка шагов идёт по осевой, это — только для отрисовки.
    /// </summary>
    public static class BightGeometry
    {
        public sealed class Result
        {
            /// <summary>Линия слева от осевой по ходу движения.</summary>
            public List<Vector2> Left;

            /// <summary>Линия справа от осевой.</summary>
            public List<Vector2> Right;

            /// <summary>Полукруг на кончике: от конца левой линии вокруг кончика к концу правой.</summary>
            public List<Vector2> Cap;
        }

        /// <param name="halfGap">Расстояние от осевой до каждой из линий.</param>
        /// <param name="capSegments">Число отрезков полукруга на кончике.</param>
        public static Result Build(IReadOnlyList<Vector2> centerline, float halfGap, int capSegments)
        {
            if (centerline == null || centerline.Count < 2)
            {
                throw new ArgumentException("Осевой нужно минимум две точки.", nameof(centerline));
            }
            if (capSegments < 1) throw new ArgumentOutOfRangeException(nameof(capSegments));

            var result = new Result
            {
                Left = WithoutBacktracking(centerline, FollowGeometry.Offset(centerline, halfGap)),
                Right = WithoutBacktracking(centerline, FollowGeometry.Offset(centerline, -halfGap)),
                Cap = new List<Vector2>(capSegments + 1)
            };

            Vector2 tip = centerline[centerline.Count - 1];
            Vector2 forward = (tip - centerline[centerline.Count - 2]).normalized;
            Vector2 left = new Vector2(-forward.y, forward.x);
            for (int i = 0; i <= capSegments; i++)
            {
                // От +90° (слева) через 0° (вперёд) к −90° (справа).
                float angle = Mathf.PI * 0.5f - Mathf.PI * i / capSegments;
                result.Cap.Add(tip + (left * Mathf.Sin(angle) + forward * Mathf.Cos(angle)) * halfGap);
            }

            // Концы линий и дуги совпадают точно, без погрешности округления.
            result.Cap[0] = result.Left[result.Left.Count - 1];
            result.Cap[capSegments] = result.Right[result.Right.Count - 1];
            return result;
        }

        /// <summary>
        /// Убирает точки сдвинутой линии, где она идёт назад относительно осевой: на внутренней стороне
        /// тесного поворота сдвиг иначе завязывается петлёй. Угол при этом упрощается до среза.
        /// </summary>
        private static List<Vector2> WithoutBacktracking(IReadOnlyList<Vector2> centerline, List<Vector2> offset)
        {
            var kept = new List<Vector2> { offset[0] };
            int lastIndex = 0;
            for (int i = 1; i < offset.Count; i++)
            {
                Vector2 along = centerline[i] - centerline[lastIndex];
                Vector2 step = offset[i] - kept[kept.Count - 1];
                bool last = i == offset.Count - 1;
                if (Vector2.Dot(along, step) > 0f || last)
                {
                    kept.Add(offset[i]);
                    lastIndex = i;
                }
            }
            return kept;
        }
    }
}
