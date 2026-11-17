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
        private readonly List<WrapCrossing> _live = new List<WrapCrossing>();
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

        // Режим пучка: с какой стороны от него кончик был в последний раз и где пересёк осевую.
        private bool _hasSide;
        private int _side;
        private bool _hasCenterHit;
        private float _centerHitDistance;
        private Vector2 _centerHitPoint;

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

        /// <summary>Что обматывают (линия, снятая при начале обмотки); null — опору-круг.</summary>
        public WrapTarget Target { get; private set; }

        /// <summary>Линия, вокруг которой обматывают; null — обматывают опору-круг.</summary>
        public Polyline Line => Target?.Line;

        /// <summary>Засчитанные пересечения линии по порядку, парами витков. Для отрисовки слоёв.</summary>
        public IReadOnlyList<WrapCrossing> Crossings => _crossings;

        /// <summary>
        /// Засчитанные пересечения и первое пересечение незакрытого витка: его слой известен сразу, по ожидаемому
        /// направлению обмотки, и рисуется, не дожидаясь закрытия оборота.
        /// </summary>
        public IReadOnlyList<WrapCrossing> LiveCrossings
        {
            get
            {
                _live.Clear();
                _live.AddRange(_crossings);
                if (_hasPending) _live.Add(_pending);
                return _live;
            }
        }

        /// <summary>Опора-кольцо (карабин, кольцо), вокруг которой обносят: сквозь неё можно продеть; иначе null.</summary>
        public AnchorDefinition Ring { get; private set; }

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
            _hasSide = false;
            _hasCenterHit = false;
            _turn = null;
            Ring = null;

            Target = WrapTarget.Build(_step, state, _anchors);
            if (Target == null)
            {
                var anchor = FindAnchor(_step.targetAnchorId);
                // Сквозь кольцо можно продеть: точки в его отверстии тоже учитываются.
                if (RingContour.IsRing(anchor)) Ring = anchor;
                float minRadius = Ring != null ? 0f : anchor.shape.radius;
                _turn = new TurnAccumulator(anchor.shape.center, minRadius, anchor.shape.radius + _reach);
            }
        }

        public StepStatus OnPointer(KnotPointerSample sample)
        {
            if (sample.Phase == PointerPhase.Moved && !FollowsGuide(sample.Position))
            {
                // Ушли с пунктира: точка не учитывается, и дуга или пересечение через неё не продолжаются.
                _turn?.Break();
                _hasLast = false;
                _hasSide = false;
                IsDeviating = true;
                return StepStatus.InProgress;
            }

            if (_turn != null) return OnPointerAroundCircle(sample);
            return Target.Members.Count > 1 ? OnPointerAroundBundle(sample) : OnPointerAroundLine(sample);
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
        /// Вокруг пучка: виток засчитывается, только когда кончик переходит пучок целиком — с одной его стороны
        /// (дальше полуширины от осевой) на другую. Обойти одну линию пучка, вернувшись на ту же сторону, —
        /// не пересечение. Место пересечения — где кончик прошёл осевую.
        /// </summary>
        private StepStatus OnPointerAroundBundle(KnotPointerSample sample)
        {
            if (sample.Phase != PointerPhase.Moved)
            {
                _hasLast = false;
                _hasSide = false;
                IsDeviating = false;
                return StepStatus.InProgress;
            }

            Vector2 position = sample.Position;
            float halfWidth = Target.HalfWidth;
            float along = Line.ClosestDistance(position, 0f, Line.Length, out float gap);
            if (gap > halfWidth + _reach)
            {
                _hasLast = false;
                _hasSide = false;
                IsDeviating = true;
                return StepStatus.InProgress;
            }

            if (_hasLast)
            {
                foreach (var (distance, point) in Line.FindIntersections(_last, position))
                {
                    _hasCenterHit = true;
                    _centerHitDistance = distance;
                    _centerHitPoint = point;
                }
            }

            if (gap > halfWidth)
            {
                Vector2 tangent = Line.PointAt(along + TangentProbe) - Line.PointAt(along - TangentProbe);
                Vector2 offset = position - Line.PointAt(along);
                int side = tangent.x * offset.y - tangent.y * offset.x > 0f ? 1 : -1;
                if (_hasSide && side != _side)
                {
                    float distance = _hasCenterHit ? _centerHitDistance : along;
                    Vector2 point = _hasCenterHit ? _centerHitPoint : Line.PointAt(along);
                    // Слева (side > 0) направо — так же, как в IsOverCrossing.
                    bool leftToRight = _side > 0;
                    OnCrossing(new WrapCrossing(distance, point, leftToRight == _step.clockwise));
                }
                _side = side;
                _hasSide = true;
                _hasCenterHit = false;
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
    }
}
