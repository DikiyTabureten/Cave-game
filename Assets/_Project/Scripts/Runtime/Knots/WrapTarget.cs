using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Линия, вокруг которой обматывают: опора-отрезок или прядь. Снимается в момент начала обмотки —
    /// как пряди лежат тогда (<see cref="RopeState"/>), и дальше не меняется.
    /// </summary>
    public sealed class WrapTarget
    {
        public WrapTarget(Polyline line, float halfWidth, IReadOnlyList<Polyline> members)
        {
            Line = line;
            HalfWidth = halfWidth;
            Members = members;
        }

        /// <summary>Осевая линия: по ней считаются пересечения и шаг витков.</summary>
        public Polyline Line { get; }

        /// <summary>Полуширина того, что обматывают, от осевой; 0 — одна линия.</summary>
        public float HalfWidth { get; }

        /// <summary>Линии, из которых состоит обматываемое (одна — у опоры и одной пряди).</summary>
        public IReadOnlyList<Polyline> Members { get; }

        /// <summary>Что обматывает шаг; null — опора-круг (там обмотка считается по углу, а не по линии).</summary>
        public static WrapTarget Build(WrapStep step, RopeState state, IReadOnlyList<AnchorDefinition> anchors)
        {
            if (!string.IsNullOrEmpty(step.targetAnchorId))
            {
                AnchorDefinition anchor = null;
                foreach (var candidate in anchors ?? Array.Empty<AnchorDefinition>())
                {
                    if (candidate.id == step.targetAnchorId) anchor = candidate;
                }
                if (anchor == null) throw new InvalidOperationException($"Опора «{step.targetAnchorId}» не найдена среди опор узла.");
                if (anchor.shape.kind == AnchorShapeKind.Circle) return null;
                return Single(new Polyline(new[] { anchor.shape.a, anchor.shape.b }));
            }

            var members = new List<Polyline>();
            foreach (var id in step.TargetStrandIds())
            {
                members.Add(new Polyline(StrandLine(state, id, step.standingPartOnly)));
            }
            if (step.includeOwnStandingPart) members.Add(new Polyline(state.StartPath(step.strandId)));

            if (members.Count == 0) throw new InvalidOperationException("У обмотки не задано, вокруг чего обматывать.");
            return members.Count == 1 ? Single(members[0]) : Bundle(members, step.bundleGap);
        }

        private static WrapTarget Single(Polyline line) => new WrapTarget(line, 0f, new[] { line });

        // Шаг, с которым берутся точки осевой пучка.
        private const float BundleSampling = 0.1f;

        /// <summary>
        /// Пучок: осевая идёт вдоль первой линии; там, где рядом с ней (ближе <paramref name="gap"/>, сбоку, а не
        /// впереди по ходу) лежат другие, осевая — их середина. Полуширина — насколько линии отходят от осевой.
        /// </summary>
        private static WrapTarget Bundle(List<Polyline> members, float gap)
        {
            var primary = members[0];
            int count = Mathf.Max(1, Mathf.CeilToInt(primary.Length / BundleSampling));
            var centers = new List<Vector2>(count + 1);
            var near = new List<Vector2>();
            float halfWidth = 0f;
            for (int i = 0; i <= count; i++)
            {
                float distance = primary.Length * i / count;
                Vector2 p = primary.PointAt(distance);
                Vector2 tangent = (primary.PointAt(distance + 0.05f) - primary.PointAt(distance - 0.05f)).normalized;
                near.Clear();
                near.Add(p);
                for (int m = 1; m < members.Count; m++)
                {
                    var member = members[m];
                    Vector2 q = member.PointAt(member.ClosestDistance(p, 0f, member.Length, out float g));
                    // Сбоку от первой линии, а не продолжение впереди неё: иначе это не «лежат рядом».
                    if (g <= gap && Mathf.Abs(Vector2.Dot(q - p, tangent)) <= 0.5f * g + 1e-4f) near.Add(q);
                }

                Vector2 center = Vector2.zero;
                foreach (var point in near) center += point;
                center /= near.Count;
                foreach (var point in near) halfWidth = Mathf.Max(halfWidth, Vector2.Distance(point, center));
                centers.Add(center);
            }
            return new WrapTarget(new Polyline(centers), halfWidth, members);
        }

        /// <summary>
        /// Линия пряди: коренная часть и, если нужно, уложенное шагами. У неподвижной петли это осевая: обе ветви
        /// обматываются разом, как одна толстая линия (горло петли), — один оборот даёт один виток, а не два.
        /// </summary>
        private static List<Vector2> StrandLine(RopeState state, string strandId, bool standingPartOnly)
        {
            var points = new List<Vector2>(state.StartPath(strandId));
            if (standingPartOnly) return points;

            var worked = state.Worked(strandId);
            // Первая точка уложенного совпадает с концом исходного положения.
            for (int i = 1; i < worked.Count; i++) points.Add(worked[i]);
            return points;
        }
    }

    /// <summary>
    /// Пройденная обмотка вокруг линии: что обмотали, где прошёл конец и слои витков. Записывается в
    /// <see cref="RopeState"/> сразу после обмотки — по ней следующий шаг проверяет проход под витками.
    /// </summary>
    public sealed class WrapRecord
    {
        public WrapRecord(WrapTarget target, IReadOnlyList<Vector2> trail, IReadOnlyList<WrapCrossing> crossings)
        {
            Target = target;
            Trail = new Polyline(trail);
            Crossings = new List<WrapCrossing>(crossings);
        }

        public WrapTarget Target { get; }

        public Polyline Line => Target.Line;

        /// <summary>Где прошёл конец во время обмотки.</summary>
        public Polyline Trail { get; }

        /// <summary>Пересечения линии по порядку, парами витков: первое и второе в разных слоях.</summary>
        public IReadOnlyList<WrapCrossing> Crossings { get; }

        public int Turns => Crossings.Count / 2;

        public static WrapRecord From(WrapChecker checker)
        {
            if (checker.Target == null) throw new InvalidOperationException("Обмотка вокруг круга: витков-линий у неё нет.");
            return new WrapRecord(checker.Target, checker.Trail, checker.Crossings);
        }
    }
}
