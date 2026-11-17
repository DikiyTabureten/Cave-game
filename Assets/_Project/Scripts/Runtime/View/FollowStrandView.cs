using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Рисует повтор пути (шаг <see cref="FollowStep"/>): коренную часть ведомой пряди (если это не сама главная)
    /// и уложенный участок рядом с опорной линией. В перехлёстах главной пряди ведомая лежит так же, как она:
    /// там, где главная сверху, сверху и ведомая — поверх рисуется её участок, между слоями главной.
    /// </summary>
    public sealed class FollowStrandView
    {
        private readonly KnotVisualSettings _settings;
        private readonly Polyline _rope;
        private readonly float _standingLength;
        private readonly LineRenderer _outline;
        private readonly LineRenderer _standing;
        private readonly LineRenderer _follow;
        private readonly List<LineRenderer> _shadows = new List<LineRenderer>();
        private readonly List<LineRenderer> _tops = new List<LineRenderer>();
        private readonly List<float> _centers = new List<float>();
        private readonly List<float> _halfLengths = new List<float>();
        private readonly List<Vector2> _buffer = new List<Vector2>();
        private Vector3[] _positions = new Vector3[256];

        /// <param name="stepIndex">Индекс шага повтора пути: по нему цвет уложенного участка.</param>
        public FollowStrandView(Transform parent, KnotDefinition knot, int stepIndex, KnotLayout layout, KnotRopeView mainView,
            Material material, KnotVisualSettings settings)
        {
            _settings = settings;
            var step = (FollowStep)knot.steps[stepIndex];
            var strand = knot.FindStrand(step.strandId);

            // Опорная линия известна заранее: всё, что уложено к этому шагу по данным (обмотка — по пунктиру).
            var state = new KnotGeometry(knot).StateBefore(stepIndex);
            var reference = FollowGeometry.Reference(step.AlongPath(state), step.reverse, step.trimStart, step.trimEnd);
            var lane = FollowGeometry.Offset(reference, step.laneOffset * FollowGeometry.SideSign(step.side));

            // Коренную часть главной пряди уже рисует KnotRopeView, а у ведомой её рисует только первый этап.
            bool ownStanding = strand != knot.PrimaryStrand && IsFirstStepOfStrand(knot, stepIndex);
            var points = ownStanding ? new List<Vector2>(strand.startPath) : new List<Vector2> { lane[0] };
            for (int i = 1; i < lane.Count; i++) points.Add(lane[i]);
            _rope = new Polyline(points);
            _standingLength = ownStanding ? new Polyline(strand.startPath).Length : 0f;

            var root = new GameObject($"Strand{strand.id}").transform;
            root.SetParent(parent, false);

            float width = settings.ropeWidth;
            _outline = LineFactory.Create(root, "Outline", material, width * settings.outlineScale, settings.outlineColor,
                KnotSorting.OutlineOrder);
            _standing = LineFactory.Create(root, "StandingPart", material, width, settings.secondStandingColor,
                KnotSorting.RopeOrder);
            Color stepColor = settings.SegmentColor(stepIndex);
            _follow = LineFactory.Create(root, "Follow", material, width, stepColor, KnotSorting.RopeOrder);

            float workedLength = layout.Rope.Length - layout.StandingPart.Length;
            // Вдоль коренной части перехлёстов главной пряди нет.
            int crossingCount = step.alongStandingPart ? 0 : mainView.CrossingCount;
            for (int i = 0; i < crossingCount; i++)
            {
                // Повторяем слои только главной цепочки: вдоль неё и идёт опорная линия.
                if (!mainView.CrossingOnMainRope(i)) continue;
                // Где верхний участок перехлёста главной пряди лежит на опорной линии ведомой.
                float worked = mainView.CrossingUpperDistance(i) - layout.StandingPart.Length;
                if (worked < 0f) continue;
                float along = (step.reverse ? workedLength - worked : worked) - step.trimStart;
                if (along < 0f || along > reference.Length) continue;

                int order = KnotSorting.CrossingShadowOrder(i) + 1;
                _shadows.Add(KnotRopeView.CreateShadow(root, $"Crossing{i + 1}_Shadow", material, settings, order));
                _tops.Add(LineFactory.Create(root, $"Crossing{i + 1}_Top", material, width, stepColor, order + 2));
                _centers.Add(_standingLength + reference.MapDistance(along, lane));
                _halfLengths.Add(mainView.CrossingHalfLength(i));
            }
        }

        private static bool IsFirstStepOfStrand(KnotDefinition knot, int stepIndex)
        {
            for (int i = 0; i < stepIndex; i++)
            {
                if (knot.steps[i].strandId == knot.steps[stepIndex].strandId) return false;
            }
            return true;
        }

        /// <param name="laidDistance">Сколько уложено вдоль дорожки рядом с главной прядью.</param>
        public void Render(float laidDistance)
        {
            float drawn = _standingLength + laidDistance;
            SetRange(_outline, 0f, drawn);
            SetRange(_standing, 0f, _standingLength);
            SetRange(_follow, _standingLength, drawn);

            float maxShadowHalf = _settings.ropeWidth * _settings.shadowLengthInWidths * 0.5f;
            for (int i = 0; i < _centers.Count; i++)
            {
                float center = _centers[i];
                float half = _halfLengths[i];
                if (drawn < center - half)
                {
                    _tops[i].enabled = false;
                    _shadows[i].enabled = false;
                    continue;
                }

                SetRange(_tops[i], center - half, Mathf.Min(center + half, drawn));
                float shadowHalf = Mathf.Min(maxShadowHalf, half);
                SetRange(_shadows[i], center - shadowHalf, Mathf.Min(center + shadowHalf, drawn));
            }
        }

        private void SetRange(LineRenderer line, float from, float to)
        {
            if (to - from <= 0.01f)
            {
                line.enabled = false;
                return;
            }

            _rope.CopyRange(from, to, _buffer);
            LineFactory.SetPoints(line, _buffer, ref _positions);
            line.enabled = true;
        }
    }
}
