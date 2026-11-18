using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Геометрия шагов узла по данным, шаг за шагом: где ложится каждый шаг, начиная с того места, где кончик его пряди
    /// после всех предыдущих шагов. Ход по точкам — его точки, обмотка — пунктир (без пунктира кончик не сдвигается:
    /// реальный след известен только в игре), повтор пути — дорожка рядом с опорной линией, уложенной к этому шагу.
    /// </summary>
    public sealed class KnotGeometry
    {
        private readonly List<List<Vector2>> _segments = new List<List<Vector2>>();
        private readonly IReadOnlyList<Strand> _strands;
        private readonly IReadOnlyList<KnotStep> _steps;

        public KnotGeometry(KnotDefinition knot) : this(knot.strands, knot.steps)
        {
        }

        public KnotGeometry(IReadOnlyList<Strand> strands, IReadOnlyList<KnotStep> steps)
        {
            _strands = strands;
            _steps = steps;
            var state = new RopeState(strands);
            foreach (var step in steps)
            {
                Vector2 tip = state.EndOf(step.strandId);
                List<Vector2> segment;
                switch (step)
                {
                    case TraceStep trace:
                        segment = new List<Vector2>(trace.points);
                        break;
                    case WrapStep wrap when wrap.guidePoints != null && wrap.guidePoints.Count >= 2:
                        segment = new List<Vector2>(wrap.guidePoints);
                        break;
                    case FollowStep follow:
                        segment = FollowLane(follow, state);
                        break;
                    default:
                        segment = new List<Vector2> { tip };
                        break;
                }

                _segments.Add(segment);
                if (!IsTipLead(step)) state.Append(step.strandId, segment);
            }
        }

        // Ведение кончика не двигает вершину ушей: следующий шаг пряди продолжается от неё.
        private static bool IsTipLead(KnotStep step) => step is TraceStep trace && trace.leadTip;

        /// <summary>Где ложится шаг <paramref name="stepIndex"/>.</summary>
        public IReadOnlyList<Vector2> Segment(int stepIndex) => _segments[stepIndex];

        /// <summary>Как лежат пряди перед шагом <paramref name="stepIndex"/> по геометрии данных.</summary>
        public RopeState StateBefore(int stepIndex)
        {
            var state = new RopeState(_strands);
            for (int i = 0; i < stepIndex; i++)
            {
                if (!IsTipLead(_steps[i])) state.Append(_steps[i].strandId, _segments[i]);
            }
            return state;
        }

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
