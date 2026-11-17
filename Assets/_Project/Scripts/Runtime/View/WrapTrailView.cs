using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Рисует обмотку (шаг <see cref="WrapStep"/>): след конца — там, где его провёл игрок. Вокруг линии в каждом
    /// засчитанном пересечении поверх рисуется верхний участок: на «над» — кусок следа, на «под» — кусок линии
    /// (у пряди; опора-отрезок и так лежит выше верёвки). Слой пересечения рисуется сразу, до закрытия витка.
    /// Вокруг опоры-круга след проходит под ней; сквозь кольцо (карабин) — над одной его стороной и под другой.
    /// Вокруг неподвижной петли пересечение одно на обе ветви (горло), а на «под» поверх следа рисуются обе ветви.
    /// </summary>
    public sealed class WrapTrailView
    {
        // Слои обмотки выше перехлёстов главной пряди и пряди, идущей рядом.
        private const int FirstCrossingIndex = 100;

        private readonly KnotVisualSettings _settings;
        private readonly Material _material;
        private readonly Transform _root;
        private readonly bool _lineIsStrand;
        private readonly Color _trailColor;
        private readonly Color _lineColor;
        // Обматываемая прядь — неподвижная петля: её ветви одной ломаной; null — обычная линия.
        private readonly Polyline _bightOutline;
        private readonly float _bightHalfGap;
        private readonly LineRenderer _outline;
        private readonly LineRenderer _trail;
        private readonly List<LineRenderer> _shadows = new List<LineRenderer>();
        private readonly List<LineRenderer> _tops = new List<LineRenderer>();
        private readonly List<Vector2> _points = new List<Vector2>();
        private readonly List<Vector2> _buffer = new List<Vector2>();
        private Vector3[] _positions = new Vector3[256];

        /// <param name="stepIndex">Индекс шага обмотки: по нему цвет следа.</param>
        public WrapTrailView(Transform parent, KnotDefinition knot, int stepIndex, Material material, KnotVisualSettings settings)
        {
            _settings = settings;
            _material = material;
            var step = (WrapStep)knot.steps[stepIndex];
            _lineIsStrand = string.IsNullOrEmpty(step.targetAnchorId);
            _trailColor = settings.SegmentColor(stepIndex);
            _lineColor = settings.SegmentColor(KnotCrossing.StandingPart);
            if (_lineIsStrand)
            {
                var ids = step.TargetStrandIds();
                var target = ids.Count > 0 ? knot.FindStrand(ids[0]) : knot.FindStrand(step.strandId);
                // Вторая прядь рисуется своим цветом коренной части — как в KnotRopeView.
                if (target != null && target != knot.PrimaryStrand) _lineColor = settings.secondStandingColor;
                if (target != null && target.IsFixedBight && target.startPath != null && target.startPath.Count >= 2)
                {
                    _bightOutline = new Polyline(target.StandingLine());
                    _bightHalfGap = target.bightHalfGap;
                }
            }

            _root = new GameObject($"Wrap{stepIndex + 1}").transform;
            _root.SetParent(parent, false);

            float width = settings.ropeWidth;
            _outline = LineFactory.Create(_root, "Outline", material, width * settings.outlineScale, settings.outlineColor,
                KnotSorting.OutlineOrder);
            _trail = LineFactory.Create(_root, "Trail", material, width, _trailColor, KnotSorting.RopeOrder);
        }

        public void Hide()
        {
            _outline.enabled = false;
            _trail.enabled = false;
            for (int i = 0; i < _tops.Count; i++)
            {
                _tops[i].enabled = false;
                _shadows[i].enabled = false;
            }
        }

        /// <param name="continuation">
        /// Чем продолжить след после обмотки: уложенная часть стыка со следующим шагом или прямой отрезок до его начала;
        /// null — ничем.
        /// </param>
        public void Render(WrapChecker checker, IReadOnlyList<Vector2> continuation)
        {
            _points.Clear();
            _points.AddRange(checker.Trail);
            if (continuation != null && _points.Count > 0)
            {
                foreach (var point in continuation)
                {
                    if (Vector2.Distance(_points[_points.Count - 1], point) > 1e-4f) _points.Add(point);
                }
            }
            if (_points.Count < 2)
            {
                Hide();
                return;
            }

            var trail = new Polyline(_points);
            SetRange(_outline, trail, 0f, trail.Length);
            SetRange(_trail, trail, 0f, trail.Length);

            // Слой виден сразу после пересечения, не дожидаясь закрытия витка.
            var crossings = checker.LiveCrossings;
            float half = _settings.crossingHalfLength;
            float shadowHalf = Mathf.Min(half, _settings.ropeWidth * _settings.shadowLengthInWidths * 0.5f);
            int used = 0;

            if (checker.Ring != null)
            {
                // Сквозь кольцо: над одной его стороной — кусок следа поверх кольца, под другой — кольцо и так выше.
                foreach (var crossing in RingContour.Crossings(trail, checker.Ring))
                {
                    if (crossing.IsOver) DrawTop(used++, trail, crossing.Distance, _trailColor, half, shadowHalf);
                }
            }

            for (int i = 0; i < crossings.Count; i++)
            {
                var crossing = crossings[i];
                if (crossing.IsOver)
                {
                    float center = trail.ClosestDistance(crossing.Position, 0f, trail.Length, out _);
                    DrawTop(used++, trail, center, _trailColor, half, shadowHalf);
                }
                else if (_bightOutline != null)
                {
                    // Под горлом петли: поверх следа — обе ветви, каждая в своём месте рядом с осевой.
                    var line = checker.Line;
                    Vector2 tangent = (line.PointAt(crossing.Distance + 0.05f) - line.PointAt(crossing.Distance - 0.05f)).normalized;
                    Vector2 normal = new Vector2(-tangent.y, tangent.x) * _bightHalfGap;
                    foreach (var point in new[] { crossing.Position + normal, crossing.Position - normal })
                    {
                        float center = _bightOutline.ClosestDistance(point, 0f, _bightOutline.Length, out _);
                        DrawTop(used++, _bightOutline, center, _lineColor, half, shadowHalf);
                    }
                }
                else if (checker.Target != null && checker.Target.Members.Count > 1)
                {
                    // Под пучком: поверх следа — каждая его линия, что лежит у этого места.
                    var target = checker.Target;
                    foreach (var member in target.Members)
                    {
                        float center = member.ClosestDistance(crossing.Position, 0f, member.Length, out float gap);
                        if (gap <= 2f * target.HalfWidth + 0.05f) DrawTop(used++, member, center, _lineColor, half, shadowHalf);
                    }
                }
                else if (_lineIsStrand)
                {
                    DrawTop(used++, checker.Line, crossing.Distance, _lineColor, half, shadowHalf);
                }
            }

            for (int i = used; i < _tops.Count; i++)
            {
                _tops[i].enabled = false;
                _shadows[i].enabled = false;
            }
        }

        private void DrawTop(int index, Polyline upper, float center, Color color, float half, float shadowHalf)
        {
            EnsureCrossing(index);
            _tops[index].startColor = _tops[index].endColor = color;
            SetRange(_tops[index], upper, center - half, center + half);
            SetRange(_shadows[index], upper, center - shadowHalf, center + shadowHalf);
        }

        private void EnsureCrossing(int index)
        {
            while (_tops.Count <= index)
            {
                int order = KnotSorting.CrossingShadowOrder(FirstCrossingIndex + _tops.Count);
                _shadows.Add(KnotRopeView.CreateShadow(_root, $"Crossing{_tops.Count + 1}_Shadow", _material, _settings, order));
                _tops.Add(LineFactory.Create(_root, $"Crossing{_tops.Count + 1}_Top", _material, _settings.ropeWidth,
                    _trailColor, KnotSorting.CrossingTopOrder(FirstCrossingIndex + _tops.Count)));
            }
        }

        private void SetRange(LineRenderer line, Polyline source, float from, float to)
        {
            from = Mathf.Max(0f, from);
            to = Mathf.Min(source.Length, to);
            if (to - from <= 0.01f)
            {
                line.enabled = false;
                return;
            }

            source.CopyRange(from, to, _buffer);
            LineFactory.SetPoints(line, _buffer, ref _positions);
            line.enabled = true;
        }
    }
}
