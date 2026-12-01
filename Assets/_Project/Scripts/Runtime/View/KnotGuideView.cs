using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Пунктир текущего шага «синей ручкой» на светлой подложке, шевроны направления, мишень в конце шага
    /// и маркер конца верёвки (круг цвета пряди с контуром тушью). Размеры — в пикселях кадра 1080
    /// (<see cref="GuideStyle"/>), переводятся в юниты по текущему размеру камеры.
    /// Снизу вверх: подложка → пунктир → шевроны (все под верёвкой) → верёвка → мишень → маркер конца.
    /// При отклонении пунктир гаснет, маркер краснеет, от конца к указателю тянется красная линия.
    /// </summary>
    public sealed class KnotGuideView
    {
        // Ниже обводки верёвки (0) и выше фона: верёвка ложится поверх пунктира.
        private const int UnderlayOrder = -4;
        private const int DashOrder = -3;
        private const int ChevronOrder = -2;
        private const int TetherOrder = KnotSorting.OverlayOrder;
        private const int TargetOrder = KnotSorting.OverlayOrder + 1;
        /// <summary>Маркер конца активной пряди — выше всего; концы остальных прядей — на 2 ниже.</summary>
        public const int EndMarkerOrder = KnotSorting.OverlayOrder + 4;

        private readonly KnotVisualSettings _settings;
        private readonly GuideStyle _style;
        private readonly float _markerScale;
        private readonly Transform _root;
        private readonly Material _material;
        private readonly LineRenderer _underlay;
        private readonly LineRenderer _dash;
        private readonly LineRenderer _tether;
        private readonly SpriteRenderer _target;
        private readonly EndMarkerView _end;
        private readonly List<SpriteRenderer> _chevrons = new List<SpriteRenderer>();
        private readonly List<GuideLayout.Chevron> _placements = new List<GuideLayout.Chevron>();
        private readonly List<Vector2> _buffer = new List<Vector2>();
        private Vector3[] _positions = new Vector3[256];
        private float _dashShiftPixels;

        /// <param name="style">Стиль пунктира; без спрайтов берутся заглушки.</param>
        /// <param name="markerScale">Во сколько раз крупнее маркер конца: на телефоне его закрывает палец.</param>
        public KnotGuideView(Transform parent, Material material, KnotVisualSettings settings, GuideStyle style,
            float markerScale)
        {
            _settings = settings;
            _style = style ?? new GuideStyle();
            _markerScale = markerScale;
            _material = material;

            _root = new GameObject("Guide").transform;
            _root.SetParent(parent, false);

            _underlay = LineFactory.Create(_root, "Underlay", material, 0.1f, _style.underlayColor, UnderlayOrder);

            var dashTexture = _style.dash != null ? _style.dash.texture : ProceduralTextures.Dash;
            var dashMaterial = new Material(material) { name = "GuideDash", mainTexture = dashTexture };
            _dash = LineFactory.Create(_root, "Dash", dashMaterial, 0.05f, _style.lineColor, DashOrder);
            _dash.textureMode = LineTextureMode.Tile;
            _dash.numCapVertices = 0;
            _dash.numCornerVertices = 2;

            _tether = LineFactory.Create(_root, "Tether", material, settings.guideWidth * 0.6f, settings.errorColor, TetherOrder);

            _target = CreateSprite(_root, "StepTarget", _style.target != null ? _style.target : ProceduralTextures.Circle,
                material, TargetOrder);
            _end = new EndMarkerView(_root, "RopeEnd", _style, material, EndMarkerOrder);
        }

        public void Hide()
        {
            _underlay.enabled = false;
            _dash.enabled = false;
            _tether.enabled = false;
            _target.enabled = false;
            _end.Hide();
            for (int i = 0; i < _chevrons.Count; i++) _chevrons[i].enabled = false;
        }

        /// <param name="stepPath">Путь текущего шага.</param>
        /// <param name="stepDistance">Сколько шага уже пройдено.</param>
        /// <param name="ropeEnd">Текущий конец верёвки.</param>
        /// <param name="pointer">Указатель в координатах узла.</param>
        /// <param name="strandColor">Цвет текущей пряди: им залит маркер конца.</param>
        /// <param name="pixelsPerUnit">Пикселей кадра 1080 на юнит при текущем размере камеры.</param>
        public void Render(Polyline stepPath, float stepDistance, Vector2 ropeEnd, Vector2 pointer, bool holding,
            bool deviating, Color strandColor, float pixelsPerUnit)
        {
            float U(float pixels) => GuideLayout.PixelsToUnits(pixels, pixelsPerUnit);

            Color lineColor = _style.lineColor;
            if (deviating) lineColor.a *= _style.deviationAlpha;

            // Подложка — ровно от конца верёвки до цели.
            stepPath.CopyRange(stepDistance, stepPath.Length, _buffer);
            bool hasPath = _buffer.Count > 1;
            LineFactory.SetPoints(_underlay, _buffer, ref _positions);
            _underlay.widthMultiplier = U(_style.underlayWidth);
            _underlay.enabled = hasPath && _style.underlayWidth > 0f;

            // Шевроны — по той же оставшейся части пути.
            GuideLayout.PlaceChevrons(_buffer, U(_style.chevronFirst), U(_style.chevronSpacing),
                U(_style.chevronTargetClearance), U(_style.chevronShortPath), _placements);
            RenderChevrons(hasPath ? _placements.Count : 0, U(_style.chevronSize), lineColor);

            // Штрих: рисунок неподвижен на пути и бежит к цели. Линия начинается на ближайшем начале штриха
            // позади конца верёвки — этот кусочек лежит под верёвкой и маркером.
            _dashShiftPixels = Mathf.Repeat(_dashShiftPixels + _style.dashSpeed * Time.deltaTime, _style.dashPeriod);
            float period = U(_style.dashPeriod);
            float dashFrom = Mathf.Max(0f, GuideLayout.DashStart(stepDistance, period, U(_dashShiftPixels)));
            stepPath.CopyRange(dashFrom, stepPath.Length, _buffer);
            LineFactory.SetPoints(_dash, _buffer, ref _positions);
            _dash.widthMultiplier = U(_style.dashWidth);
            _dash.textureScale = new Vector2(1f / period, 1f);
            LineFactory.SetColor(_dash, lineColor);
            _dash.enabled = hasPath;

            // Мишень — в конце шага, мягко пульсирует.
            float phase = Mathf.Sin(Time.time * 2f * Mathf.PI / _style.targetPulsePeriod) * 0.5f + 0.5f;
            float pulse = Mathf.Lerp(1f, _style.targetPulseScale, phase);
            _target.enabled = true;
            _target.transform.localPosition = stepPath.End;
            SetSize(_target, U(_style.targetSize) * pulse);

            // Пока конец держат, маркер под указателем и чуть крупнее; иначе — на конце верёвки.
            float diameter = U(_style.endDiameter) * _markerScale * (holding ? _style.endGrabScale : 1f);
            _end.Render(holding ? pointer : ropeEnd, diameter, deviating ? _settings.errorColor : strandColor, 1f);

            // При отклонении — тонкая красная линия от конца верёвки к указателю: видно, куда вернуться.
            _tether.enabled = holding && deviating;
            if (_tether.enabled)
            {
                _buffer.Clear();
                _buffer.Add(ropeEnd);
                _buffer.Add(pointer);
                LineFactory.SetPoints(_tether, _buffer, ref _positions);
            }
        }

        private void RenderChevrons(int count, float size, Color color)
        {
            if (_style.chevron == null) count = 0;
            while (_chevrons.Count < count)
            {
                _chevrons.Add(CreateSprite(_root, $"Chevron{_chevrons.Count}", _style.chevron, _material, ChevronOrder));
            }

            for (int i = 0; i < _chevrons.Count; i++)
            {
                var chevron = _chevrons[i];
                chevron.enabled = i < count;
                if (!chevron.enabled) continue;

                var placement = _placements[i];
                chevron.color = color;
                chevron.transform.localPosition = placement.Position;
                chevron.transform.localRotation = Quaternion.Euler(0f, 0f, placement.AngleDegrees);
                SetSize(chevron, size);
            }
        }

        public static SpriteRenderer CreateSprite(Transform parent, string name, Sprite sprite, Material material, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            return renderer;
        }

        /// <summary>Масштабирует спрайт так, чтобы его ширина стала <paramref name="size"/> юнитов.</summary>
        public static void SetSize(SpriteRenderer renderer, float size)
        {
            float native = renderer.sprite != null ? renderer.sprite.bounds.size.x : 1f;
            renderer.transform.localScale = Vector3.one * (size / Mathf.Max(1e-5f, native));
        }
    }

    /// <summary>
    /// Маркер конца пряди: круг, залитый цветом пряди, и контур тушью с точкой сверху.
    /// Без спрайтов — простой круг-заглушка.
    /// </summary>
    public sealed class EndMarkerView
    {
        private readonly SpriteRenderer _fill;
        private readonly SpriteRenderer _outline;

        public EndMarkerView(Transform parent, string name, GuideStyle style, Material material, int order)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            var fill = style.endFill != null ? style.endFill : ProceduralTextures.Circle;
            _fill = KnotGuideView.CreateSprite(root, "Fill", fill, material, order);
            if (style.endOutline != null)
            {
                _outline = KnotGuideView.CreateSprite(root, "Outline", style.endOutline, material, order + 1);
            }
        }

        public void Render(Vector2 position, float diameter, Color fillColor, float alpha)
        {
            Place(_fill, position, diameter);
            fillColor.a *= alpha;
            _fill.color = fillColor;
            if (_outline == null) return;
            Place(_outline, position, diameter);
            _outline.color = new Color(1f, 1f, 1f, alpha);
        }

        public void Hide()
        {
            _fill.enabled = false;
            if (_outline != null) _outline.enabled = false;
        }

        private static void Place(SpriteRenderer renderer, Vector2 position, float diameter)
        {
            renderer.enabled = true;
            renderer.transform.localPosition = position;
            KnotGuideView.SetSize(renderer, diameter);
        }
    }
}
