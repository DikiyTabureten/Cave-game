using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Проверка шага «Сделать петлю»: копит знаковый угол поворота кончика вокруг центра.
    /// В Unity ось Y смотрит вверх, поэтому «по часовой» на экране — отрицательный угол.
    /// Петля в обратную сторону — это ошибка «над/под» для петли: шаг проваливается.
    /// </summary>
    public sealed class LoopChecker : IStepChecker
    {
        // Насколько можно повернуть не в ту сторону, прежде чем шаг провалится.
        private const float WrongWayLimit = 90f;

        private readonly LoopStep _step;
        private float _lastAngle;
        private bool _hasLast;

        public LoopChecker(LoopStep step)
        {
            _step = step;
        }

        /// <summary>Накопленный угол в градусах: плюс — против часовой, минус — по часовой.</summary>
        public float Turn { get; private set; }

        public bool IsDeviating { get; private set; }

        public void Begin(RopeState state)
        {
            Turn = 0f;
            _hasLast = false;
            IsDeviating = false;
        }

        public StepStatus OnPointer(KnotPointerSample sample)
        {
            if (sample.Phase != PointerPhase.Moved)
            {
                // Отпустили или взяли заново: следующий угол не продолжает старую дугу.
                _hasLast = false;
                IsDeviating = false;
                return StepStatus.InProgress;
            }

            Vector2 offset = sample.Position - _step.center;
            float radius = offset.magnitude;
            IsDeviating = radius < _step.minRadius || radius > _step.maxRadius;
            if (IsDeviating)
            {
                // Вне кольца точки не учитываются, и дуга через них не продолжается.
                _hasLast = false;
                return StepStatus.InProgress;
            }

            float angle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
            if (_hasLast) Turn += Mathf.DeltaAngle(_lastAngle, angle);
            _lastAngle = angle;
            _hasLast = true;

            float wanted = _step.clockwise ? -Turn : Turn;
            if (wanted <= -WrongWayLimit) return StepStatus.Failed;
            return wanted >= _step.requiredTurn ? StepStatus.Completed : StepStatus.InProgress;
        }
    }
}
