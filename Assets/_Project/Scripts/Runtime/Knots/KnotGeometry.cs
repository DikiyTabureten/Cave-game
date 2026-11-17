using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Геометрия шагов узла по данным: где ложится каждый шаг. Ход по точкам — его точки, обмотка — пунктир,
    /// повтор пути — дорожка рядом с опорной линией.
    /// </summary>
    public sealed class KnotGeometry
    {
        private readonly List<List<Vector2>> _segments = new List<List<Vector2>>();

        public KnotGeometry(KnotDefinition knot)
        {
            var state = new RopeState(knot.strands);
            foreach (var trace in knot.TraceSteps) state.Append(trace.strandId, trace.points);

            foreach (var step in knot.steps)
            {
                switch (step)
                {
                    case TraceStep trace:
                        _segments.Add(new List<Vector2>(trace.points));
                        break;
                    case WrapStep wrap:
                        _segments.Add(new List<Vector2>(wrap.guidePoints ?? new List<Vector2>()));
                        break;
                    case FollowStep follow:
                        _segments.Add(FollowLane(follow, state));
                        break;
                    default:
                        _segments.Add(new List<Vector2>());
                        break;
                }
            }
        }

        /// <summary>Где ложится шаг <paramref name="stepIndex"/>; пусто — у шага нет своей линии.</summary>
        public IReadOnlyList<Vector2> Segment(int stepIndex) => _segments[stepIndex];

        /// <summary>Дорожка повтора пути: опорная линия, сдвинутая вбок на laneOffset.</summary>
        public static List<Vector2> FollowLane(FollowStep step, RopeState state)
        {
            var reference = FollowGeometry.Reference(step.AlongPath(state), step.reverse, step.trimStart, step.trimEnd);
            var lane = FollowGeometry.Offset(reference, step.laneOffset * FollowGeometry.SideSign(step.side));
            var points = new List<Vector2>(lane.Count);
            for (int i = 0; i < lane.Count; i++) points.Add(lane[i]);
            return points;
        }
    }
}
