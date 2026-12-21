using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Схема свободной вязки. Читаем порядок проходов вдоль каждой линии из рецепта.
    /// Порядок ветвей проверяем отдельно от мягких допусков формы.
    /// </summary>
    internal sealed class FreeKnotPattern
    {
        private readonly KnotDefinition _knot;
        private readonly float[] _earlier, _later;
        private readonly int[] _directions;
        private readonly bool[] _external;
        private readonly Vector2 _exit;
        private readonly string[] _hints;

        public Polyline Other { get; }
        public bool IsAnchor => _knot.HasAnchors;
        private bool IsRing => IsAnchor && RingContour.IsRing(_knot.anchors[0]);
        public Strand Second { get; }
        public int Split { get; }
        public Polyline FirstPath { get; }
        public Polyline SecondPath { get; }
        public float SecondStart { get; }
        private readonly float _firstStart;
        private readonly float _tailLength;
        private readonly float _tailReach;
        public Vector2 TailExtension { get; }
        // Оставляем запас на сглаживание конца и дискретный шаг указателя.
        private const float AutoReach = .85f;
        public bool HasReturn => _knot.steps[_knot.steps.Count - 1] is FollowStep;
        public int Count => _knot.crossings.Count;
        public int LastTrace => _knot.crossings[Count - 1].stepIndex + (HasReturn ? 1 : 0);

        public FreeKnotPattern(KnotDefinition knot, KnotLayout layout)
        {
            _knot = knot;
            FirstPath = layout.Rope;
            Split = _knot.crossings.FindIndex(c => knot.MovingStrandOf(c) != knot.PrimaryStrand.id);
            if (Split >= 0)
            {
                Second = knot.FindStrand(knot.MovingStrandOf(knot.crossings[Split]));
                int firstStep = knot.steps.FindIndex(step => step.strandId == Second.id);
                layout.TryLocate(Second.id, firstStep, 0, out int chain, out float start);
                SecondPath = layout.Chains[chain].Rope;
                SecondStart = start;
            }
            if (IsAnchor)
            {
                var bar = knot.anchors[0].shape;
                Other = IsRing ? RingContour.Contour(knot.anchors[0].shape) : new Polyline(new[] { bar.a, bar.b });
            }
            else if (knot.strands.Count > 1 && !HasReturn)
                Other = new Polyline(knot.strands[1].StandingLine());

            _firstStart = layout.ToRopeDistance(0, 0);
            _earlier = new float[Count];
            _later = new float[Count];
            _directions = new int[Count];
            _external = new bool[Count];
            for (int i = 0; i < Count; i++)
            {
                var c = knot.crossings[i];
                string moving = knot.MovingStrandOf(c);
                string source = knot.OtherStrandOf(c);
                _external[i] = c.IsAnchor || source != moving;
                layout.TryLocate(moving, c.stepIndex, c.distance, out int chain, out _later[i]);
                Polyline other;
                if (c.IsAnchor)
                {
                    other = Other;
                    _earlier[i] = other.ClosestDistance(c.position, 0, other.Length, out _);
                }
                else
                {
                    layout.TryLocate(source, c.otherStepIndex, c.otherDistance, out int earlierChain, out _earlier[i]);
                    other = layout.Chains[earlierChain].Rope;
                }
                var a = Tangent(other, _earlier[i]);
                var b = Tangent(layout.Chains[chain].Rope, _later[i]);
                _directions[i] = a.x * b.y > a.y * b.x ? 1 : -1;
            }

            // У шкотового хвост за петлёй загибается в сторону. Достаточно выйти из петли вверх.
            var finalPath = SecondPath ?? FirstPath;
            float remaining = finalPath.Length - _later[Count - 1];
            var displacement = finalPath.End - knot.crossings[Count - 1].position;
            _tailLength = Second != null && Second.IsMiddleBight ? remaining * 0.9f : Mathf.Min(1f, remaining * 0.8f);
            var tail = Other != null && !IsAnchor && knot.strands[1].IsFixedBight
                ? Tangent(layout.Rope, _later[Count - 1])
                : finalPath.End - knot.crossings[Count - 1].position;
            _exit = Mathf.Abs(tail.x) > Mathf.Abs(tail.y)
                ? Vector2.right * Mathf.Sign(tail.x) : Vector2.up * Mathf.Sign(tail.y);
            // У коротких учебных схем продлеваем только свободный выход.
            // Внутри «ушей» оставляем просвет до коренной части.
            if (displacement.magnitude < 1.2f)
                TailExtension = _exit * (_knot.PrimaryStrand.IsMovingBight ? .4f : 1.2f);
            _tailReach = (displacement + TailExtension).magnitude;
            _hints = Hints();
        }

        private static Vector2 Tangent(Polyline line, float at) =>
            line.PointAt(at + 0.06f) - line.PointAt(at - 0.06f);

        public int Step(int index) => index < Count ? _knot.crossings[index].stepIndex
            : HasReturn ? LastTrace : _knot.steps.Count - 1;

        public float Earlier(int index) => _earlier[index];
        public float Later(int index) => _later[index];
        public bool External(int index) => _external[index];
        public float FirstStart => _firstStart;

        public string Hint(int index, bool mirrored = false)
        {
            if (mirrored && _knot.PrimaryStrand.IsMovingBight && Count == 7)
            {
                if (index == 3) return "Проведи изгиб вверх.";
                if (index == 4) return "Сформируй уши и верни изгиб вниз.";
                if (index == 7) return "Потяни кончик вверх.";
            }
            return _hints[index];
        }

        public bool ReadyToSwitch(Vector2 point, FreeKnotSession.Crossing last, bool released)
        {
            // Середину соединяем с неподвижной ветвью. У двух свободных концов достаточно
            // вытянуть первый хвост по направлению выхода из витков.
            if (Second.IsMiddleBight) return Vector2.Distance(point, FirstPath.End) < 0.26f;
            var tail = FirstPath.End - _knot.crossings[Split - 1].position;
            float reach = released ? 1.2f : Mathf.Max(1.2f, AutoReach * tail.magnitude);
            return Vector2.Dot(point - last.Position, tail.normalized) >= reach;
        }

        public bool Mirrored(IReadOnlyList<FreeKnotSession.Crossing> accepted) =>
            Other == null && accepted.Count > 0 && accepted[0].Direction != _directions[0];

        public Vector2 Exit(bool mirrored) => mirrored ? new Vector2(_exit.x, -_exit.y) : _exit;

        public bool TailReady(Vector2 point, float length, IReadOnlyList<FreeKnotSession.Crossing> crossings, bool released)
        {
            var last = crossings[Count - 1];
            float scale = 1f;
            // У свободного изгиба с вертикальным выходом высота рисунка определяет длину протяжки.
            if (Other == null && _exit.y != 0 && _knot.PrimaryStrand.IsMovingBight)
            {
                float origin = FirstPath.Start.y;
                float reference = 0f, drawn = 0f;
                for (int i = 0; i < Count; i++)
                {
                    reference = Mathf.Max(reference, Mathf.Abs(_knot.crossings[i].position.y - origin));
                    drawn = Mathf.Max(drawn, Mathf.Abs(crossings[i].Position.y - origin));
                }
                if (reference > .01f) scale = Mathf.Clamp(drawn / reference, .6f, 1f);
            }
            float required = _tailLength * scale;
            // При удержании ориентируемся на размах хвоста, чтобы зигзаги на месте
            // не завершали узел. При отпускании достаточно прежнего минимума.
            if (!released && Vector2.Distance(point, last.Position) < AutoReach * _tailReach * scale)
                return false;
            return Vector2.Dot(point - last.Position, Exit(Mirrored(crossings))) >= .8f * required &&
                   length - last.Later >= required;
        }

        public bool Allows(FreeKnotSession.Crossing hit, IReadOnlyList<FreeKnotSession.Crossing> accepted)
        {
            int n = accepted.Count;
            bool second = Split >= 0 && n >= Split;
            if (n >= Count || hit.External != _external[n]) return false;

            // Зеркальный рисунок одной свободной пряди сохраняет относительные направления.
            int orientation = Other == null ? (n == 0 ? hit.Direction : accepted[0].Direction) * _directions[0] : 1;
            if (hit.Direction != _directions[n] * orientation) return false;

            if (hit.External)
            {
                // На заданной петле различаем вершину, верхнюю и нижнюю ветви.
                if (!IsAnchor && Mathf.Abs(hit.Earlier - _earlier[n]) > (n == 0 ? 1.5f : 2.8f)) return false;
            }
            else if (_knot.crossings[n].otherStepIndex == KnotCrossing.StandingPart && hit.Earlier > (second ? SecondStart : _firstStart))
                return false;

            for (int i = second ? Split : 0; i < n; i++)
            {
                var prior = accepted[i];
                float separation = Vector2.Distance(_knot.crossings[n].position, _knot.crossings[i].position);
                if (Vector2.Distance(hit.Position, prior.Position) < Mathf.Min(0.35f, separation * 0.5f)) return false;
                // Новая точка на старом участке должна попасть между теми же проходами, что в образце.
                if (!(IsRing && hit.External) && hit.External == prior.External &&
                    (hit.Earlier < prior.Earlier) != (_earlier[n] < _earlier[i])) return false;
                if (!hit.External && (hit.Earlier < prior.Later) != (_earlier[n] < _later[i])) return false;
            }

            return true;
        }

        // Подсказки к каждому решению не раскрывают правильный слой.
        private string[] Hints()
        {
            if (Second != null || _knot.useTraceHints)
            {
                var hints = new string[Count + 1];
                for (int i = 0; i <= Count; i++) hints[i] = _knot.steps[Step(i)].hint;
                return hints;
            }
            if (IsRing) return new[]
            {
                "Сделай петлю справа.", "Обведи коренную часть слева.", "Войди в первую петлю.",
                "Выйди из петли.", "Доведи конец до карабина и войди в кольцо.", "Выйди через другой край кольца.",
                "Обогни карабин снизу и повтори изгиб рядом с первой ветвью.", "Вернись через петлю.",
                "Обведи коренную часть.", "Поднимись вдоль первого витка.",
                "Пересеки обе соседние ветви.", "Продолжай вверх через вторую ветвь.",
                "Обогни петлю снаружи и спускайся.", "Пересеки соседнюю ветвь.",
                "Поверни влево вдоль коренной части.", "Пройди вторую ветвь.",
                "Пересеки первую ветвь левого витка.", "Пересеки вторую ветвь.", "Вытяни конец влево."
            };
            if (IsAnchor && Count == 7) return new[]
            {
                "Веди конец вправо через опору.", "Вернись через опору ниже первого прохода.",
                "Пересеки коренную часть.", "Начни второй оборот выше первого.",
                "Обогни опору и вернись влево.", "Продень конец в последний виток.",
                "Пройди через диагональную ветвь.", "Выведи хвост влево."
            };
            if (IsAnchor) return new[]
            {
                "Веди конец вправо через перекладину.", "Обогни перекладину и вернись левее неё.",
                "Начни первый полуштык. Пересеки коренную часть снизу вверх.",
                "Обогни коренную часть справа и вернись вниз.", "Продень конец в первую петлю.",
                "Второй полуштык. Начни левее первого.", "Обведи коренную часть в ту же сторону.",
                "Продень конец во вторую петлю.", "Третий полуштык. Снова отступи влево.",
                "Обведи коренную часть и вернись вниз.", "Продень конец в третью петлю.",
                "Выведи хвост влево вдоль коренной части."
            };
            if (Other != null && Count == 11) return new[]
            {
                "Заведи конец справа в неподвижную петлю.", "Выйди через верхнюю ветвь.",
                "Обведи верхнюю ветвь левее первого прохода.", "Выйди через нижнюю ветвь.",
                "Начни второй оборот правее первого.", "Продолжай вверх через верхнюю ветвь.",
                "Поверни вправо и вернись через верхнюю ветвь.", "Продолжай вниз через нижнюю ветвь.",
                "Вернись вправо и войди через нижнюю ветвь.", "Пересеки свою начальную ветвь.",
                "Выйди через верхнюю ветвь.", "Протяни хвост вверх."
            };
            if (Other != null && Count == 8) return new[]
            {
                "Войди в изгиб слева.", "Выйди через верхнюю ветвь.", "Обогни её справа.",
                "Продолжай через нижнюю ветвь.", "Вернись влево и пересеки нижнюю ветвь.",
                "Выйди через изгиб слева.", "Развернись и вернись вдоль своего следа.",
                "Выйди через нижнюю ветвь.", "Выведи хвост вправо."
            };
            if (_knot.PrimaryStrand.IsMovingBight)
            {
                if (Count == 7) return new[]
                {
                    "Сделай петлю сложенной верёвкой.", "Обведи коренную часть слева.",
                    "Войди в петлю.", "Проведи изгиб вниз.", "Сформируй уши и верни изгиб вверх.",
                    "Выйди из петли слева.", "Накинь кончик на уши.", "Потяни кончик вниз."
                };
                if (Count == 5) return new[]
                {
                    "Сделай петлю сложенной верёвкой.", "Обведи коренную часть слева.",
                    "Сделай ещё один оборот левее первого.", "Верни изгиб в петлю снизу.",
                    "Выйди через верхнюю ветвь.", "Вытяни петлю вправо."
                };
                return new[] { "Сделай петлю сложенной верёвкой.", "Обведи коренную часть слева.",
                    "Введи изгиб в петлю.", "Выйди через другую ветвь.", "Вытяни петлю вправо." };
            }
            if (Other != null && _knot.strands[1].IsFixedBight) return new[]
            {
                "Веди конец справа в окно неподвижной петли.", "Выйди из петли через верхнюю ветвь.",
                "Левее первого прохода обведи верхнюю ветвь.", "Продолжай вниз через нижнюю ветвь.",
                "Вернись вправо и войди через нижнюю ветвь.", "Пересеки свою ветвь, идущую к вершине петли.",
                "Выведи конец через верхнюю ветвь.", "Протяни хвост вверх."
            };
            if (Other != null) return new[]
            {
                "Проведи конец слева через изгиб второй верёвки.", "Выйди через верхнюю ветвь.",
                "Сделай изгиб справа и вернись через верхнюю ветвь.", "Продолжай вниз через нижнюю ветвь.",
                "Поверни влево и снова пересеки нижнюю ветвь.", "Выйди через изгиб второй верёвки.",
                "Выведи конец влево рядом с коренной частью."
            };
            if (Count == 7) return new[]
            {
                "Сделай малую петлю над коренной частью.", "Сделай большую петлю справа и войди в малую.",
                "Выйди из малой петли слева.", "Обведи коренную часть сзади.",
                "На обратном пути пересеки ветвь большой петли.", "Войди обратно в малую петлю.",
                "Выйди из неё вправо рядом с первым проходом.", "Протяни хвост вправо внутри большой петли."
            };
            return new[]
            {
                "Потяни за конец и нарисуй петлю справа.", "Обведи конец вокруг коренной части слева. Пересеки её.",
                "Введи конец в первую петлю через ближнюю ветвь.", "Выведи конец из петли через другую ветвь.",
                HasReturn ? "Вытяни конец вправо. Затем возьми вторую верёвку." : "Вытяни свободный конец вправо."
            };
        }
    }
}
