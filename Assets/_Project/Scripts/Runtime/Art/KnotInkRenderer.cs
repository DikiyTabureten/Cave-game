using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// В сцене вязки верёвку рисует VectorRope. Для карточек и устройств без поддержки шейдера
    /// каждая линия верёвки получает четыре слоя <see cref="KnotInkStyle"/>
    /// по тому же пути: тень-штриховку, контур тушью, заливку «свивкой» и блик. Слои повторяют линию игры при каждом
    /// <see cref="Sync"/>: путь, толщину, цвет и видимость. Сама линия игры остаётся под управлением своего вида,
    /// но не рисуется (<see cref="Renderer.forceRenderingOff"/>). Обводка игры и тени перехлёстов не рисуются:
    /// их заменяют контур тушью и штриховка. Опоры — свой вид плюс контур тушью и штриховка.
    /// Порядок «над/под» — из sortingOrder игры (<see cref="KnotInkStyle.SortingOrder"/>).
    /// Пунктир пути (ниже обводки) и направляющая с хватом (<see cref="KnotSorting.OverlayOrder"/> и выше) не трогаются.
    /// Используется и в сцене вязки (каждый кадр), и при съёмке картинок карточек (один раз).
    /// </summary>
    public sealed class KnotInkRenderer : System.IDisposable
    {
        private readonly VectorRope _vector;
        public void Dispose() => _vector?.Dispose();
        public readonly struct Layered
        {
            public readonly LineRenderer Source;
            public readonly LineRenderer Line;
            public readonly KnotInkStyle.Layer Layer;
            public readonly int SourceOrder;
            public readonly bool IsAnchor;

            public Layered(LineRenderer source, LineRenderer line, KnotInkStyle.Layer layer, int sourceOrder, bool isAnchor)
            {
                Source = source;
                Line = line;
                Layer = layer;
                SourceOrder = sourceOrder;
                IsAnchor = isAnchor;
            }
        }

        private const string AnchorsRoot = "Anchors";
        private const string AnchorOutline = "Outline";

        /// <summary>Слои одной линии игры.</summary>
        private sealed class Mirror
        {
            public LineRenderer Source;
            // Путь слоёв опоры — её обводка в игре (у перекладины длиннее, чтобы очертить торцы).
            public LineRenderer Path;
            public bool IsAnchor;
            public bool IsTop;
            public readonly List<(KnotInkStyle.Layer layer, LineRenderer line)> Layers =
                new List<(KnotInkStyle.Layer, LineRenderer)>(KnotInkStyle.LayerCount);
        }

        private readonly Transform _root;
        private readonly KnotInkStyle _style;
        private readonly Material _lineMaterial;
        private readonly Material _hatchMaterial;
        private readonly Material _layMaterial;
        private readonly List<Mirror> _mirrors = new List<Mirror>();
        private readonly HashSet<LineRenderer> _known = new HashSet<LineRenderer>();
        private readonly List<Layered> _styled = new List<Layered>();
        private readonly List<LineRenderer> _scan = new List<LineRenderer>();
        private readonly List<Vector3> _trimmed = new List<Vector3>();
        private Vector3[] _positions = new Vector3[64];
        private int _scannedHierarchy = -1;

        /// <param name="lineMaterial">Материал контура и блика; null — материал исходной линии.</param>
        /// <param name="hatchMaterial">Материал с ink_hatch; null — материал исходной линии.</param>
        /// <param name="layMaterial">Материал с rope_lay; null — материал исходной линии.</param>
        /// <param name="worldPerPixel">Размер пикселя в мировых единицах: для контура опор в пикселях.</param>
        /// <param name="vectorShader">Процедурная оплётка в игре. Для съёмки карточек оставляем null.</param>
        public KnotInkRenderer(Transform root, KnotInkStyle style, Material lineMaterial, Material hatchMaterial,
            Material layMaterial, float worldPerPixel, Shader vectorShader = null)
        {
            if (vectorShader != null && vectorShader.isSupported) _vector = new VectorRope(root, vectorShader);
            _root = root;
            _style = style ?? new KnotInkStyle();
            _lineMaterial = lineMaterial;
            _hatchMaterial = hatchMaterial;
            _layMaterial = layMaterial;
            WorldPerPixel = worldPerPixel;
        }

        /// <summary>Размер пикселя в мировых единицах; камера сцены может меняться, его можно обновлять.</summary>
        public float WorldPerPixel { get; set; }

        /// <summary>Все созданные слои: какая линия игры, какой слой.</summary>
        public IReadOnlyList<Layered> Styled => _styled;

        /// <summary>
        /// Находит новые линии (виды игры создают их и по ходу вязки) и повторяет в слоях текущее состояние всех линий.
        /// </summary>
        public void Sync()
        {
            // Новые объекты под корнем меняют число объектов иерархии: только тогда ищем новые линии.
            int hierarchy = _root.hierarchyCount;
            if (hierarchy != _scannedHierarchy)
            {
                Scan();
                _scannedHierarchy = _root.hierarchyCount;
            }

            foreach (var mirror in _mirrors) Update(mirror);
            _vector?.Sync();
        }

        /// <summary>Тень перехлёста: линия «CrossingN_Shadow» («…_Shadow2» у второго уха) или ветвь двойной тени.</summary>
        public static bool IsShadow(LineRenderer line)
        {
            if (line.name.Contains("_Shadow")) return true;
            var parent = line.transform.parent;
            return parent != null && parent.name.Contains("_Shadow");
        }

        private void Scan()
        {
            _root.GetComponentsInChildren(true, _scan);
            foreach (var line in _scan)
            {
                if (!_known.Add(line)) continue;

                int order = line.sortingOrder;
                if (IsAnchorLine(line))
                {
                    if (line.name == AnchorOutline) continue; // путь слоёв тела опоры
                    AddAnchor(line);
                    continue;
                }

                // Пунктир пути — ниже верёвки; направляющая, хват, концы прядей — выше. Их не трогаем.
                if (order < KnotSorting.OutlineOrder || order >= KnotSorting.OverlayOrder) continue;

                // Обводку игры заменяет контур тушью, тени перехлёстов — штриховка.
                if (order == KnotSorting.OutlineOrder || IsShadow(line))
                {
                    line.forceRenderingOff = true;
                    continue;
                }

                if (_vector != null) _vector.Add(line);
                else AddRope(line);
            }
        }

        private void AddRope(LineRenderer source)
        {
            var mirror = new Mirror
            {
                Source = source,
                Path = source,
                IsTop = source.sortingOrder >= KnotSorting.CrossingShadowOrder(0)
            };
            AddLayer(mirror, KnotInkStyle.Layer.Hatch, _hatchMaterial);
            AddLayer(mirror, KnotInkStyle.Layer.Contour, _lineMaterial);
            AddLayer(mirror, KnotInkStyle.Layer.Fill, _layMaterial);
            AddLayer(mirror, KnotInkStyle.Layer.Highlight, _lineMaterial);
            source.forceRenderingOff = true;
            _mirrors.Add(mirror);
        }

        private void AddAnchor(LineRenderer body)
        {
            LineRenderer outline = null;
            var parent = body.transform.parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                var sibling = parent.GetChild(i);
                if (sibling.name != AnchorOutline) continue;
                var line = sibling.GetComponent<LineRenderer>();
                if (line != null && line != body) outline = line;
            }

            var mirror = new Mirror { Source = body, Path = outline != null ? outline : body, IsAnchor = true };
            AddLayer(mirror, KnotInkStyle.Layer.Hatch, _hatchMaterial);
            AddLayer(mirror, KnotInkStyle.Layer.Contour, _lineMaterial);
            // Сама опора — как в игре: материал и цвет исходной линии.
            AddLayer(mirror, KnotInkStyle.Layer.Fill, body.sharedMaterial);
            body.forceRenderingOff = true;
            if (outline != null) outline.forceRenderingOff = true;
            _mirrors.Add(mirror);
        }

        private void AddLayer(Mirror mirror, KnotInkStyle.Layer layer, Material material)
        {
            var source = mirror.Source;
            var go = new GameObject($"{source.name}_{layer}");
            go.transform.SetParent(source.transform.parent, false);

            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material != null ? material : source.sharedMaterial;
            line.sortingLayerID = source.sortingLayerID;
            line.sortingOrder = KnotInkStyle.SortingOrder(source.sortingOrder, layer);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.numCornerVertices = source.numCornerVertices;
            line.numCapVertices = CapVertices(mirror, layer);
            if (layer == KnotInkStyle.Layer.Hatch || (layer == KnotInkStyle.Layer.Fill && !mirror.IsAnchor))
            {
                line.textureMode = LineTextureMode.Tile;
            }

            mirror.Layers.Add((layer, line));
            _known.Add(line);
            _styled.Add(new Layered(source, line, layer, source.sortingOrder, mirror.IsAnchor));
        }

        /// <summary>
        /// Торцы: у штриховки и блика плоские (полупрозрачные шапки на стыках участков давали бы пятна);
        /// у контура верхнего участка перехлёста — тоже, иначе на продолжении той же пряди видна тёмная дуга.
        /// </summary>
        private static int CapVertices(Mirror mirror, KnotInkStyle.Layer layer)
        {
            var source = mirror.Source;
            if (mirror.IsAnchor) return layer == KnotInkStyle.Layer.Fill ? source.numCapVertices : 0;
            switch (layer)
            {
                case KnotInkStyle.Layer.Contour:
                    return mirror.IsTop ? 0 : source.numCapVertices;
                case KnotInkStyle.Layer.Fill:
                    return source.numCapVertices;
                default:
                    return 0;
            }
        }

        private void Update(Mirror mirror)
        {
            var source = mirror.Source;
            bool visible = source != null && source.enabled && source.gameObject.activeInHierarchy &&
                           mirror.Path != null && mirror.Path.positionCount >= 2;
            foreach (var (_, line) in mirror.Layers)
            {
                if (line != null) line.enabled = visible;
            }
            if (!visible) return;

            float w = source.widthMultiplier;
            Color color = source.startColor;
            int pathCount = ReadPositions(mirror.Path);
            int bodyCount = mirror.Path == source ? pathCount : -1;

            foreach (var (layer, line) in mirror.Layers)
            {
                if (line == null) continue;
                var shape = mirror.IsAnchor ? AnchorShape(layer, w, color) : _style.Shape(layer, w, color);

                var t = line.transform;
                t.localRotation = source.transform.localRotation;
                t.localScale = source.transform.localScale;
                t.position = source.transform.position + (Vector3)shape.Offset;

                line.useWorldSpace = source.useWorldSpace;
                line.alignment = source.alignment;
                line.loop = mirror.Path.loop;
                line.widthMultiplier = shape.Width;
                line.startColor = line.endColor = shape.Color;

                if (mirror.IsAnchor && layer == KnotInkStyle.Layer.Fill)
                {
                    // Тело опоры — по своему пути, слои под ним — по пути обводки.
                    if (bodyCount < 0) bodyCount = ReadPositions(source);
                    SetPositions(line, bodyCount);
                    if (mirror.Path != source) ReadPositions(mirror.Path);
                    continue;
                }

                if (layer == KnotInkStyle.Layer.Hatch && mirror.IsTop)
                {
                    SetTrimmed(line, pathCount, _style.crossingHatchTrim * w);
                }
                else
                {
                    SetPositions(line, pathCount);
                }

                if (layer == KnotInkStyle.Layer.Hatch) Tile(line, shape.Width * _style.hatchTile);
                else if (layer == KnotInkStyle.Layer.Fill) Tile(line, w * _style.layTile);
            }
        }

        private KnotInkStyle.LayerShape AnchorShape(KnotInkStyle.Layer layer, float w, Color color)
        {
            switch (layer)
            {
                case KnotInkStyle.Layer.Contour:
                    float width = w + 2f * _style.anchorContourPixels * WorldPerPixel;
                    return new KnotInkStyle.LayerShape(width, Vector2.zero, _style.Shape(layer, w, color).Color);
                case KnotInkStyle.Layer.Fill:
                    return new KnotInkStyle.LayerShape(w, Vector2.zero, color);
                default:
                    return _style.Shape(layer, w, color);
            }
        }

        private int ReadPositions(LineRenderer line)
        {
            int count = line.positionCount;
            if (_positions.Length < count) _positions = new Vector3[Mathf.NextPowerOfTwo(count)];
            line.GetPositions(_positions);
            return count;
        }

        private void SetPositions(LineRenderer line, int count)
        {
            line.positionCount = count;
            // SetPositions берёт весь массив: лишние элементы хвоста отбрасываются positionCount.
            for (int i = 0; i < count; i++) line.SetPosition(i, _positions[i]);
        }

        /// <summary>Укорачивает путь с обоих концов; у короткой линии остаётся не меньше половины.</summary>
        private void SetTrimmed(LineRenderer line, int count, float trim)
        {
            float length = 0f;
            for (int i = 1; i < count; i++) length += Vector3.Distance(_positions[i - 1], _positions[i]);
            trim = Mathf.Min(trim, length * 0.25f);
            if (trim <= 0f)
            {
                SetPositions(line, count);
                return;
            }

            _trimmed.Clear();
            float from = trim;
            float to = length - trim;
            float walked = 0f;
            for (int i = 1; i < count; i++)
            {
                Vector3 a = _positions[i - 1];
                Vector3 b = _positions[i];
                float segment = Vector3.Distance(a, b);
                float start = walked;
                float end = walked + segment;
                walked = end;
                if (end < from || start > to || segment <= 0f) continue;

                if (_trimmed.Count == 0) _trimmed.Add(Vector3.Lerp(a, b, (Mathf.Max(from, start) - start) / segment));
                if (end <= to)
                {
                    _trimmed.Add(b);
                }
                else
                {
                    _trimmed.Add(Vector3.Lerp(a, b, (to - start) / segment));
                    break;
                }
            }

            if (_trimmed.Count < 2)
            {
                SetPositions(line, count);
                return;
            }
            line.positionCount = _trimmed.Count;
            for (int i = 0; i < _trimmed.Count; i++) line.SetPosition(i, _trimmed[i]);
        }

        /// <summary>Текстура повторяется вдоль линии: одна плитка на <paramref name="tileLength"/> мировых единиц.</summary>
        private static void Tile(LineRenderer line, float tileLength)
        {
            line.textureScale = new Vector2(1f / Mathf.Max(1e-4f, tileLength), 1f);
        }

        private static bool IsAnchorLine(LineRenderer line)
        {
            for (var t = line.transform.parent; t != null; t = t.parent)
            {
                if (t.name == AnchorsRoot) return true;
            }
            return false;
        }
    }
}
