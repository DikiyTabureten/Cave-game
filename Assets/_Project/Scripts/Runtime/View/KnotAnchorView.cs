using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Опоры-заглушки: отрезок — толстая линия с тёмной обводкой, круг — кольцо с обводкой.
    /// Лежат над основной верёвкой, но под верхними участками там, где верёвка проходит над ними.
    /// </summary>
    public sealed class KnotAnchorView
    {
        /// <summary>Насколько обводка опоры выходит за её края.</summary>
        public const float OutlineExtra = 0.08f;
        // Число отрезков окружности. Толщина кольца — как у контура продевания (RingContour).
        private const int CircleSegments = 40;

        public KnotAnchorView(Transform parent, IReadOnlyList<AnchorDefinition> anchors, Material material,
            KnotVisualSettings settings)
        {
            var root = new GameObject("Anchors").transform;
            root.SetParent(parent, false);

            foreach (var anchor in anchors)
            {
                var anchorRoot = new GameObject(anchor.id).transform;
                anchorRoot.SetParent(root, false);
                int order = KnotSorting.AnchorOrder(anchor);
                int outlineOrder = KnotSorting.AnchorOutlineOrder(anchor);

                if (anchor.shape.kind == AnchorShapeKind.Segment)
                {
                    Vector2 start = anchor.shape.a;
                    Vector2 end = anchor.shape.b;
                    // Обводка чуть длиннее перекладины, чтобы торцы тоже были очерчены.
                    Vector2 extra = (end - start).normalized * OutlineExtra;
                    float thickness = anchor.shape.thickness;

                    CreateLine(anchorRoot, "Outline", material, thickness + OutlineExtra * 2f, settings.supportOutlineColor,
                        outlineOrder, new List<Vector2> { start - extra, end + extra }, false);
                    CreateLine(anchorRoot, "Bar", material, thickness, settings.supportColor, order,
                        new List<Vector2> { start, end }, false);
                }
                else
                {
                    float width = anchor.shape.radius * RingContour.BodyWidthFraction;
                    var circle = Circle(anchor.shape.center, RingContour.ContourRadius(anchor.shape));
                    CreateLine(anchorRoot, "Outline", material, width + OutlineExtra * 2f, settings.supportOutlineColor,
                        outlineOrder, circle, true);
                    CreateLine(anchorRoot, "Ring", material, width, settings.supportColor, order, circle, true);
                }
            }
        }

        private static List<Vector2> Circle(Vector2 center, float radius)
        {
            var points = new List<Vector2>(CircleSegments);
            for (int i = 0; i < CircleSegments; i++)
            {
                float angle = i * Mathf.PI * 2f / CircleSegments;
                points.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
            return points;
        }

        private static void CreateLine(Transform root, string name, Material material, float width, Color color, int order,
            List<Vector2> points, bool loop)
        {
            var line = LineFactory.Create(root, name, material, width, color, order);
            line.numCapVertices = 0;
            line.loop = loop;
            var buffer = new Vector3[points.Count];
            LineFactory.SetPoints(line, points, ref buffer);
        }
    }
}
