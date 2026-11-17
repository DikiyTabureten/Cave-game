using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Проверка хода по точкам: конец продвигается вдоль заданного пути, пока указатель держится в допуске.
    /// Если прядь перед шагом кончается следом игрока (обмотка), путь перестраивается от реального конца следа:
    /// стык в ближайшую точку начала пути данных, дальше — данные (<see cref="IJoinedPathChecker"/>).
    /// </summary>
    public sealed class TraceChecker : IJoinedPathChecker
    {
        // Насколько близко к концу шага нужно подойти, чтобы шаг засчитался.
        private const float StepEndEpsilon = 0.02f;
        // Конец следа ближе этого к началу пути — стык не нужен.
        private const float JoinEpsilon = 1e-3f;
        // Точку стыка ищем только в начале пути данных: не дальше этой доли его длины.
        private const float JoinSearchFraction = 0.5f;

        private readonly Polyline _data;
        private readonly float _maxAdvance;
        private readonly string _strandId;

        /// <param name="strandId">Прядь шага: по ней видно, кончается ли она следом. null — путь всегда из данных.</param>
        public TraceChecker(IReadOnlyList<Vector2> points, float tolerance, float maxAdvance, string strandId = null)
        {
            _data = new Polyline(points);
            Path = _data;
            Tolerance = tolerance;
            _maxAdvance = maxAdvance;
            _strandId = strandId;
        }

        public Polyline Path { get; private set; }
        public float Distance { get; private set; }
        public float Tolerance { get; }
        public bool IsDeviating { get; private set; }
        public float JoinFrom { get; private set; }
        public float JoinLength { get; private set; }

        public float DataDistance(float pathDistance)
        {
            return ReferenceEquals(Path, _data) ? pathDistance : JoinFrom + Mathf.Max(0f, pathDistance - JoinLength);
        }

        public void Begin(RopeState state)
        {
            Distance = 0f;
            IsDeviating = false;
            Path = _data;
            JoinFrom = 0f;
            JoinLength = 0f;

            if (_strandId == null || state == null || !state.Has(_strandId) || !state.EndsWithTrail(_strandId)) return;

            Vector2 end = state.EndOf(_strandId);
            if (Vector2.Distance(end, _data.Start) <= JoinEpsilon) return;

            float from = _data.ClosestDistance(end, 0f, _data.Length * JoinSearchFraction, out float gap);
            var points = new List<Vector2> { end };
            if (gap > JoinEpsilon) points.Add(_data.PointAt(from));
            for (int i = 0; i < _data.Count; i++)
            {
                if (_data.DistanceAt(i) > from + JoinEpsilon) points.Add(_data[i]);
            }
            if (points.Count < 2) points.Add(_data.End);

            Path = new Polyline(points);
            JoinFrom = from;
            JoinLength = gap;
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
