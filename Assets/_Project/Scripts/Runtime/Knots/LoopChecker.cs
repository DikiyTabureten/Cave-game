namespace CaveGame
{
    /// <summary>
    /// Проверка шага «Сделать петлю»: копит знаковый угол поворота кончика вокруг центра (<see cref="TurnAccumulator"/>).
    /// Петля в обратную сторону — это ошибка «над/под» для петли: шаг проваливается.
    /// </summary>
    public sealed class LoopChecker : IStepChecker
    {
        // Насколько можно повернуть не в ту сторону, прежде чем шаг провалится.
        private const float WrongWayLimit = 90f;

        private readonly LoopStep _step;
        private readonly TurnAccumulator _turn;

        public LoopChecker(LoopStep step)
        {
            _step = step;
            _turn = new TurnAccumulator(step.center, step.minRadius, step.maxRadius);
        }

        /// <summary>Накопленный угол в градусах: плюс — против часовой, минус — по часовой.</summary>
        public float Turn => _turn.Turn;

        public bool IsDeviating { get; private set; }

        public void Begin(RopeState state)
        {
            _turn.Reset();
            IsDeviating = false;
        }

        public StepStatus OnPointer(KnotPointerSample sample)
        {
            if (sample.Phase != PointerPhase.Moved)
            {
                _turn.Break();
                IsDeviating = false;
                return StepStatus.InProgress;
            }

            IsDeviating = !_turn.Add(sample.Position);
            if (IsDeviating) return StepStatus.InProgress;

            float wanted = _turn.TurnToward(_step.clockwise);
            if (wanted <= -WrongWayLimit) return StepStatus.Failed;
            return wanted >= _step.requiredTurn ? StepStatus.Completed : StepStatus.InProgress;
        }
    }
}
