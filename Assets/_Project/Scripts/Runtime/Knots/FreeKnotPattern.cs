using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Схема свободной вязки. Читаем порядок проходов вдоль каждой линии из рецепта.
    /// На своей верёвке важен порядок, а не расстояния или размер рисунка.
    /// </summary>
    internal sealed class FreeKnotPattern
    {
        private readonly KnotDefinition _knot;
        private readonly float[] _earlier, _later;
        private readonly int[] _directions;
        private readonly bool[] _external;
        private readonly float _standing;
        private readonly Vector2 _exit;
        private readonly string[] _hints;

        public Polyline Other { get; }
        public bool IsBar => _knot.HasAnchors;
        public bool HasReturn => _knot.steps[_knot.steps.Count - 1] is FollowStep;
        public int Count => _knot.crossings.Count;
        public int LastTrace => _knot.crossings[Count - 1].stepIndex + (HasReturn ? 1 : 0);

        public FreeKnotPattern(KnotDefinition knot, KnotLayout layout)
        {
            _knot = knot;
            if (IsBar)
            {
                var bar = knot.anchors[0].shape;
                Other = new Polyline(new[] { bar.a, bar.b });
            }
            else if (knot.strands.Count > 1 && knot.strands[1].fixedOnly)
                Other = new Polyline(knot.strands[1].StandingLine());

            _standing = layout.ToRopeDistance(0, 0);
            _earlier = new float[Count];
            _later = new float[Count];
            _directions = new int[Count];
            _external = new bool[Count];
            for (int i = 0; i < Count; i++)
            {
                var c = knot.crossings[i];
                _external[i] = c.IsAnchor || knot.OtherStrandOf(c) != knot.PrimaryStrand.id;
                var other = _external[i] ? Other : layout.Rope;
                _earlier[i] = _external[i] ? other.ClosestDistance(c.position, 0, other.Length, out _)
                    : layout.ToRopeDistance(c.otherStepIndex, c.otherDistance);
                _later[i] = layout.ToRopeDistance(c.stepIndex, c.distance);
                var a = Tangent(other, _earlier[i]);
                var b = Tangent(layout.Rope, _later[i]);
                _directions[i] = a.x * b.y > a.y * b.x ? 1 : -1;
            }

            // У шкотового хвост за петлёй загибается в сторону. Достаточно выйти из петли вверх.
            var tail = Other != null && !IsBar && knot.strands[1].IsFixedBight
                ? Tangent(layout.Rope, _later[Count - 1])
                : layout.Rope.End - knot.crossings[Count - 1].position;
            _exit = Mathf.Abs(tail.x) > Mathf.Abs(tail.y)
                ? Vector2.right * Mathf.Sign(tail.x) : Vector2.up * Mathf.Sign(tail.y);
            _hints = Hints();
        }

        private static Vector2 Tangent(Polyline line, float at) =>
            line.PointAt(at + 0.06f) - line.PointAt(at - 0.06f);

        public int Step(int index) => index < Count ? _knot.crossings[index].stepIndex
            : HasReturn ? LastTrace : _knot.steps.Count - 1;

        public string Hint(int index) => _hints[index];

        public bool Finished(Vector2 point, float length, FreeKnotSession.Crossing last) =>
            Vector2.Dot(point - last.Position, _exit) >= 0.8f && length - last.Later >= 1f;

        public bool Allows(FreeKnotSession.Crossing hit, IReadOnlyList<FreeKnotSession.Crossing> accepted,
            IReadOnlyList<Vector2> points, IReadOnlyList<float> lengths)
        {
            int n = accepted.Count;
            if (n >= Count || hit.External != _external[n]) return false;

            // Зеркальный рисунок одной свободной пряди сохраняет относительные направления.
            int orientation = Other == null ? (n == 0 ? hit.Direction : accepted[0].Direction) * _directions[0] : 1;
            if (hit.Direction != _directions[n] * orientation) return false;

            if (hit.External)
            {
                // На заданной петле различаем вершину, верхнюю и нижнюю ветви.
                if (!IsBar && Mathf.Abs(hit.Earlier - _earlier[n]) > (n == 0 ? 1.5f : 2.8f)) return false;
            }
            else if (_knot.crossings[n].otherStepIndex == KnotCrossing.StandingPart && hit.Earlier > _standing)
                return false;

            for (int i = 0; i < n; i++)
            {
                var prior = accepted[i];
                if (Vector2.Distance(hit.Position, prior.Position) < 0.35f) return false;
                // Новая точка на старом участке должна попасть между теми же проходами, что в образце.
                if (hit.External == prior.External &&
                    (hit.Earlier < prior.Earlier) != (_earlier[n] < _earlier[i])) return false;
                if (!hit.External && (hit.Earlier < prior.Later) != (_earlier[n] < _later[i])) return false;
            }

            if (n != 0 || hit.External) return true;
            if (hit.Later - hit.Earlier < 3f) return false;
            float area = 0f;
            for (int i = points.Count - 1; i > 0 && lengths[i - 1] > hit.Earlier; i--)
            {
                var a = points[i - 1] - hit.Position;
                var b = points[i] - hit.Position;
                area += a.x * b.y - a.y * b.x;
            }
            return Mathf.Abs(area) >= 1.5f;
        }

        // Подсказки к каждому решению не раскрывают правильный слой.
        private string[] Hints()
        {
            if (IsBar) return new[]
            {
                "Веди конец вправо через перекладину.", "Обогни перекладину и вернись левее неё.",
                "Начни первый полуштык. Пересеки коренную часть снизу вверх.",
                "Обогни коренную часть справа и вернись вниз.", "Продень конец в первую петлю.",
                "Второй полуштык. Начни левее первого.", "Обведи коренную часть в ту же сторону.",
                "Продень конец во вторую петлю.", "Третий полуштык. Снова отступи влево.",
                "Обведи коренную часть и вернись вниз.", "Продень конец в третью петлю.",
                "Выведи хвост влево вдоль коренной части."
            };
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
