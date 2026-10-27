using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Проверка повтора пути. Прогресс — длина проекции кончика на опорную линию от её начала;
    /// только растёт и ищется рядом с уже пройденным, поэтому не перескакивает через непройденное
    /// и на другую ветку в местах самопересечения.
    /// </summary>
    public sealed class FollowChecker : IPathStepChecker
    {
        // Шаг засчитан, когда пройдена эта доля опорной линии.
        private const float CompleteFraction = 0.95f;
        // Ближе этого к опорной линии сторона не проверяется: кончик почти на ней.
        private const float SideEpsilon = 0.02f;
        // Полуширина участка, по которому оценивается направление опорной линии.
        private const float TangentProbe = 0.05f;

        private readonly FollowStep _step;
        private readonly float _maxAdvance;

        public FollowChecker(FollowStep step, float toleranceScale, float maxAdvance)
        {
            _step = step;
            Tolerance = step.corridor * toleranceScale;
            _maxAdvance = maxAdvance;
        }

        /// <summary>Опорная линия: вдоль неё считается прогресс.</summary>
        public Polyline Reference { get; private set; }

        /// <summary>Дорожка рядом с опорной линией: по ней ложится ведомая прядь.</summary>
        public Polyline Path { get; private set; }

        /// <summary>Пройдено вдоль опорной линии.</summary>
        public float Progress { get; private set; }

        /// <summary>Пройдено вдоль дорожки.</summary>
        public float Distance => Reference.MapDistance(Progress, Path);

        public float Tolerance { get; }
        public bool IsDeviating { get; private set; }

        public void Begin(RopeState state)
        {
            var along = state.Worked(_step.alongStrandId);
            if (along.Count < 2) along = state.StartPath(_step.alongStrandId);

            Reference = FollowGeometry.Reference(along, _step.reverse, _step.trimStart, _step.trimEnd);
            Path = FollowGeometry.Offset(Reference, _step.laneOffset * FollowGeometry.SideSign(_step.side));
            Progress = 0f;
            IsDeviating = false;
        }

        public StepStatus OnPointer(KnotPointerSample sample)
        {
            if (sample.Phase != PointerPhase.Moved)
            {
                IsDeviating = false;
                return StepStatus.InProgress;
            }

            float closest = Reference.ClosestDistance(sample.Position, Progress - _maxAdvance, Progress + _maxAdvance, out float gap);
            IsDeviating = gap > Tolerance || IsOnWrongSide(sample.Position, closest, gap);
            if (IsDeviating) return StepStatus.InProgress;

            if (closest > Progress) Progress = closest;

            if (Progress >= Reference.Length * CompleteFraction)
            {
                Progress = Reference.Length;
                return StepStatus.Completed;
            }
            return StepStatus.InProgress;
        }

        private bool IsOnWrongSide(Vector2 position, float closest, float gap)
        {
            if (_step.side == FollowSide.Any || gap < SideEpsilon) return false;

            Vector2 tangent = Reference.PointAt(closest + TangentProbe) - Reference.PointAt(closest - TangentProbe);
            Vector2 offset = position - Reference.PointAt(closest);
            float cross = tangent.x * offset.y - tangent.y * offset.x;
            return _step.side == FollowSide.Left ? cross < 0f : cross > 0f;
        }
    }
}
