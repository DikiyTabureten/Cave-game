using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Проверка хода по точкам: конец продвигается вдоль заданного пути, пока указатель держится в допуске.
    /// </summary>
    public sealed class TraceChecker : IPathStepChecker
    {
        // Насколько близко к концу шага нужно подойти, чтобы шаг засчитался.
        private const float StepEndEpsilon = 0.02f;

        private readonly float _maxAdvance;

        public TraceChecker(IReadOnlyList<Vector2> points, float tolerance, float maxAdvance)
        {
            Path = new Polyline(points);
            Tolerance = tolerance;
            _maxAdvance = maxAdvance;
        }

        public Polyline Path { get; }
        public float Distance { get; private set; }
        public float Tolerance { get; }
        public bool IsDeviating { get; private set; }

        public void Begin(RopeState state)
        {
            Distance = 0f;
            IsDeviating = false;
        }

        public StepStatus OnPointer(KnotPointerSample sample)
        {
            if (sample.Phase != PointerPhase.Moved)
            {
                IsDeviating = false;
                return StepStatus.InProgress;
            }

            // Ищем только рядом с концом: так нельзя перескочить на соседний виток или далеко вперёд.
            float closest = Path.ClosestDistance(sample.Position, Distance - _maxAdvance, Distance + _maxAdvance, out float gap);

            IsDeviating = gap > Tolerance;
            if (IsDeviating) return StepStatus.InProgress;

            if (closest > Distance)
            {
                Distance = closest;
            }

            return Distance >= Path.Length - StepEndEpsilon ? StepStatus.Completed : StepStatus.InProgress;
        }
    }
}
