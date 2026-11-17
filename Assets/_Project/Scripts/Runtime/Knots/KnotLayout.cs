using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Вся главная прядь одной ломаной: коренная часть, затем её шаги по точкам подряд.
    /// Переводит «шаг + расстояние внутри шага» в расстояние вдоль всей верёвки и обратно.
    /// </summary>
    public sealed class KnotLayout
    {
        private readonly float[] _stepStarts;
        private readonly Polyline[] _steps;

        public KnotLayout(KnotDefinition knot) : this(knot.StandingPart, knot.TraceSteps)
        {
        }

        public KnotLayout(IReadOnlyList<Vector2> standingPart, IReadOnlyList<TraceStep> steps)
            : this(standingPart, ToPointLists(steps))
        {
        }

        public KnotLayout(IReadOnlyList<Vector2> standingPart, IReadOnlyList<IReadOnlyList<Vector2>> steps)
        {
            var rope = new List<Vector2>(standingPart);
            _stepStarts = new float[steps.Count];
            _steps = new Polyline[steps.Count];

            StandingPart = new Polyline(standingPart);
            float offset = StandingPart.Length;
            for (int i = 0; i < steps.Count; i++)
            {
                _steps[i] = new Polyline(steps[i]);
                _stepStarts[i] = offset;
                offset += _steps[i].Length;

                // Первая точка шага совпадает с последней точкой предыдущего участка.
                for (int k = 1; k < steps[i].Count; k++)
                {
                    rope.Add(steps[i][k]);
                }
            }

            Rope = new Polyline(rope);
        }

        public Polyline Rope { get; }
        public Polyline StandingPart { get; }
        public int StepCount => _steps.Length;

        public Polyline Step(int index) => _steps[index];

        public float StepStart(int index) => _stepStarts[index];

        /// <param name="stepIndex">Индекс шага или <see cref="KnotCrossing.StandingPart"/>.</param>
        public float ToRopeDistance(int stepIndex, float distance)
        {
            return stepIndex == KnotCrossing.StandingPart ? distance : _stepStarts[stepIndex] + distance;
        }

        /// <summary>
        /// Где вдоль верёвки лежит верхний участок перехлёста — тот, что рисуется поверх.
        /// Для пересечения с опорой имеет смысл, только если верёвка проходит над ней.
        /// </summary>
        public float UpperRopeDistance(KnotCrossing crossing)
        {
            if (crossing.IsAnchor && !crossing.isOver)
            {
                throw new System.ArgumentException("Верёвка проходит под опорой: верхний участок — сама опора.", nameof(crossing));
            }

            return crossing.isOver
                ? ToRopeDistance(crossing.stepIndex, crossing.distance)
                : ToRopeDistance(crossing.otherStepIndex, crossing.otherDistance);
        }

        /// <summary>
        /// Обратное преобразование. Для коренной части возвращает <see cref="KnotCrossing.StandingPart"/>.
        /// </summary>
        public int FromRopeDistance(float ropeDistance, out float localDistance)
        {
            for (int i = _stepStarts.Length - 1; i >= 0; i--)
            {
                if (ropeDistance >= _stepStarts[i])
                {
                    localDistance = ropeDistance - _stepStarts[i];
                    return i;
                }
            }

            localDistance = ropeDistance;
            return KnotCrossing.StandingPart;
        }

        /// <summary>Как рисуется перехлёст: где верхний участок, когда он появляется и какой он длины.</summary>
        public readonly struct CrossingDraw
        {
            public readonly KnotCrossing Crossing;
            public readonly string UpperStrandId;
            /// <summary>Шаг верхнего участка или <see cref="KnotCrossing.StandingPart"/>.</summary>
            public readonly int UpperStep;
            /// <summary>Центр верхнего участка вдоль верёвки его пряди.</summary>
            public readonly float UpperDistance;
            /// <summary>Где вдоль верёвки ведомой пряди она проходит пересечение.</summary>
            public readonly float MovingDistance;
            public readonly float HalfLength;

            public CrossingDraw(KnotCrossing crossing, string upperStrandId, int upperStep, float upperDistance,
                float movingDistance, float halfLength)
            {
                Crossing = crossing;
                UpperStrandId = upperStrandId;
                UpperStep = upperStep;
                UpperDistance = upperDistance;
                MovingDistance = movingDistance;
                HalfLength = halfLength;
            }
        }

        /// <summary>
        /// Перехлёсты, поверх которых что-то рисуется (верёвка под опорой не в счёт: опора и так выше), по порядку данных.
        /// </summary>
        public List<CrossingDraw> DrawableCrossings(KnotDefinition knot, float maxHalf, float ropeWidth)
        {
            // Все проходы верёвки через пересечения: по ним укорачиваем верхние участки в тесных местах.
            var passes = new List<float>();
            foreach (var crossing in knot.crossings)
            {
                passes.Add(ToRopeDistance(crossing.stepIndex, crossing.distance));
                if (!crossing.IsAnchor) passes.Add(ToRopeDistance(crossing.otherStepIndex, crossing.otherDistance));
            }

            var result = new List<CrossingDraw>();
            foreach (var crossing in knot.crossings)
            {
                if (crossing.IsAnchor && !crossing.isOver) continue;
                float upper = UpperRopeDistance(crossing);
                int upperStep = FromRopeDistance(upper, out _);
                result.Add(new CrossingDraw(crossing, knot.PrimaryStrand.id, upperStep, upper,
                    ToRopeDistance(crossing.stepIndex, crossing.distance),
                    CrossingBridge.HalfLength(upper, passes, maxHalf, ropeWidth)));
            }
            return result;
        }

        private static IReadOnlyList<IReadOnlyList<Vector2>> ToPointLists(IReadOnlyList<TraceStep> steps)
        {
            var result = new List<IReadOnlyList<Vector2>>(steps.Count);
            foreach (var step in steps)
            {
                result.Add(step.points);
            }
            return result;
        }
    }
}
