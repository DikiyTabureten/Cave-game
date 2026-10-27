using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Пересечение линии кончиком при обмотке: где вдоль линии и в каком слое.
    /// </summary>
    public readonly struct WrapCrossing
    {
        public readonly float Distance;
        public readonly Vector2 Position;
        public readonly bool IsOver;

        public WrapCrossing(float distance, Vector2 position, bool isOver)
        {
            Distance = distance;
            Position = position;
            IsOver = isOver;
        }
    }

    /// <summary>
    /// Проверка обмотки. Два режима:
    /// вокруг опоры-круга — знаковый угол поворота кончика вокруг её центра (<see cref="TurnAccumulator"/>),
    /// оборот на каждые 360° в нужную сторону, 90° в обратную — провал;
    /// вокруг линии (опора-отрезок или прядь) — в виде сверху виток это пересечение линии сначала НАД, потом ПОД.
    /// Слой пересечения задаёт его направление: при clockwise «над» идёт слева направо относительно направления линии.
    /// Каждый следующий виток должен отступить от предыдущего не меньше чем на minSpacing и в сторону advance.
    /// </summary>
    public sealed class WrapChecker : IStepChecker
    {
        // Насколько можно повернуть не в ту сторону вокруг круга, прежде чем шаг провалится.
        private const float WrongWayLimit = 90f;
        // Оборот вокруг круга засчитывается чуть раньше полных 360°: точно замкнуть круг мышью трудно.
        private const float TurnSlack = 15f;
        // Полуширина участка линии, по которому оценивается её направление в точке пересечения.
        private const float TangentProbe = 0.05f;

        private readonly WrapStep _step;
        private readonly IReadOnlyList<AnchorDefinition> _anchors;
        private readonly float _reach;
        private readonly List<WrapCrossing> _crossings = new List<WrapCrossing>();

        private TurnAccumulator _turn;

        // Режим линии: прошлая позиция указателя, ожидающее пары «над» и где лёг прошлый виток.
        private Vector2 _last;
        private bool _hasLast;
        private bool _hasPendingOver;
        private WrapCrossing _pendingOver;
        private bool _hasLastTurn;
        private float _lastTurnDistance;
        private bool _rejected;

        public WrapChecker(WrapStep step, StepCheckerContext context)
        {
            _step = step;
            _anchors = context.Anchors;
            _reach = step.reach * context.ToleranceScale;
        }

        /// <summary>Сколько оборотов уже сделано.</summary>
        public int CompletedTurns { get; private set; }

        /// <summary>Линия, вокруг которой обматывают; null — обматывают опору-круг.</summary>
        public Polyline Line { get; private set; }

        /// <summary>Засчитанные пересечения линии по порядку: «над», «под», «над»… Для отрисовки слоёв.</summary>
        public IReadOnlyList<WrapCrossing> Crossings => _crossings;

        /// <summary>Накопленный угол вокруг круга в нужную сторону, в градусах.</summary>
        public float Turn => _turn?.TurnToward(_step.clockwise) ?? 0f;

        public bool IsDeviating { get; private set; }

        public void Begin(RopeState state)
        {
            CompletedTurns = 0;
            IsDeviating = false;
            _crossings.Clear();
            _hasLast = false;
            _hasPendingOver = false;
            _hasLastTurn = false;
            _rejected = false;
            _turn = null;
            Line = null;

            if (!string.IsNullOrEmpty(_step.targetAnchorId))
            {
                var anchor = FindAnchor(_step.targetAnchorId);
                if (anchor.shape.kind == AnchorShapeKind.Circle)
                {
                    _turn = new TurnAccumulator(anchor.shape.center, anchor.shape.radius, anchor.shape.radius + _reach);
                }
                else
                {
                    Line = new Polyline(new[] { anchor.shape.a, anchor.shape.b });
                }
                return;
            }

            Line = new Polyline(StrandLine(state));
        }

        public StepStatus OnPointer(KnotPointerSample sample)
        {
            return _turn != null ? OnPointerAroundCircle(sample) : OnPointerAroundLine(sample);
        }

        private StepStatus OnPointerAroundCircle(KnotPointerSample sample)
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

            CompletedTurns = Mathf.Max(0, Mathf.FloorToInt((wanted + TurnSlack) / 360f));
            return CompletedTurns >= _step.turns ? StepStatus.Completed : StepStatus.InProgress;
        }

        private StepStatus OnPointerAroundLine(KnotPointerSample sample)
        {
            if (sample.Phase != PointerPhase.Moved)
            {
                // Взяли заново: отрезок от старой позиции до новой — не движение кончика.
                _hasLast = false;
                IsDeviating = false;
                return StepStatus.InProgress;
            }

            Vector2 position = sample.Position;
            Line.ClosestDistance(position, 0f, Line.Length, out float gap);
            if (gap > _reach)
            {
                // Далеко от линии движение не учитывается, и пересечение через эти точки тоже.
                _hasLast = false;
                IsDeviating = true;
                return StepStatus.InProgress;
            }

            if (_hasLast)
            {
                foreach (var (distance, point) in Line.FindIntersections(_last, position))
                {
                    OnCrossing(new WrapCrossing(distance, point, IsOverCrossing(distance, position - _last)));
                }
            }

            _last = position;
            _hasLast = true;
            IsDeviating = _rejected;
            return CompletedTurns >= _step.turns ? StepStatus.Completed : StepStatus.InProgress;
        }

        /// <summary>
        /// «Над» при clockwise — кончик переходит линию слева направо (относительно её направления), «под» — обратно.
        /// </summary>
        private bool IsOverCrossing(float distance, Vector2 movement)
        {
            Vector2 tangent = Line.PointAt(distance + TangentProbe) - Line.PointAt(distance - TangentProbe);
            bool leftToRight = tangent.x * movement.y - tangent.y * movement.x < 0f;
            return leftToRight == _step.clockwise;
        }

        private void OnCrossing(WrapCrossing crossing)
        {
            if (crossing.IsOver)
            {
                // «Над» сразу после «над» (обошли конец линии): прошлое «над» не стало витком.
                bool overAfterOver = _hasPendingOver;

                if (_hasLastTurn && !IsSpacedFromLastTurn(crossing.Distance))
                {
                    // Виток лёг на прошлый или пошёл не в ту сторону: не засчитываем.
                    _rejected = true;
                    _hasPendingOver = false;
                    return;
                }

                _pendingOver = crossing;
                _hasPendingOver = true;
                _rejected = overAfterOver;
                return;
            }

            // «Под» без «над» перед ним — кончик заходит с другой стороны, это ещё не виток.
            if (!_hasPendingOver) return;

            _hasPendingOver = false;
            _crossings.Add(_pendingOver);
            _crossings.Add(crossing);
            _hasLastTurn = true;
            _lastTurnDistance = _pendingOver.Distance;
            CompletedTurns++;
        }

        private bool IsSpacedFromLastTurn(float distance)
        {
            if (Mathf.Abs(distance - _lastTurnDistance) < _step.minSpacing) return false;
            if (_step.advance == WrapAdvance.Any) return true;

            float target = Line.ClosestDistance(_step.advancePoint, 0f, Line.Length, out _);
            bool closer = Mathf.Abs(distance - target) < Mathf.Abs(_lastTurnDistance - target);
            return _step.advance == WrapAdvance.TowardPoint ? closer : !closer;
        }

        private AnchorDefinition FindAnchor(string id)
        {
            foreach (var anchor in _anchors)
            {
                if (anchor.id == id) return anchor;
            }
            throw new InvalidOperationException($"Опора «{id}» не найдена среди опор узла.");
        }

        /// <summary>Линия пряди: коренная часть и, если нужно, уложенное шагами.</summary>
        private List<Vector2> StrandLine(RopeState state)
        {
            var points = new List<Vector2>(state.StartPath(_step.targetStrandId));
            if (_step.standingPartOnly) return points;

            var worked = state.Worked(_step.targetStrandId);
            // Первая точка уложенного совпадает с концом исходного положения.
            for (int i = 1; i < worked.Count; i++) points.Add(worked[i]);
            return points;
        }
    }
}
