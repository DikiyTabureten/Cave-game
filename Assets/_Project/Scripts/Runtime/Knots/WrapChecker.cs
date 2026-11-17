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
    /// вокруг линии (опора-отрезок или прядь) — в виде сверху виток это пара пересечений линии с чередованием слоёв:
    /// «над → под» или «под → над». Слой пересечения задаёт его направление: при clockwise «над» идёт слева направо
    /// относительно направления линии. Два пересечения подряд в одном слое — не виток.
    /// Каждый следующий виток должен отступить от предыдущего не меньше чем на minSpacing и в сторону advance.
    /// Если у шага есть пунктир-подсказка, это и его путь (<see cref="IPathStepChecker.Path"/>): кончик дальше допуска
    /// от пунктира — отклонение, и такие точки не учитываются, как у хода по точкам.
    /// </summary>
    public sealed class WrapChecker : ITrailStepChecker, IPathStepChecker
    {
        // Насколько можно повернуть не в ту сторону вокруг круга, прежде чем шаг провалится.
        private const float WrongWayLimit = 90f;
        // Оборот вокруг круга засчитывается чуть раньше полных 360°: точно замкнуть круг мышью трудно.
        private const float TurnSlack = 15f;
        // Полуширина участка линии, по которому оценивается её направление в точке пересечения.
        private const float TangentProbe = 0.05f;
        // Ближе этого точки следа не добавляются: след не разрастается, пока указатель стоит на месте.
        private const float TrailSpacing = 0.03f;
        // Пересечения одного слоя ближе этого вдоль линии — одно и то же пересечение.
        private const float SameCrossingDistance = 0.05f;

        private readonly WrapStep _step;
        private readonly IReadOnlyList<AnchorDefinition> _anchors;
        private readonly float _reach;
        private readonly float _maxAdvance;
        private readonly List<WrapCrossing> _crossings = new List<WrapCrossing>();
        private readonly List<Vector2> _trail = new List<Vector2>();

        private TurnAccumulator _turn;

        // Режим линии: прошлая позиция указателя, первое пересечение витка, ждущее пары, и где лёг прошлый виток.
        private Vector2 _last;
        private bool _hasLast;
        private bool _hasPending;
        private WrapCrossing _pending;
        private bool _hasLastTurn;
        private float _lastTurnDistance;
        private bool _rejected;
        private bool _hasPrevious;
        private WrapCrossing _previous;

        public WrapChecker(WrapStep step, StepCheckerContext context)
        {
            _step = step;
            _anchors = context.Anchors;
            _reach = step.reach * context.ToleranceScale;
            _maxAdvance = context.MaxAdvance;
            Tolerance = step.guideTolerance * context.ToleranceScale;
            if (step.guidePoints != null && step.guidePoints.Count >= 2) Path = new Polyline(step.guidePoints);
        }

        /// <summary>Пунктир-подсказка; null — у шага его нет.</summary>
        public Polyline Path { get; }

        /// <summary>Сколько пунктира пройдено.</summary>
        public float Distance { get; private set; }

        /// <summary>Допустимое отклонение от пунктира.</summary>
        public float Tolerance { get; }

        /// <summary>Сколько оборотов уже сделано.</summary>
        public int CompletedTurns { get; private set; }

        /// <summary>Линия, вокруг которой обматывают; null — обматывают опору-круг.</summary>
        public Polyline Line { get; private set; }

        /// <summary>Засчитанные пересечения линии по порядку, парами витков. Для отрисовки слоёв.</summary>
        public IReadOnlyList<WrapCrossing> Crossings => _crossings;

        public IReadOnlyList<Vector2> Trail => _trail;

        public float Progress => Mathf.Clamp01((float)CompletedTurns / _step.turns);

        /// <summary>Накопленный угол вокруг круга в нужную сторону, в градусах.</summary>
        public float Turn => _turn?.TurnToward(_step.clockwise) ?? 0f;

        public bool IsDeviating { get; private set; }

        public void Begin(RopeState state)
        {
            CompletedTurns = 0;
            Distance = 0f;
            IsDeviating = false;
            _crossings.Clear();
            _trail.Clear();
            // Без состояния (в тестах проверки) след начинается с первой точки указателя.
            if (state != null) _trail.Add(state.EndOf(_step.strandId));
            _hasLast = false;
            _hasPending = false;
            _hasPrevious = false;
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
            if (sample.Phase == PointerPhase.Moved && !FollowsGuide(sample.Position))
            {
                // Ушли с пунктира: точка не учитывается, и дуга или пересечение через неё не продолжаются.
                _turn?.Break();
                _hasLast = false;
                IsDeviating = true;
                return StepStatus.InProgress;
            }

            return _turn != null ? OnPointerAroundCircle(sample) : OnPointerAroundLine(sample);
        }

        /// <summary>Кончик в допуске от пунктира; заодно продвигает пройденное. Без пунктира — всегда да.</summary>
        private bool FollowsGuide(Vector2 position)
        {
            if (Path == null) return true;

            // Ищем только рядом с пройденным: так нельзя перескочить на соседний виток пунктира.
            float closest = Path.ClosestDistance(position, Distance - _maxAdvance, Distance + _maxAdvance, out float gap);
            if (gap > Tolerance) return false;
            if (closest > Distance) Distance = closest;
            return true;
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
            AddToTrail(sample.Position);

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
            AddToTrail(position);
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
            // Указатель встал точно на линию: одно пересечение нашлось в двух соседних отрезках движения.
            if (_hasPrevious && _previous.IsOver == crossing.IsOver &&
                Mathf.Abs(crossing.Distance - _previous.Distance) < SameCrossingDistance)
            {
                return;
            }
            _previous = crossing;
            _hasPrevious = true;

            if (_hasPending && _pending.IsOver != crossing.IsOver)
            {
                // Второе пересечение витка, в другом слое: виток готов.
                _hasPending = false;
                _crossings.Add(_pending);
                _crossings.Add(crossing);
                _hasLastTurn = true;
                _lastTurnDistance = _pending.Distance;
                CompletedTurns++;
                return;
            }

            // Тот же слой сразу после первого пересечения (обошли конец линии): прошлое пересечение не стало витком.
            bool sameLayerAgain = _hasPending;

            if (_hasLastTurn && !IsSpacedFromLastTurn(crossing.Distance))
            {
                // Виток лёг на прошлый или пошёл не в ту сторону: не засчитываем.
                _rejected = true;
                _hasPending = false;
                return;
            }

            _pending = crossing;
            _hasPending = true;
            _rejected = sameLayerAgain;
        }

        private void AddToTrail(Vector2 position)
        {
            if (_trail.Count == 0 || Vector2.Distance(_trail[_trail.Count - 1], position) >= TrailSpacing) _trail.Add(position);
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

        /// <summary>
        /// Линия пряди: коренная часть и, если нужно, уложенное шагами. У неподвижной петли это осевая: обе ветви
        /// обматываются разом, как одна толстая линия (горло петли), — один оборот даёт один виток, а не два.
        /// </summary>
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
