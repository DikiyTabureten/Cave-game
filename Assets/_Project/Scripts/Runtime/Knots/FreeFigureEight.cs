using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Попытка вязки восьмёрки. В данных берём коренную часть и слои, форму рисует игрок.
    /// Обе координаты пересечения — длины вдоль одной и той же уложенной линии.
    /// </summary>
    public sealed class FreeFigureEight
    {
        public readonly struct Crossing
        {
            public readonly float Earlier, Later;
            public readonly Vector2 Position;
            public readonly bool Over;
            public readonly int Direction;

            public Crossing(float earlier, float later, Vector2 position, bool over, int direction)
            {
                Earlier = earlier;
                Later = later;
                Position = position;
                Over = over;
                Direction = direction;
            }
        }

        // Линия только дополняется, поэтому для отмены достаточно запомнить границы списков.
        private struct Checkpoint
        {
            public int Points, Answers;
            public Vector2 End, Sample;
            public Crossing? Question;
        }

        private const float Spacing = 0.08f;
        private const float MinGap = 0.45f;
        private readonly KnotDefinition _knot;
        private readonly float _grab;
        private readonly List<Vector2> _points = new List<Vector2>();
        private readonly List<float> _lengths = new List<float>();
        private readonly List<Crossing> _crossings = new List<Crossing>(4);
        private readonly Stack<Checkpoint> _history = new Stack<Checkpoint>();
        private float _standing;
        private Vector2 _sample, _offset;
        private bool _startStroke;
        private Crossing? _question;
        private string _error;

        public FreeFigureEight(KnotDefinition knot, float grabScale = 1f)
        {
            _knot = knot;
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
        public bool CanUndo => _history.Count > 0;
        public bool Automatic { get; private set; }
        public bool? SelectedOver { get; private set; }
        public int Step => _crossings.Count == 4 ? 3 : Mathf.Min(_crossings.Count, 2);

        public string Message
        {
            get
            {
                if (HasError) return _error;
                if (Waiting) return "Как провести конец? Выбери «Над» или «Под», затем снова возьми конец.";
                switch (_crossings.Count)
                {
                    case 0: return Automatic
                        ? "Потяни за конец и нарисуй петлю справа. Слой выберется автоматически."
                        : "Потяни за конец и нарисуй петлю справа. На пересечении выбери слой.";
                    case 1: return "Обведи конец вокруг коренной части слева. Пересеки её.";
                    case 2: return "Введи конец в первую петлю через ближнюю ветвь.";
                    case 3: return "Выведи конец из петли через другую ветвь.";
                    default: return "Вытяни свободный конец вправо, не пересекая верёвку.";
                }
            }
        }

        public void Reset()
        {
            _points.Clear();
            _lengths.Clear();
            _history.Clear();
            _crossings.Clear();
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
            if (Waiting || Completed || Holding || Vector2.Distance(position, End) > _grab) return false;
            _offset = End - position;
            Holding = _startStroke = true;
            _error = null;
            return true;
        }

        public void Release() => Holding = false;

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

            // Пространственный шаг вместо таймера. Сглаживаем только новую точку, оставляя
            // живой кончик прямо под хватом. Проверка и отрисовка используют одну геометрию.
            while ((target - _sample).sqrMagnitude >= Spacing * Spacing)
            {
                _sample = Vector2.MoveTowards(_sample, target, Spacing);
                Vector2 last = _points[_points.Count - 1];
                var next = Vector2.Lerp(last, _sample, 0.55f);
                if (FindCrossing(last, next, out var hit))
                {
                    if (!Allowed(hit))
                    {
                        _sample = End = last;
                        Holding = false;
                        SelectedOver = null;
                        _error = WrongBranch();
                        return;
                    }

                    Append(next);
                    End = _sample = next;
                    _question = hit;
                    if (Automatic) AcceptCrossing(ExpectedOver);
                    else if (SelectedOver.HasValue) Choose(SelectedOver.Value);
                    if (Waiting)
                    {
                        Holding = false;
                        return;
                    }
                    // Продолжаем тот же длинный ход, но следующий ответ уже независим.
                    Remember();
                }
                else Append(next);

                if (_crossings.Count == 4 && next.x - _crossings[3].Position.x >= 0.8f &&
                    _lengths[_lengths.Count - 1] - _crossings[3].Later >= 1f)
                {
                    End = next;
                    Completed = true;
                    Holding = false;
                    return;
                }
            }
            End = target;
        }

        private bool ExpectedOver => _knot.crossings[_crossings.Count].isOver;

        public void SetAutomatic(bool enabled)
        {
            if (Automatic == enabled) return;
            Automatic = enabled;
            SelectedOver = null;
            if (Automatic && Waiting) AcceptCrossing(ExpectedOver);
        }

        public void Choose(bool over)
        {
            if (Automatic || Completed || _crossings.Count >= 4) return;
            if (!Waiting)
            {
                SelectedOver = SelectedOver == over ? (bool?)null : over;
                return;
            }

            SelectedOver = null;
            if (ExpectedOver != over)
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
            var hit = _question.Value;
            _crossings.Add(new Crossing(hit.Earlier, hit.Later, hit.Position, over, hit.Direction));
            _question = null;
            _error = null;
        }

        private void Remember()
        {
            _history.Push(new Checkpoint
            {
                Points = _points.Count, Answers = _crossings.Count, End = End, Sample = _sample, Question = _question
            });
        }

        public void Undo()
        {
            if (!CanUndo) return;
            // После переключения пропускаем старые паузы ручного выбора.
            Checkpoint prior;
            do { prior = _history.Pop(); }
            while (Automatic && prior.Question.HasValue && CanUndo);
            _points.RemoveRange(prior.Points, _points.Count - prior.Points);
            _lengths.RemoveRange(prior.Points, _lengths.Count - prior.Points);
            _crossings.RemoveRange(prior.Answers, _crossings.Count - prior.Answers);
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
            var paths = new Polyline[_knot.crossings.Count + 1];
            var buffer = new List<Vector2>();
            float start = layout.ToRopeDistance(0, 0f);
            for (int i = 0; i < _knot.crossings.Count; i++)
            {
                var hit = _knot.crossings[i];
                float crossing = layout.ToRopeDistance(hit.stepIndex, hit.distance);
                // Мишень чуть за ветвью, чтобы игрок прошёл её целиком.
                layout.Rope.CopyRange(start, crossing + 0.45f, buffer);
                paths[i] = new Polyline(buffer);
                start = crossing;
            }
            layout.Rope.CopyRange(start, layout.Rope.Length, buffer);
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
            hit = default;
            for (int i = 1; i < _points.Count && _lengths[i] < length - 0.25f; i++)
            {
                var a = _points[i - 1];
                var branch = _points[i] - a;
                float det = Cross(branch, motion);
                if (Mathf.Abs(det) < 1e-8f) continue;
                float t = Cross(from - a, branch) / det;
                float u = Cross(from - a, motion) / det;
                if (t <= 0f || t > 1f || t >= nearest || u < 0f || u > 1f) continue;
                nearest = t;
                float earlier = Mathf.Lerp(_lengths[i - 1], _lengths[i], u);
                hit = new Crossing(earlier, length + t * motion.magnitude, from + t * motion,
                    false, det > 0 ? 1 : -1);
            }
            return nearest < float.PositiveInfinity;
        }

        // При обходе исходной верёвки первые встречи с перехлёстами идут в порядке
        // 2, 1, 4, 3. Сравнение по длине не привязывает игрока к размерам учебного рисунка.
        private bool Allowed(Crossing hit)
        {
            foreach (var previous in _crossings)
                if (Vector2.Distance(hit.Position, previous.Position) < MinGap) return false;

            if (_crossings.Count == 0)
            {
                if (hit.Later - hit.Earlier < 3f) return false;
                float area = 0f;
                for (int i = _points.Count - 1; i > 0 && _lengths[i - 1] > hit.Earlier; i--)
                    area += Cross(_points[i - 1] - hit.Position, _points[i] - hit.Position);
                return Mathf.Abs(area) >= 1.5f;
            }

            var first = _crossings[0];
            switch (_crossings.Count)
            {
                case 1:
                    return hit.Earlier <= _standing && hit.Earlier < first.Earlier - MinGap &&
                           hit.Direction != first.Direction;
                case 2:
                    return hit.Earlier > first.Earlier + MinGap && hit.Earlier < first.Later - MinGap &&
                           hit.Direction != first.Direction;
                case 3:
                    return hit.Earlier > first.Earlier + MinGap && hit.Earlier < _crossings[2].Earlier - MinGap &&
                           hit.Direction == first.Direction;
                default: return false;
            }
        }

        private string WrongBranch()
        {
            switch (_crossings.Count)
            {
                case 0: return "Петля слишком мала. Отмени движение и сделай её шире.";
                case 1: return "Пересеки коренную часть левее первой петли. Можно отменить движение.";
                case 2: return "Войди в первую петлю через другую ветвь. Попробуй отменить движение.";
                case 3: return "Выйди через дальнюю ветвь петли. Можно отменить движение.";
                default: return "Лишнее пересечение. Отмени движение и выведи конец вправо.";
            }
        }
    }
}
