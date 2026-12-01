using System.Collections.Generic;
using UnityEngine;

namespace CaveGame.Cards
{
    /// <summary>
    /// Итоговая геометрия узла для картинки карточки: все пряди после всех шагов и опоры — без прохождения узла.
    /// По ней строится рамка кадра. Чистый C#: проверяется в EditMode.
    /// </summary>
    public sealed class KnotCardShape
    {
        /// <summary>Отступ вокруг узла — доля стороны кадра с каждой стороны.</summary>
        public const float DefaultPadding = 0.08f;

        /// <summary>Осевая линия верёвки и как далеко от неё доходит нарисованная верёвка.</summary>
        public readonly struct Line
        {
            public readonly IReadOnlyList<Vector2> Points;
            public readonly float Extent;

            public Line(IReadOnlyList<Vector2> points, float extent)
            {
                Points = points;
                Extent = extent;
            }
        }

        private readonly List<Line> _lines = new List<Line>();

        public IReadOnlyList<Line> Lines => _lines;

        /// <summary>Рамка всего нарисованного: линии с толщиной, обводкой и тенью, опоры с обводкой.</summary>
        public Vector2 Min { get; private set; }
        public Vector2 Max { get; private set; }

        private KnotCardShape()
        {
        }

        public static KnotCardShape Build(KnotDefinition knot, KnotVisualSettings settings)
        {
            var shape = new KnotCardShape();
            // Самое широкое, что рисуется на верёвке: обводка или тень перехлёста.
            float ropeHalf = settings.ropeWidth * Mathf.Max(settings.outlineScale, settings.shadowScale) * 0.5f;

            // Цепочки раскладки: коренные части и все ходы по точкам каждой пряди, как в конце вязки.
            foreach (var chain in new KnotLayout(knot).Chains)
            {
                var strand = knot.FindStrand(chain.StrandId);
                var points = new List<Vector2>(chain.Rope.Count);
                for (int i = 0; i < chain.Rope.Count; i++) points.Add(chain.Rope[i]);
                shape._lines.Add(new Line(points, ropeHalf + DoubleLineOffset(knot, strand)));
            }

            // Исходные положения прядей: у пряди без шагов это и есть её итоговое положение.
            foreach (var strand in knot.strands)
            {
                if (strand.startPath != null && strand.startPath.Count >= 2)
                {
                    shape._lines.Add(new Line(strand.startPath, ropeHalf + DoubleLineOffset(knot, strand)));
                }
            }

            // Повтор пути: дорожка рядом с опорной линией.
            var geometry = new KnotGeometry(knot);
            for (int i = 0; i < knot.steps.Count; i++)
            {
                if (!(knot.steps[i] is FollowStep follow)) continue;
                var lane = KnotGeometry.FollowLane(follow, geometry.StateBefore(i));
                if (lane.Count >= 2) shape._lines.Add(new Line(lane, ropeHalf));
            }

            bool any = false;
            Vector2 min = Vector2.zero;
            Vector2 max = Vector2.zero;
            void Include(Vector2 lo, Vector2 hi)
            {
                min = any ? Vector2.Min(min, lo) : lo;
                max = any ? Vector2.Max(max, hi) : hi;
                any = true;
            }

            foreach (var line in shape._lines)
            {
                var extent = Vector2.one * line.Extent;
                foreach (var p in line.Points) Include(p - extent, p + extent);
            }

            foreach (var anchor in knot.anchors)
            {
                AnchorBounds(anchor.shape, out Vector2 lo, out Vector2 hi);
                Include(lo, hi);
            }

            shape.Min = min;
            shape.Max = max;
            return shape;
        }

        /// <summary>
        /// Квадратный кадр: узел по центру, по длинной стороне отступ <paramref name="padding"/> стороны кадра с каждой стороны.
        /// </summary>
        public Rect Frame(float padding)
        {
            padding = Mathf.Clamp(padding, 0f, 0.45f);
            Vector2 size = Max - Min;
            float side = Mathf.Max(size.x, size.y, 0.01f) / (1f - 2f * padding);
            Vector2 center = (Min + Max) * 0.5f;
            return new Rect(center - Vector2.one * (side * 0.5f), Vector2.one * side);
        }

        /// <summary>
        /// Кадр с пропорциями <paramref name="aspect"/> (ширина / высота): узел с запасом <paramref name="margin"/>
        /// (мировые единицы, например под тень-штриховку) по центру и вписан вплотную — по ограничивающей стороне
        /// остаётся только отступ <paramref name="padding"/> стороны кадра с каждой стороны.
        /// </summary>
        public Rect Frame(float padding, float aspect, float margin)
        {
            padding = Mathf.Clamp(padding, 0f, 0.45f);
            aspect = Mathf.Max(aspect, 0.01f);
            Vector2 size = Max - Min + Vector2.one * (2f * Mathf.Max(0f, margin));
            float inner = 1f - 2f * padding;
            float height = Mathf.Max(size.y / inner, size.x / inner / aspect, 0.01f);
            var frameSize = new Vector2(height * aspect, height);
            Vector2 center = (Min + Max) * 0.5f;
            return new Rect(center - frameSize * 0.5f, frameSize);
        }

        /// <summary>Насколько двойная линия (петля, уши) отходит от осевой.</summary>
        private static float DoubleLineOffset(KnotDefinition knot, Strand strand)
        {
            if (strand == null) return 0f;
            float offset = strand.isBight ? strand.bightHalfGap : 0f;
            if (LeadForms.Changes(strand.id, knot.steps))
            {
                // Уши: осевая каждого уха сдвинута от пути, ветви уха — ещё на полуширину изгиба.
                float ears = 0f;
                for (int i = 0; i < knot.steps.Count; i++)
                {
                    if (knot.steps[i].strandId != strand.id) continue;
                    ears = Mathf.Max(ears, LeadForms.EarOffsetAt(knot.strands, knot.steps, i));
                }
                offset = Mathf.Max(offset, strand.bightHalfGap) + ears;
            }
            return offset;
        }

        /// <summary>Рамка опоры так, как её рисует <see cref="KnotAnchorView"/>: с телом кольца и обводкой.</summary>
        private static void AnchorBounds(AnchorShape shape, out Vector2 min, out Vector2 max)
        {
            if (shape.kind == AnchorShapeKind.Circle)
            {
                float width = shape.radius * RingContour.BodyWidthFraction;
                float reach = RingContour.ContourRadius(shape) + width * 0.5f + KnotAnchorView.OutlineExtra;
                reach = Mathf.Max(reach, shape.radius);
                min = shape.center - Vector2.one * reach;
                max = shape.center + Vector2.one * reach;
                return;
            }

            shape.GetBounds(out min, out max);
            var extra = Vector2.one * (KnotAnchorView.OutlineExtra * 2f);
            min -= extra;
            max += extra;
        }
    }
}
