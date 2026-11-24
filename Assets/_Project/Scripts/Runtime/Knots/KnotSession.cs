using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    public enum KnotSessionState
    {
        InProgress,
        Completed
    }

    /// <summary>
    /// Состояние вязки одного узла — раннер шагов. Чистая логика: получает позиции указателя в координатах узла,
    /// ничего не знает о вводе и отрисовке. Проверку каждого шага делает его <see cref="IStepChecker"/>.
    /// </summary>
    public sealed class KnotSession
    {
        // Ближе этого к ведомой части зафиксированный кончик отдельно не хватается.
        private const float PinnedTouchDistance = 0.3f;

        private readonly IReadOnlyList<Strand> _strands;
        private readonly IReadOnlyList<KnotStep> _steps;
        private readonly IStepChecker[] _checkers;
        private readonly float _grabRadius;
        private RopeState _state;

        /// <param name="toleranceScale">Множитель допуска и радиуса захвата: на тач-экране палец толще курсора.</param>
        public KnotSession(KnotDefinition knot, float toleranceScale = 1f)
            : this(knot.strands, knot.steps, knot.grabRadius, knot.maxAdvance, toleranceScale, knot.anchors)
        {
        }

        /// <summary>Узел из одной пряди, которая начинается в начале первого шага.</summary>
        /// <param name="grabRadius">Насколько близко к концу верёвки нужно нажать, чтобы его схватить.</param>
        /// <param name="maxAdvance">Окно поиска вдоль пути за одно движение: защищает от перескока.</param>
        /// <param name="toleranceScale">Множитель допуска и радиуса захвата: на тач-экране палец толще курсора.</param>
        public KnotSession(IReadOnlyList<KnotStep> steps, float grabRadius, float maxAdvance, float toleranceScale = 1f)
            : this(ImplicitStrands(steps), steps, grabRadius, maxAdvance, toleranceScale)
        {
        }

        /// <param name="anchors">Опоры узла: вокруг них обматывают.</param>
        public KnotSession(IReadOnlyList<Strand> strands, IReadOnlyList<KnotStep> steps, float grabRadius, float maxAdvance,
            float toleranceScale = 1f, IReadOnlyList<AnchorDefinition> anchors = null)
        {
            if (steps == null || steps.Count == 0)
            {
                throw new ArgumentException("У узла должен быть хотя бы один шаг.", nameof(steps));
            }

            _strands = strands;
            _steps = steps;
            var context = new StepCheckerContext(toleranceScale, maxAdvance, anchors);
            _checkers = new IStepChecker[steps.Count];
            for (int i = 0; i < steps.Count; i++)
            {
                _checkers[i] = steps[i].CreateChecker(context);
            }

            _grabRadius = grabRadius * toleranceScale;
            Reset();
        }

        /// <summary>Шаг пройден до конца. Аргумент — индекс пройденного шага.</summary>
        public event Action<int> StepCompleted;

        /// <summary>Шаг провален (например, петля скручена не в ту сторону) и начат заново.</summary>
        public event Action<int> StepFailed;

        /// <summary>Пройден последний шаг.</summary>
        public event Action Completed;

        /// <summary>Схватили конец не той пряди. Аргумент — её имя. Мягкая ошибка: прогресс не меняется.</summary>
        public event Action<string> WrongStrandGrabbed;

        /// <summary>Прядь, конец которой ошибочно держат сейчас; null — такой нет.</summary>
        public string WrongStrandId { get; private set; }

        /// <summary>Где лежит то, что ошибочно схватили: конец другой пряди или хвост петли.</summary>
        public Vector2 WrongGrabPosition { get; private set; }

        public IReadOnlyList<Strand> Strands => _strands;

        public KnotSessionState State { get; private set; } = KnotSessionState.InProgress;
        public int StepCount => _checkers.Length;
        public int CurrentStepIndex { get; private set; }

        /// <summary>Прядь, конец которой ведётся на текущем шаге.</summary>
        public string CurrentStrandId => _steps[CurrentIndex].strandId;

        /// <summary>Как сейчас лежат пряди.</summary>
        public RopeState Rope => _state;

        /// <summary>Проверяльщик шага с индексом <paramref name="index"/>.</summary>
        public IStepChecker Checker(int index) => _checkers[index];

        /// <summary>Проверяльщик текущего шага.</summary>
        public IStepChecker CurrentChecker => _checkers[CurrentIndex];

        /// <summary>Пройденное расстояние вдоль пути текущего шага.</summary>
        public float StepDistance => State == KnotSessionState.Completed || CurrentPathChecker == null
            ? 0f
            : CurrentPathChecker.Distance;

        /// <summary>
        /// Пройденное на текущем шаге вдоль пути из данных (у хода по точкам после обмотки путь начинается стыком
        /// от конца следа, <see cref="IJoinedPathChecker"/>). По нему рисуется верёвка, уложенная по данным.
        /// </summary>
        public float LaidStepDistance => State != KnotSessionState.Completed && CurrentChecker is IJoinedPathChecker joined
            ? joined.DataDistance(joined.Distance)
            : StepDistance;

        /// <summary>Сколько начала пути данных шага не укладывается: его заменил стык от конца следа.</summary>
        public float StepJoinFrom(int index) => _checkers[index] is IJoinedPathChecker joined ? joined.JoinFrom : 0f;

        /// <summary>Прогресс текущего шага от 0 до 1.</summary>
        public float StepProgress
        {
            get
            {
                if (State == KnotSessionState.Completed) return 1f;
                if (CurrentChecker is ITrailStepChecker trail) return trail.Progress;
                var path = CurrentPathChecker;
                return path == null ? 0f : path.Distance / path.Path.Length;
            }
        }

        /// <summary>Игрок держит конец верёвки.</summary>
        public bool IsHolding { get; private set; }

        /// <summary>Указатель ушёл с того, что требует шаг, дальше допуска.</summary>
        public bool IsDeviating { get; private set; }

        /// <summary>Текущее положение ходового конца.</summary>
        public Vector2 EndPosition
        {
            get
            {
                if (State != KnotSessionState.Completed && CurrentChecker is ITrailStepChecker trail && trail.Trail.Count > 0)
                {
                    return trail.Trail[trail.Trail.Count - 1];
                }

                var path = State == KnotSessionState.Completed ? null : CurrentPathChecker;
                return path != null ? path.Path.PointAt(path.Distance) : _state.EndOf(_steps[CurrentIndex].strandId);
            }
        }

        public float CurrentTolerance => CurrentPathChecker?.Tolerance ?? 0f;

        /// <summary>Линия, по которой ложится конец на текущем шаге; null — у шага её нет.</summary>
        public Polyline CurrentPath => CurrentPathChecker?.Path;

        /// <summary>Где сейчас конец пряди: у активной — там, куда его довели на текущем шаге.</summary>
        public Vector2 StrandEnd(string strandId)
        {
            return State != KnotSessionState.Completed && strandId == CurrentStrandId
                ? EndPosition
                : _state.EndOf(strandId);
        }

        /// <summary>Где лежит зафиксированный кончик пряди (смена «конец → петля»); null — смены ещё не было.</summary>
        public Vector2? PinnedTip(string strandId) => LeadForms.PinnedTip(_steps, strandId, CurrentIndex);

        private int CurrentIndex => Mathf.Min(CurrentStepIndex, _checkers.Length - 1);

        private IPathStepChecker CurrentPathChecker => _checkers[CurrentIndex] as IPathStepChecker;

        /// <summary>
        /// Нажатие. Конец верёвки хватается, только если нажали рядом с ним.
        /// </summary>
        public bool PointerDown(Vector2 position)
        {
            if (State == KnotSessionState.Completed) return false;

            // Неподвижная часть может лежать рядом с тем, что ведём: нажатие достаётся тому, что ближе.
            float toEnd = Vector2.Distance(position, EndPosition);
            bool nearerResting = false;
            foreach (var resting in RestingHeads()) nearerResting |= Vector2.Distance(position, resting) < toEnd;
            IsHolding = toEnd <= _grabRadius && !nearerResting;
            IsDeviating = false;
            WrongStrandId = null;
            if (IsHolding)
            {
                CurrentChecker.OnPointer(new KnotPointerSample(PointerPhase.Pressed, position));
                return true;
            }

            WrongStrandId = FindWrongGrab(position, out Vector2 grabbed);
            if (WrongStrandId != null)
            {
                WrongGrabPosition = grabbed;
                WrongStrandGrabbed?.Invoke(WrongStrandId);
            }
            return false;
        }

        /// <summary>
        /// Что лишнее лежит под указателем: конец неактивной пряди или хвост ведомой петли (в том числе активной);
        /// null — ничего. Неподвижная прядь тоже считается: взять её нельзя, но захват — та же мягкая ошибка «не тот конец».
        /// </summary>
        private string FindWrongGrab(Vector2 position, out Vector2 grabbed)
        {
            string current = CurrentStrandId;
            foreach (var resting in RestingHeads())
            {
                if (Vector2.Distance(position, resting) > _grabRadius) continue;
                grabbed = resting;
                return current;
            }

            foreach (var strand in _strands)
            {
                // Изгиба на середине до его первого шага нет: там лежит окно другой пряди.
                if (strand.IsMiddleBight && !MiddleOfRope.HasBegun(_steps, strand, CurrentIndex, false)) continue;
                if (strand.id != current)
                {
                    grabbed = _state.EndOf(strand.id);
                    if (Vector2.Distance(position, grabbed) <= _grabRadius) return strand.id;
                }
                if (!strand.IsMovingBight) continue;

                // Хвосты лежат рядом, оба могут попасть в радиус захвата: отмечаем ближайший.
                float nearest = _grabRadius;
                bool found = false;
                grabbed = default;
                foreach (var tail in strand.BightTails())
                {
                    float distance = Vector2.Distance(position, tail);
                    if (distance > nearest) continue;
                    nearest = distance;
                    grabbed = tail;
                    found = true;
                }
                if (found) return strand.id;
            }

            grabbed = default;
            return null;
        }

        /// <summary>
        /// Что у активной пряди лежит неподвижно и взять нельзя: зафиксированный кончик,
        /// а пока ведут кончик — вершина ушей.
        /// </summary>
        private List<Vector2> RestingHeads()
        {
            var heads = new List<Vector2>();
            string current = CurrentStrandId;
            var pinned = PinnedTip(current);
            // Пока ведомая часть лежит вплотную к кончику, нажатие рядом — это хват за неё.
            if (pinned.HasValue && Vector2.Distance(pinned.Value, EndPosition) > PinnedTouchDistance) heads.Add(pinned.Value);
            if (_steps[CurrentIndex] is TraceStep trace && trace.leadTip) heads.Add(_state.EndOf(current));
            return heads;
        }

        public void PointerMove(Vector2 position)
        {
            if (!IsHolding || State == KnotSessionState.Completed) return;

            var status = CurrentChecker.OnPointer(new KnotPointerSample(PointerPhase.Moved, position));
            IsDeviating = CurrentChecker.IsDeviating;

            if (status == StepStatus.Completed)
            {
                CompleteStep();
            }
            else if (status == StepStatus.Failed)
            {
                CurrentChecker.Begin(_state);
                IsDeviating = true;
                StepFailed?.Invoke(CurrentStepIndex);
            }
        }

        public void PointerUp()
        {
            if (IsHolding && State != KnotSessionState.Completed)
            {
                CurrentChecker.OnPointer(new KnotPointerSample(PointerPhase.Released, EndPosition));
            }
            IsHolding = false;
            IsDeviating = false;
            WrongStrandId = null;
        }

        public void Reset()
        {
            State = KnotSessionState.InProgress;
            CurrentStepIndex = 0;
            IsHolding = false;
            IsDeviating = false;
            WrongStrandId = null;
            _state = new RopeState(_strands);
            _checkers[0].Begin(_state);
        }

        private void CompleteStep()
        {
            int finished = CurrentStepIndex;
            // Слои витков обмотки вокруг линии видны следующим шагам (проход под витками).
            if (_checkers[finished] is WrapChecker wrap && wrap.Target != null)
            {
                _state.RecordWrap(_steps[finished].strandId, WrapRecord.From(wrap));
            }
            // У обмотки с пунктиром есть и путь, и след: укладывается след — там, где на самом деле прошёл конец.
            if (_checkers[finished] is ITrailStepChecker trail)
            {
                if (trail.Trail.Count > 0) _state.Append(_steps[finished].strandId, trail.Trail, isTrail: true);
            }
            else if (_checkers[finished] is IPathStepChecker path && !IsTipLead(finished))
            {
                // Ведение кончика не двигает вершину ушей: следующий шаг пряди продолжается от неё.
                _state.Append(_steps[finished].strandId, ToList(path.Path));
            }

            if (finished == _checkers.Length - 1)
            {
                State = KnotSessionState.Completed;
                IsHolding = false;
                IsDeviating = false;
                StepCompleted?.Invoke(finished);
                Completed?.Invoke();
                return;
            }

            CurrentStepIndex++;
            _checkers[CurrentStepIndex].Begin(_state);
            // Следующий шаг ведёт другую прядь или другую часть этой (кончик, уши): её нужно взять заново.
            if (_steps[CurrentStepIndex].strandId != _steps[finished].strandId ||
                IsTipLead(CurrentStepIndex) || IsTipLead(finished))
            {
                IsHolding = false;
                IsDeviating = false;
            }
            StepCompleted?.Invoke(finished);
        }

        private bool IsTipLead(int stepIndex) => _steps[stepIndex] is TraceStep trace && trace.leadTip;

        private static List<Vector2> ToList(Polyline line)
        {
            var points = new List<Vector2>(line.Count);
            for (int i = 0; i < line.Count; i++) points.Add(line[i]);
            return points;
        }

        /// <summary>
        /// Пряди для узла, заданного только шагами: каждая начинается в начале своего первого шага по точкам.
        /// </summary>
        private static List<Strand> ImplicitStrands(IReadOnlyList<KnotStep> steps)
        {
            var strands = new List<Strand>();
            foreach (var step in steps)
            {
                if (strands.Exists(s => s.id == step.strandId)) continue;
                if (!(step is TraceStep trace))
                {
                    throw new ArgumentException($"Прядь «{step.strandId}» должна начинаться с шага по точкам.", nameof(steps));
                }
                strands.Add(new Strand { id = step.strandId, startPath = new List<Vector2> { trace.points[0] } });
            }
            return strands;
        }
    }
}
