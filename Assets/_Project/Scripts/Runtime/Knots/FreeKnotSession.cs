using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Свободная вязка. В данных берём коренную часть и слои, форму рисует игрок.
    /// Координаты пересечения задаются длинами вдоль каждой из двух ветвей.
    /// </summary>
    public sealed class FreeKnotSession
    {
        public readonly struct Crossing
        {
            public readonly float Earlier, Later;
            public readonly Vector2 Position;
            public readonly bool Over, External;
            public readonly int Direction;

            public Crossing(float earlier, float later, Vector2 position, bool over, int direction, bool external = false)
            {
                Earlier = earlier;
                Later = later;
                Position = position;
                Over = over;
                Direction = direction;
                External = external;
            }
        }

        // Линия только дополняется, поэтому для отмены достаточно запомнить границы списков.
        private struct Checkpoint
        {
            public int Points, Answers;
            public Vector2 End, Sample;
            public Crossing? Question;
            public FreeReturnPath Return;
            public Polyline First;
            public float ReturnDistance;
        }

        private const float Spacing = 0.08f;
        private readonly FreeKnotPattern _pattern;
        private readonly float _scale;
        private readonly KnotDefinition _knot;
        private readonly float _grab;
        private readonly List<Vector2> _points = new List<Vector2>();
        private readonly List<float> _lengths = new List<float>();
        private readonly List<Crossing> _crossings = new List<Crossing>();
        private readonly Stack<Checkpoint> _history = new Stack<Checkpoint>();
        private Polyline _first;
        public bool Switched => _first != null;
        public Strand ActiveStrand => Switched ? _pattern.Second : _knot.PrimaryStrand;
        public Strand MovingBight => _knot.PrimaryStrand.IsMovingBight ? _knot.PrimaryStrand
            : _pattern.Second != null && _pattern.Second.IsMovingBight ? _pattern.Second : null;
        public int Split => _pattern.Split;
        public bool Changing => !Switched && _crossings.Count == Split;
        public bool HasSlack => _knot.PrimaryStrand.HasSlack;
        public Polyline FixedTail => HasSlack ? _pattern.Other : null;
        public float GapFrom { get; private set; }
        public float GapTo { get; private set; }
        private float _standing;
        private Vector2 _sample, _offset;
        private bool _startStroke;
        private Crossing? _question;
        private string _error;
        private readonly bool _checkAtEnd;
        private readonly FigureEightShape _eight;
        internal bool Mirrored => _pattern.Mirrored(_crossings);
        public bool GeometryError { get; private set; }
        private readonly List<bool> _manual = new List<bool>();
        private readonly Stack<int> _corrections = new Stack<int>();
        private readonly List<int> _originalErrors = new List<int>();
        public int ErrorNumber(int crossing) => _originalErrors.IndexOf(crossing) + 1;
        public int Focus { get; private set; } = -1;
        public bool Reviewing => Focus >= 0;
        // Результат уже подсчитан, но разбор открывается только по запросу игрока.
        public bool Failed => ErrorsLeft > 0 && !Reviewing;
        public int ErrorsLeft { get; private set; }
        public int ManualCount { get; private set; }
        public int? Accuracy { get; private set; }
        public bool IsWrong(int index) => _crossings[index].Over != LayerAt(index);
        // Только в упражнении Эхо можно перевернуть все слои восьмёрки.
        internal bool FirstLayerSetsPattern { get; set; }
        private bool InvertLayers => FirstLayerSetsPattern && _crossings.Count > 0 &&
            _crossings[0].Over != _knot.crossings[0].isOver;
        internal bool LayerAt(int index) => index < PrimaryCount ? _knot.crossings[index].isOver ^ InvertLayers
            : Return.Passes[index - PrimaryCount].over;

        public FreeKnotSession(KnotDefinition knot, float grabScale = 1f, KnotLayout layout = null, bool checkAtEnd = false)
        {
            _checkAtEnd = checkAtEnd;
            if (knot.checkFigureEightShape) _eight = new FigureEightShape(knot.StandingPart);
            _knot = knot;
            _pattern = new FreeKnotPattern(knot, layout ?? new KnotLayout(knot));
            _scale = grabScale;
            _grab = knot.grabRadius * grabScale;
            Reset();
        }

        public IReadOnlyList<Vector2> Points => _points;
        public IReadOnlyList<float> Lengths => _lengths;
        public IReadOnlyList<Crossing> Crossings => _crossings;
        public Vector2 End { get; private set; }
        public bool Holding { get; private set; }
        public bool Completed { get; private set; }
        public bool Waiting => _question.HasValue;
        public bool HasError => _error != null;
        public bool CanUndo => !Failed && _history.Count > 0;
        public bool Automatic { get; private set; }
        public bool? SelectedOver { get; private set; }
        public Polyline Other => _first ?? _pattern.Other;
        public bool IsAnchor => _pattern.IsAnchor;
        public bool HasReturn => _pattern.HasReturn;
        public int PrimaryCount => _pattern.Count;
        public FreeReturnPath Return { get; private set; }
        public float ReturnDistance { get; private set; }
        private int ReturnIndex => _crossings.Count - PrimaryCount;
        public bool CanChoose => !Changing && !Completed && (Return == null ? _crossings.Count < PrimaryCount
            : ReturnIndex < Return.Passes.Count);
        public bool ExpectedOver => CanChoose && LayerAt(_crossings.Count);
        public int Step => Changing ? _knot.crossings[Split].stepIndex - 1 : Return == null ? _pattern.Step(_crossings.Count)
            : _pattern.LastTrace + (ReturnIndex < 2 ? 1 : ReturnIndex == 2 ? 2 : 3);

        internal FreeKnotPattern Pattern => _pattern;
        public int HintIndex => HintAt(_crossings.Count, Switched || Return != null);

        // Индекс относится к инструкции движения. Вопрос, ошибка и переключатели его не меняют.
        public int HintAt(int count, bool second)
        {
            int index = 0;
            for (int i = 1; i <= Mathf.Min(count, PrimaryCount); i++)
                if (i == Split || _pattern.Hint(i) != _pattern.Hint(i - 1)) index++;
            if (Split >= 0 && (count > Split || count == Split && second)) index++;
            if (HasReturn && second)
            {
                int passed = count - PrimaryCount;
                index += passed < 2 ? 1 : passed == 2 ? 2 : 3;
            }
            return index;
        }

        public string Message
        {
            get
            {
                if (Failed) return "";
                if (Reviewing) return $"Осталось исправить {ErrorsLeft}. Выбери номер или перехлёст и нажми «Над» или «Под».";
                if (Completed) return "Узел проверен. Затягиваем верёвку…";
                if (HasError) return _error;
                if (Waiting) return "Как провести конец? Выбери «Над» или «Под», затем снова возьми конец.";
                if (Changing) return HasSlack ? "Соедини концы у правой ветви." : "Вытяни первый хвост вправо и возьми вторую верёвку.";
                return Return == null ? _pattern.Hint(_crossings.Count, Mirrored) : _knot.steps[Step].hint;
            }
        }

        public void Reset()
        {
            GeometryError = false;
            _first = null;
            Return = null;
            ReturnDistance = 0;
            _points.Clear();
            _lengths.Clear();
            _history.Clear();
            _crossings.Clear();
            _manual.Clear();
            ClearReview();
            foreach (var point in _knot.StandingPart) Append(point);
            _standing = _lengths[_lengths.Count - 1];
            End = _sample = _points[_points.Count - 1];
            _error = null;
            _question = null;
            SelectedOver = null;
            Holding = Completed = false;
        }

        public bool Grab(Vector2 position)
        {
            if (GeometryError || Failed || Reviewing || Waiting || Completed || Holding || Vector2.Distance(position, End) > _grab) return false;
            _offset = End - position;
            Holding = _startStroke = true;
            _error = null;
            return true;
        }

        public bool CanFinishOnRelease => Holding && Return == null && !Waiting &&
            TailReady(_points[_points.Count - 1], true);

        public void Release()
        {
            if (CanFinishOnRelease) FinishTail(_points[_points.Count - 1]);
            Holding = false;
        }

        private bool TailReady(Vector2 point, bool released)
        {
            if (Changing)
                return !(released && HasSlack) && _pattern.ReadyToSwitch(point, _crossings[Split - 1], released);
            return _crossings.Count == PrimaryCount &&
                _pattern.TailReady(point, _lengths[_lengths.Count - 1], _crossings, released);
        }

        private void FinishTail(Vector2 point)
        {
            if (Changing)
            {
                SwitchStrand();
                return;
            }
            End = _sample = point;
            Holding = false;
            if (HasReturn)
            {
                Return = new FreeReturnPath(this, _standing, (FollowStep)_knot.steps[_pattern.LastTrace + 1]);
                End = Return.Lane.Start;
            }
            else Finish();
        }

        public void Move(Vector2 position)
        {
            if (!Holding || Waiting || Completed) return;
            Vector2 target = position + _offset;
            if ((target - End).sqrMagnitude < 1e-10f) return;
            if (_startStroke)
            {
                Remember();
                _startStroke = false;
            }

            if (Return != null)
            {
                MoveReturn(target);
                return;
            }

            // Пространственный шаг вместо таймера. Сглаживаем только новую точку, оставляя
            // живой кончик прямо под хватом. Проверка и отрисовка используют одну геометрию.
            while ((target - _sample).sqrMagnitude >= Spacing * Spacing)
            {
                _sample = Vector2.MoveTowards(_sample, target, Spacing);
                Vector2 last = _points[_points.Count - 1];
                var next = Vector2.Lerp(last, _sample, 0.55f);
                if (FindCrossing(last, next, out var hit))
                {
                    if (Changing || !_pattern.Allows(hit, _crossings))
                    {
                        _sample = End = last;
                        Holding = false;
                        SelectedOver = null;
                        _error = CanChoose ? "Не та ветвь. Отмени движение. " + _pattern.Hint(_crossings.Count, Mirrored)
                            : "Лишнее пересечение. Отмени движение и выведи конец.";
                        return;
                    }

                    string problem = _eight != null && _crossings.Count < 4
                        ? _eight.CheckCrossing(this, hit)
                        : FreeKnotShape.CheckCrossing(this, hit);
                    if (problem != null)
                    {
                        RejectShape(last, problem);
                        return;
                    }
                    Append(next);
                    End = _sample = next;
                    if (!Pass(hit)) return;
                }
                else Append(next);

                if (_crossings.Count == PrimaryCount && TailReady(next, true))
                {
                    var offset = next - _crossings[PrimaryCount - 1].Position;
                    bool endsWithEight = _eight != null && PrimaryCount == 4;
                    if (endsWithEight ? !_eight.TailFits(offset) : !FreeKnotShape.TailFits(offset, _pattern.Exit(Mirrored)))
                    {
                        RejectShape(next, endsWithEight ? "Отмени ход и выведи конец правее, вдоль коренной части."
                            : "Отмени ход и выведи конец прямее от последнего перехлёста.");
                        return;
                    }
                }
                if (TailReady(next, false))
                {
                    FinishTail(next);
                    return;
                }
            }
            End = target;
        }

        private void RejectShape(Vector2 stop, string message)
        {
            _sample = End = stop;
            Holding = false;
            SelectedOver = null;
            GeometryError = true;
            _error = message;
        }

        private void SwitchStrand()
        {
            if (HasSlack) Append(_pattern.FirstPath.End);
            _first = new Polyline(_points);
            _points.Clear();
            _lengths.Clear();
            if (ActiveStrand.IsMiddleBight)
            {
                // Возьмём верхнее окно там, где его нарисовал игрок.
                var loop = _crossings[0];
                float span = loop.Later - loop.Earlier;
                float middle = loop.Earlier + span * 0.5f;
                var source = ActiveStrand.middleOf;
                float fraction = (source.to - source.from) /
                    (_knot.crossings[0].distance - _knot.crossings[0].otherDistance);
                GapFrom = middle - span * fraction * 0.5f;
                GapTo = middle + span * fraction * 0.5f;
                var apex = _first.PointAt(middle);
                Append(apex + (loop.Position - apex).normalized * ActiveStrand.bightHalfGap);
            }
            else foreach (var point in ActiveStrand.startPath) Append(point);
            End = _sample = _points[_points.Count - 1];
            Holding = false;
            SelectedOver = null;
        }

        private void MoveReturn(Vector2 target)
        {
            // Ограничиваем поиск текущей ветвью, чтобы на пересечении не срезать петлю.
            var lane = Return.Lane;
            float next = lane.ClosestDistance(target, ReturnDistance - 0.45f, ReturnDistance + 0.65f, out float gap);
            if (gap > ((FollowStep)_knot.steps[Step]).corridor * _scale)
            {
                _error = "Верни конец к первой верёвке.";
                return;
            }
            _error = null;
            while (CanChoose && Return.Passes[ReturnIndex].distance <= next)
            {
                ReturnDistance = Return.Passes[ReturnIndex].distance;
                End = lane.PointAt(ReturnDistance);
                if (!Pass(new Crossing(0, ReturnDistance, End, false, 0))) return;
            }
            ReturnDistance = Mathf.Max(next, ReturnDistance);
            End = lane.PointAt(ReturnDistance);
            if (!CanChoose && lane.Length - ReturnDistance < Spacing)
            {
                End = lane.End;
                ReturnDistance = lane.Length;
                Finish();
                Holding = false;
            }
        }

        private bool Pass(Crossing hit)
        {
            _question = hit;
            if (Automatic) AcceptCrossing(ExpectedOver);
            else if (SelectedOver.HasValue) Choose(SelectedOver.Value);
            if (Waiting)
            {
                Holding = false;
                return false;
            }
            // Продолжаем тот же длинный ход, но следующий ответ уже независим.
            Remember();
            return true;
        }

        public void SetAutomatic(bool enabled)
        {
            if (Automatic == enabled) return;
            Automatic = enabled;
            SelectedOver = null;
            if (Automatic && Waiting) AcceptCrossing(ExpectedOver);
        }

        public void Choose(bool over)
        {
            if (Reviewing)
            {
                if (over == _crossings[Focus].Over)
                {
                    _error = "Этот слой уже выбран";
                    return;
                }
                _error = null;
                _corrections.Push(Focus);
                Flip(Focus);
                ErrorsLeft--;
                if (ErrorsLeft > 0) NextError();
                else
                {
                    Focus = -1;
                    Completed = true;
                }
                return;
            }
            if (Automatic || !CanChoose) return;
            if (!Waiting)
            {
                SelectedOver = SelectedOver == over ? (bool?)null : over;
                return;
            }

            SelectedOver = null;
            if (!_checkAtEnd && ExpectedOver != over)
            {
                _error = over ? "Здесь конец должен пройти под верёвкой. Попробуй ещё раз."
                              : "Здесь конец должен пройти над верёвкой. Попробуй ещё раз.";
                return;
            }

            Remember();
            AcceptCrossing(over);
        }

        private void AcceptCrossing(bool over)
        {
            _manual.Add(!Automatic);
            var hit = _question.Value;
            _crossings.Add(new Crossing(hit.Earlier, hit.Later, hit.Position, over, hit.Direction, hit.External));
            _question = null;
            _error = null;
        }

        private void ClearReview()
        {
            _corrections.Clear();
            _originalErrors.Clear();
            Focus = -1;
            ManualCount = ErrorsLeft = 0;
            Accuracy = null;
        }

        private void Finish()
        {
            for (int i = 0; i < _crossings.Count; i++)
            {
                if (_manual[i]) ManualCount++;
                if (!IsWrong(i)) continue;
                _originalErrors.Add(i);
                ErrorsLeft++;
            }
            // Оценка фиксируется до первого исправления. Автовыбор всегда верен.
            if (ManualCount > 0)
                Accuracy = Mathf.RoundToInt(100f * (ManualCount - ErrorsLeft) / ManualCount);
            Completed = ErrorsLeft == 0;
        }

        public void BeginReview()
        {
            if (!Failed) return;
            for (int i = 0; i < _crossings.Count; i++)
                if (IsWrong(i))
                {
                    Focus = i;
                    return;
                }
        }

        private void Flip(int index)
        {
            var c = _crossings[index];
            _crossings[index] = new Crossing(c.Earlier, c.Later, c.Position, !c.Over, c.Direction, c.External);
        }

        public void NextError()
        {
            if (!Reviewing) return;
            _error = null;
            do { Focus = (Focus + 1) % _crossings.Count; } while (!IsWrong(Focus));
        }

        public void FocusAt(Vector2 point)
        {
            if (!Reviewing) return;
            float best = _grab;
            for (int i = 0; i < _crossings.Count; i++)
            {
                float distance = Vector2.Distance(point, _crossings[i].Position);
                if (distance >= best || !IsWrong(i)) continue;
                best = distance;
                Focus = i;
                _error = null;
            }
        }

        private void Remember()
        {
            _history.Push(new Checkpoint
            {
                Points = _points.Count, Answers = _crossings.Count, End = End, Sample = _sample, Question = _question,
                First = _first, Return = Return, ReturnDistance = ReturnDistance
            });
        }

        public void Undo()
        {
            if (!CanUndo) return;
            if (_corrections.Count > 0)
            {
                Focus = _corrections.Pop();
                Flip(Focus);
                ErrorsLeft++;
                Completed = false;
                _error = null;
                return;
            }
            GeometryError = false;
            ClearReview();
            // После переключения пропускаем старые паузы ручного выбора.
            Checkpoint prior;
            do { prior = _history.Pop(); }
            while (Automatic && prior.Question.HasValue && CanUndo);
            if (Switched && prior.First == null)
            {
                _points.Clear();
                _lengths.Clear();
                for (int i = 0; i < _first.Count; i++) Append(_first[i]);
                _first = null;
            }
            _points.RemoveRange(prior.Points, _points.Count - prior.Points);
            _lengths.RemoveRange(prior.Points, _lengths.Count - prior.Points);
            _crossings.RemoveRange(prior.Answers, _crossings.Count - prior.Answers);
            _manual.RemoveRange(prior.Answers, _manual.Count - prior.Answers);
            Return = prior.Return;
            ReturnDistance = prior.ReturnDistance;
            End = prior.End;
            _sample = prior.Sample;
            _question = prior.Question;
            _error = null;
            SelectedOver = null;
            Holding = Completed = false;
        }

        /// <summary>Участки образца для подсказки. В проверке движения они не участвуют.</summary>
        public Polyline[] BuildGuides(KnotLayout layout)
        {
            var paths = new Polyline[PrimaryCount + (Split < 0 ? 1 : 2)];
            var rope = layout.Rope;
            int index = 0;
            var buffer = new List<Vector2>();
            float start = layout.ToRopeDistance(0, 0f);
            for (int i = 0; i < _knot.crossings.Count; i++)
            {
                if (i == Split)
                {
                    rope.CopyRange(start, rope.Length, buffer);
                    paths[index++] = new Polyline(buffer);
                    rope = _pattern.SecondPath;
                    start = _pattern.SecondStart;
                }
                var hit = _knot.crossings[i];
                layout.TryLocate(_knot.MovingStrandOf(hit), hit.stepIndex, hit.distance, out _, out float crossing);
                // Мишень чуть за ветвью, чтобы игрок прошёл её целиком.
                rope.CopyRange(start, crossing + 0.45f, buffer);
                paths[index++] = new Polyline(buffer);
                start = crossing;
            }
            rope.CopyRange(start, rope.Length, buffer);
            if (_pattern.TailExtension != Vector2.zero)
                buffer.Add(rope.End + _pattern.TailExtension);
            paths[paths.Length - 1] = new Polyline(buffer);
            return paths;
        }

        private void Append(Vector2 point)
        {
            float length = 0f;
            if (_points.Count > 0)
            {
                int i = _points.Count - 1;
                float delta = Vector2.Distance(_points[i], point);
                if (delta < 1e-6f) return;
                length = _lengths[i] + delta;
            }
            _lengths.Add(length);
            _points.Add(point);
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private bool FindCrossing(Vector2 from, Vector2 to, out Crossing hit)
        {
            var motion = to - from;
            float length = _lengths[_lengths.Count - 1];
            float nearest = float.PositiveInfinity;
            Crossing best = default;
            for (int i = 1; i < _points.Count && _lengths[i] < length - 0.25f; i++)
                Consider(_points[i - 1], _points[i], _lengths[i - 1], _lengths[i], false);
            if (Other != null && (!HasSlack || Switched))
                for (int i = 1; i < Other.Count; i++)
                    Consider(Other[i - 1], Other[i], Other.DistanceAt(i - 1), Other.DistanceAt(i), true);

            hit = best;
            return nearest < float.PositiveInfinity;

            void Consider(Vector2 a, Vector2 b, float start, float end, bool external)
            {
                var branch = b - a;
                float det = Cross(branch, motion);
                if (Mathf.Abs(det) < 1e-8f) return;
                float t = Cross(from - a, branch) / det;
                float u = Cross(from - a, motion) / det;
                if (t <= 0f || t > 1f || t >= nearest || u < 0f || u > 1f) return;
                float along = Mathf.Lerp(start, end, u);
                if (external && Switched && HasSlack && along > GapFrom && along < GapTo) return;
                nearest = t;
                best = new Crossing(along, length + t * motion.magnitude,
                    from + t * motion, false, det > 0 ? 1 : -1, external);
            }
        }
    }
}
