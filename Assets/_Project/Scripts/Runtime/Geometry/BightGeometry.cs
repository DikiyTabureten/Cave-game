using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>Ветвь петли: слева или справа от осевой по ходу от коренной части к кончику.</summary>
    public enum BightBranch
    {
        Left,
        Right
    }

    /// <summary>
    /// Геометрия петли (изгиба сложенной вдвое верёвки): две параллельные линии по бокам от осевой
    /// и полукруг на кончике. Проверка шагов идёт по осевой, это — только для отрисовки.
    /// </summary>
    public static class BightGeometry
    {
        /// <summary>Число отрезков полукруга на кончике по умолчанию.</summary>
        public const int DefaultCapSegments = 10;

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
        /// Петля одной ломаной, как лежит сама верёвка: левая ветвь от начала осевой к кончику, полукруг,
        /// правая ветвь обратно. По ней ищутся перехлёсты с неподвижной петлёй и рисуется она сама.
        /// </summary>
        /// <param name="tipDistance">Где вдоль ломаной середина полукруга: граница левой и правой ветви.</param>
        public static List<Vector2> Outline(IReadOnlyList<Vector2> centerline, float halfGap, out float tipDistance,
            int capSegments = DefaultCapSegments)
        {
            var bight = Build(centerline, halfGap, capSegments);
            var outline = new List<Vector2>(bight.Left);
            // Первая точка дуги — конец левой линии, последняя — конец правой: не дублируем.
            for (int i = 1; i < bight.Cap.Count; i++) outline.Add(bight.Cap[i]);
            for (int i = bight.Right.Count - 2; i >= 0; i--) outline.Add(bight.Right[i]);

            tipDistance = Length(bight.Left) + Length(bight.Cap) * 0.5f;
            return outline;
        }

        /// <summary>Ветвь петли, на которую приходится расстояние вдоль <see cref="Outline"/>.</summary>
        public static BightBranch BranchAt(float distance, float tipDistance)
        {
            return distance < tipDistance ? BightBranch.Left : BightBranch.Right;
        }

        private static float Length(List<Vector2> points)
        {
            float length = 0f;
            for (int i = 1; i < points.Count; i++) length += Vector2.Distance(points[i - 1], points[i]);
            return length;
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
