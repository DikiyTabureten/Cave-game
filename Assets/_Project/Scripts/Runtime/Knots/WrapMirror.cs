using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>Ось узла в его плоскости: прямая через точку в заданном направлении.</summary>
    public readonly struct MirrorAxis
    {
        public readonly Vector2 Point;
        public readonly Vector2 Direction;

        public MirrorAxis(Vector2 point, Vector2 direction)
        {
            Point = point;
            Direction = direction.normalized;
        }

        public Vector2 Reflect(Vector2 point) => Point + ReflectDirection(point - Point);

        public Vector2 ReflectDirection(Vector2 vector) => 2f * Vector2.Dot(vector, Direction) * Direction - vector;
    }

    /// <summary>
    /// Зеркальная обмотка: вторая половина узла (грейпвайн) — отражение первой относительно оси узла.
    /// Пунктир и точка, к которой идут витки, отражаются; направление обмотки выводится так, чтобы отражённая
    /// траектория первой половины проходила вторую: отражение меняет «слева/справа», и если отражённая линия
    /// первой обмотки идёт туда же, куда линия второй, clockwise меняется, а если навстречу — остаётся.
    /// </summary>
    public static class WrapMirror
    {
        /// <param name="strandMap">Какая прядь в какую переходит при отражении (A → B); null или нет в списке — та же.</param>
        /// <param name="state">Как лежат пряди к началу обмоток: по нему берутся обе обматываемые линии.</param>
        /// <param name="anchors">Опоры узла, если обматывают опору.</param>
        public static WrapStep Mirror(WrapStep source, MirrorAxis axis, IReadOnlyDictionary<string, string> strandMap,
            RopeState state, IReadOnlyList<AnchorDefinition> anchors = null)
        {
            var mirrored = new WrapStep
            {
                strandId = Map(strandMap, source.strandId),
                hint = source.hint,
                targetAnchorId = source.targetAnchorId,
                targetStrandId = string.IsNullOrEmpty(source.targetStrandId) ? source.targetStrandId : Map(strandMap, source.targetStrandId),
                targetStrandIds = new List<string>(),
                includeOwnStandingPart = source.includeOwnStandingPart,
                bundleGap = source.bundleGap,
                standingPartOnly = source.standingPartOnly,
                turns = source.turns,
                clockwise = source.clockwise,
                minSpacing = source.minSpacing,
                advance = source.advance,
                advancePoint = axis.Reflect(source.advancePoint),
                reach = source.reach,
                guideTolerance = source.guideTolerance,
                guidePoints = new List<Vector2>()
            };
            if (source.targetStrandIds != null)
            {
                foreach (var id in source.targetStrandIds) mirrored.targetStrandIds.Add(Map(strandMap, id));
            }
            if (source.guidePoints != null)
            {
                foreach (var point in source.guidePoints) mirrored.guidePoints.Add(axis.Reflect(point));
            }

            var from = WrapTarget.Build(source, state, anchors);
            var to = WrapTarget.Build(mirrored, state, anchors);
            if (from == null || to == null)
            {
                // Вокруг круга отражение просто меняет сторону вращения.
                mirrored.clockwise = !source.clockwise;
                return mirrored;
            }

            Vector2 reference = source.advance != WrapAdvance.Any ? source.advancePoint
                : source.guidePoints != null && source.guidePoints.Count > 0 ? source.guidePoints[0]
                : from.Line.PointAt(from.Line.Length * 0.5f);
            float s1 = from.Line.ClosestDistance(reference, 0f, from.Line.Length, out _);
            Vector2 reflectedTangent = axis.ReflectDirection(Tangent(from.Line, s1));
            Vector2 reflectedPoint = axis.Reflect(from.Line.PointAt(s1));
            float s2 = to.Line.ClosestDistance(reflectedPoint, 0f, to.Line.Length, out _);
            bool sameDirection = Vector2.Dot(reflectedTangent, Tangent(to.Line, s2)) > 0f;
            mirrored.clockwise = sameDirection ? !source.clockwise : source.clockwise;
            return mirrored;
        }

        private static string Map(IReadOnlyDictionary<string, string> map, string id) =>
            map != null && id != null && map.TryGetValue(id, out var mapped) ? mapped : id;

        private static Vector2 Tangent(Polyline line, float distance) =>
            line.PointAt(distance + 0.05f) - line.PointAt(distance - 0.05f);
    }
}
