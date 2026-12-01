using System.Collections.Generic;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Стиль «тушь + заливка» для картинки карточки. Берёт узел, уже нарисованный видами игры
    /// (<see cref="KnotCardScene"/>), и заменяет каждую линию верёвки четырьмя слоями <see cref="KnotInkStyle"/>
    /// по тому же пути. Порядок «над/под» берётся из sortingOrder игры: слой сортировки игры раскрывается
    /// в четыре подряд (<see cref="KnotInkStyle.SortingOrder"/>). Игровая обводка скрывается — её заменяет контур тушью.
    /// Опоры: тот же вид, плюс контур тушью и тень-штриховка. Игровые view-классы не меняются.
    /// </summary>
    public static class KnotInkStylizer
    {
        public readonly struct Styled
        {
            public readonly LineRenderer Source;
            public readonly LineRenderer Line;
            public readonly KnotInkStyle.Layer Layer;
            public readonly int SourceOrder;
            public readonly bool IsAnchor;

            public Styled(LineRenderer source, LineRenderer line, KnotInkStyle.Layer layer, int sourceOrder, bool isAnchor)
            {
                Source = source;
                Line = line;
                Layer = layer;
                SourceOrder = sourceOrder;
                IsAnchor = isAnchor;
            }
        }

        private const string AnchorsRoot = "Anchors";

        /// <param name="lineMaterial">Материал контура и блика (обычный материал линий); null — материал исходной линии.</param>
        /// <param name="hatchMaterial">Материал с ink_hatch; null — материал исходной линии.</param>
        /// <param name="layMaterial">Материал с rope_lay; null — материал исходной линии.</param>
        /// <param name="worldPerPixel">Размер пикселя картинки в мировых единицах: для контура опор в пикселях.</param>
        public static List<Styled> Apply(Transform root, KnotInkStyle style, Material lineMaterial, Material hatchMaterial,
            Material layMaterial, float worldPerPixel)
        {
            var result = new List<Styled>();
            var sources = root.GetComponentsInChildren<LineRenderer>();
            foreach (var source in sources)
            {
                if (!source.enabled || source.positionCount < 2) continue;

                if (IsAnchorLine(source))
                {
                    if (source.name == "Outline") continue; // обрабатывается вместе с телом опоры
                    StyleAnchor(source, style, lineMaterial, hatchMaterial, worldPerPixel, result);
                    continue;
                }

                // Обводка игры (самый нижний слой верёвки) — вместо неё контур тушью у каждой линии.
                if (source.sortingOrder <= KnotSorting.OutlineOrder)
                {
                    source.enabled = false;
                    continue;
                }

                StyleRope(source, style, lineMaterial, hatchMaterial, layMaterial, result);
            }
            return result;
        }

        private static void StyleRope(LineRenderer source, KnotInkStyle style, Material lineMaterial, Material hatchMaterial,
            Material layMaterial, List<Styled> result)
        {
            float w = source.widthMultiplier;
            int order = source.sortingOrder;
            // Верхний участок перехлёста лежит поверх продолжения своей же пряди: его концы не должны
            // оставлять на ней круглых шапок контура и пятен штриховки.
            bool isTop = order >= KnotSorting.CrossingShadowOrder(0);
            var points = Positions(source);

            var hatch = style.Shape(KnotInkStyle.Layer.Hatch, w, source.startColor);
            var hatchPoints = isTop ? Trim(points, style.crossingHatchTrim * w) : points;
            var hatchLine = Create(source, KnotInkStyle.Layer.Hatch, hatch, hatchMaterial, hatchPoints, 0);
            Tile(hatchLine, hatch.Width * style.hatchTile);
            result.Add(new Styled(source, hatchLine, KnotInkStyle.Layer.Hatch, order, false));

            var contour = style.Shape(KnotInkStyle.Layer.Contour, w, source.startColor);
            var contourLine = Create(source, KnotInkStyle.Layer.Contour, contour, lineMaterial, points,
                isTop ? 0 : source.numCapVertices);
            result.Add(new Styled(source, contourLine, KnotInkStyle.Layer.Contour, order, false));

            var fill = style.Shape(KnotInkStyle.Layer.Fill, w, source.startColor);
            var fillLine = Create(source, KnotInkStyle.Layer.Fill, fill, layMaterial, points, source.numCapVertices);
            Tile(fillLine, w * style.layTile);
            result.Add(new Styled(source, fillLine, KnotInkStyle.Layer.Fill, order, false));

            // Блик с плоскими торцами: на стыках участков полупрозрачные шапки давали бы светлые точки.
            var highlight = style.Shape(KnotInkStyle.Layer.Highlight, w, source.startColor);
            var highlightLine = Create(source, KnotInkStyle.Layer.Highlight, highlight, lineMaterial, points, 0);
            result.Add(new Styled(source, highlightLine, KnotInkStyle.Layer.Highlight, order, false));

            source.enabled = false;
        }

        private static void StyleAnchor(LineRenderer body, KnotInkStyle style, Material lineMaterial, Material hatchMaterial,
            float worldPerPixel, List<Styled> result)
        {
            // Путь контура — обводка игры (у перекладины она длиннее, чтобы очертить торцы).
            LineRenderer outline = null;
            foreach (Transform sibling in body.transform.parent)
            {
                var line = sibling.GetComponent<LineRenderer>();
                if (line != null && line != body && sibling.name == "Outline") outline = line;
            }
            var path = outline != null ? outline : body;
            var pathPoints = Positions(path);
            float w = body.widthMultiplier;
            int order = body.sortingOrder;

            var hatch = style.Shape(KnotInkStyle.Layer.Hatch, w, body.startColor);
            var hatchLine = Create(path, KnotInkStyle.Layer.Hatch, hatch, hatchMaterial, pathPoints, 0, order);
            Tile(hatchLine, hatch.Width * style.hatchTile);
            result.Add(new Styled(body, hatchLine, KnotInkStyle.Layer.Hatch, order, true));

            float contourWidth = w + 2f * style.anchorContourPixels * worldPerPixel;
            var contour = new KnotInkStyle.LayerShape(contourWidth, Vector2.zero,
                style.Shape(KnotInkStyle.Layer.Contour, w, body.startColor).Color);
            var contourLine = Create(path, KnotInkStyle.Layer.Contour, contour, lineMaterial, pathPoints, 0, order);
            result.Add(new Styled(body, contourLine, KnotInkStyle.Layer.Contour, order, true));

            // Сама опора — как в игре: материал и цвет исходной линии.
            var fill = new KnotInkStyle.LayerShape(w, Vector2.zero, body.startColor);
            var fillLine = Create(body, KnotInkStyle.Layer.Fill, fill, body.sharedMaterial, Positions(body), body.numCapVertices);
            result.Add(new Styled(body, fillLine, KnotInkStyle.Layer.Fill, order, true));

            body.enabled = false;
            if (outline != null) outline.enabled = false;
        }

        private static bool IsAnchorLine(LineRenderer line)
        {
            for (var t = line.transform.parent; t != null; t = t.parent)
            {
                if (t.name == AnchorsRoot) return true;
            }
            return false;
        }

        private static LineRenderer Create(LineRenderer source, KnotInkStyle.Layer layer, KnotInkStyle.LayerShape shape,
            Material material, Vector3[] points, int capVertices, int? gameOrder = null)
        {
            var go = new GameObject($"{source.name}_{layer}");
            var t = go.transform;
            t.SetParent(source.transform.parent, false);
            t.localRotation = source.transform.localRotation;
            t.localScale = source.transform.localScale;
            t.position = source.transform.position + (Vector3)shape.Offset;

            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = source.useWorldSpace;
            line.alignment = source.alignment;
            line.loop = source.loop;
            line.sharedMaterial = material != null ? material : source.sharedMaterial;
            line.widthMultiplier = shape.Width;
            line.startColor = line.endColor = shape.Color;
            line.numCornerVertices = source.numCornerVertices;
            line.numCapVertices = capVertices;
            line.sortingLayerID = source.sortingLayerID;
            line.sortingOrder = KnotInkStyle.SortingOrder(gameOrder ?? source.sortingOrder, layer);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = points.Length;
            line.SetPositions(points);
            return line;
        }

        /// <summary>Текстура повторяется вдоль линии: одна плитка на <paramref name="tileLength"/> мировых единиц.</summary>
        private static void Tile(LineRenderer line, float tileLength)
        {
            line.textureMode = LineTextureMode.Tile;
            line.textureScale = new Vector2(1f / Mathf.Max(1e-4f, tileLength), 1f);
        }

        private static Vector3[] Positions(LineRenderer line)
        {
            var points = new Vector3[line.positionCount];
            line.GetPositions(points);
            return points;
        }

        /// <summary>Укорачивает линию с обоих концов; у короткой линии остаётся не меньше половины.</summary>
        private static Vector3[] Trim(Vector3[] points, float trim)
        {
            float length = 0f;
            for (int i = 1; i < points.Length; i++) length += Vector3.Distance(points[i - 1], points[i]);
            trim = Mathf.Min(trim, length * 0.25f);
            if (trim <= 0f) return points;

            var result = new List<Vector3>(points.Length);
            float from = trim;
            float to = length - trim;
            float walked = 0f;
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 a = points[i - 1];
                Vector3 b = points[i];
                float segment = Vector3.Distance(a, b);
                float start = walked;
                float end = walked + segment;
                walked = end;
                if (end < from || start > to || segment <= 0f) continue;

                if (result.Count == 0) result.Add(Vector3.Lerp(a, b, (Mathf.Max(from, start) - start) / segment));
                if (end <= to) result.Add(b);
                else
                {
                    result.Add(Vector3.Lerp(a, b, (to - start) / segment));
                    break;
                }
            }
            if (result.Count < 2) return points;
            return result.ToArray();
        }
    }
}
