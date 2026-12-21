using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static CaveGame.UiFactory;

namespace CaveGame
{
    /// <summary>Линия попытки, локальные перехлёсты и управление одним указателем.</summary>
    public sealed class FreeKnotView
    {
        private readonly FreeKnotSession _game;
        private readonly KnotVisualSettings _settings;
        private readonly LineRenderer _outline, _rope, _otherOutline, _other;
        private readonly LineRenderer[] _tops, _shadows;
        private readonly BightLineView[] _doubleTops, _doubleShadows;
        private readonly LineRenderer _tail, _tailOutline;
        private readonly List<Vector2> _buffer = new List<Vector2>(512);
        private Vector3[] _positions = new Vector3[512];
        private readonly EndMarkerView _marker;
        private readonly float _diameter;
        private readonly RectTransform _bar, _options;
        private readonly Text _guideState, _autoState;
        private readonly KnotGuideView _guide;
        private readonly FreeGuidePath _path;
        private readonly FreeRopeSections _mainSections, _otherSections, _tailSections;
        internal RectTransform Actions => _bar;
        internal RectTransform Options => _options;
        public bool ShowGuide { get; set; }
        public event System.Action SettingsChanged;
        public event System.Action RetryRequested;
        private readonly KnotFailureDialog _failure;
        private LineRenderer _arrow, _arrowHalo;
        private readonly Button _over, _under, _undo;
        private readonly Text _status;
        private readonly Button _nextError;
        private readonly List<Button> _switches = new List<Button>(2);
        private readonly List<LineRenderer> _rings = new List<LineRenderer>();
        private readonly Transform _strands;
        private readonly List<LineRenderer> _lines = new List<LineRenderer>();
        private float _tension;
        public bool Tightened => _tension >= 1f;
        private static readonly Color Ink = new Color32(45, 50, 56, 255);
        private static readonly Color Blue = new Color32(31, 82, 147, 255);
        private static readonly Color Selected = new Color32(42, 114, 63, 255);

        public FreeKnotView(Transform parent, RectTransform canvas, FreeKnotSession game,
            KnotVisualSettings settings, Material material, ArtStyleSettings art, float markerScale, KnotLayout layout)
        {
            _game = game;
            _failure = new KnotFailureDialog(canvas, art, game.BeginReview, () =>
            {
                if (RetryRequested != null) RetryRequested();
                else game.Reset();
            });
            _settings = settings;
            var root = parent;
            _strands = new GameObject("FreeStrands").transform;
            _strands.SetParent(root, false);
            parent = _strands;
            float w = settings.ropeWidth;
            _outline = LineFactory.Create(parent, "FreeOutline", material, w * settings.outlineScale,
                settings.outlineColor, KnotSorting.OutlineOrder);
            _rope = LineFactory.Create(parent, "FreeRope", material, w, settings.ropeColor, KnotSorting.RopeOrder);
            if (game.HasReturn || (game.Other != null && !game.IsAnchor))
            {
                _otherOutline = LineFactory.Create(parent, "FreeSecondOutline", material, w * settings.outlineScale,
                    settings.outlineColor, KnotSorting.OutlineOrder);
                _other = LineFactory.Create(parent, "FreeSecond", material, w, settings.secondStandingColor,
                    KnotSorting.RopeOrder);
            }
            if (game.HasSlack)
            {
                _tail = LineFactory.Create(parent, "FreeTail", material, w, settings.ropeColor, KnotSorting.RopeOrder);
                _tailOutline = LineFactory.Create(parent, "FreeTailOutline", material, w * settings.outlineScale,
                    settings.outlineColor, KnotSorting.OutlineOrder);
            }
            int capacity = game.PrimaryCount * (game.HasReturn ? 3 : 1);
            _tops = new LineRenderer[capacity];
            _shadows = new LineRenderer[capacity];
            _doubleTops = new BightLineView[capacity];
            _doubleShadows = new BightLineView[capacity];
            var bight = game.MovingBight;
            for (int i = 0; i < _tops.Length; i++)
            {
                _shadows[i] = KnotRopeView.CreateShadow(parent, $"Crossing{i + 1}_Shadow", material, settings,
                    KnotSorting.CrossingShadowOrder(i));
                _tops[i] = LineFactory.Create(parent, $"Crossing{i + 1}_Top", material, w, settings.ropeColor,
                    KnotSorting.CrossingTopOrder(i));
                if (bight == null) continue;
                _doubleTops[i] = new BightLineView(parent, $"Fold{i}_Top", material, w, bight.bightHalfGap,
                    settings.ropeColor, KnotSorting.CrossingTopOrder(i));
                _doubleShadows[i] = new BightLineView(parent, $"Fold{i}_Shadow", material, w * settings.shadowScale,
                    bight.bightHalfGap, settings.shadowColor, KnotSorting.CrossingShadowOrder(i), true);
            }

            parent = root;
            var guide = art != null && art.guide != null ? art.guide : new GuideStyle();
            _diameter = guide.endDiameter * markerScale;
            _marker = new EndMarkerView(parent, "FreeEnd", guide, material, KnotSorting.OverlayOrder);
            _guide = new KnotGuideView(parent, material, settings, guide, markerScale);
            _guide.Hide();
            _path = new FreeGuidePath(game, layout);
            _mainSections = new FreeRopeSections(game, settings, _rope);
            if (_other != null) _otherSections = new FreeRopeSections(game, settings, _other);
            if (_tail != null) _tailSections = new FreeRopeSections(game, settings, _tail);

            var panel = CreateImage(canvas, "FreeActions", new Color32(255, 249, 220, 255));
            _bar = panel.rectTransform;
            _bar.anchorMin = _bar.anchorMax = new Vector2(0.5f, 0);
            _bar.pivot = new Vector2(0.5f, 0);
            _bar.anchoredPosition = new Vector2(0, 14);
            _bar.sizeDelta = new Vector2(960, 138);

            var font = ArtStyleSettings.Button(art);
            _status = CreateText(_bar, "Prompt", "", 28, FontStyle.Normal, Ink, TextAnchor.MiddleCenter, font);
            Place(_status.rectTransform, Vector2.up, new Vector2(14, -10), new Vector2(266, 118));
            _over = CreateButton(_bar, "Over", "Над", 38, Blue, () => game.Choose(true), font);
            _under = CreateButton(_bar, "Under", "Под", 38, Blue, () => game.Choose(false), font);
            _undo = CreateButton(_bar, "Undo", "Отменить", 32, Ink, game.Undo, font);
            Place((RectTransform)_over.transform, Vector2.up, new Vector2(294, -14), new Vector2(190, 110));
            Place((RectTransform)_under.transform, Vector2.up, new Vector2(496, -14), new Vector2(190, 110));
            Place((RectTransform)_undo.transform, Vector2.up, new Vector2(716, -14), new Vector2(230, 110));

            _options = CreateImage(canvas, "FreeSettings", panel.color).rectTransform;
            _options.anchorMin = _options.anchorMax = new Vector2(0.5f, 0);
            _options.pivot = _bar.pivot;
            _options.sizeDelta = new Vector2(464, 138);
            _nextError = CreateButton(_options, "NextError", "Другая ошибка", 32, Ink, game.NextError, font);
            Place((RectTransform)_nextError.transform, Vector2.up, new Vector2(12, -14), new Vector2(440, 110));
            _nextError.gameObject.SetActive(false);
            _guideState = CreateSwitch("ShowGuide", "Отображать пунктир", 10, font, () =>
            {
                ShowGuide = !ShowGuide;
                SettingsChanged?.Invoke();
            });
            _autoState = CreateSwitch("AutoLayer", "Автовыбор «Над / Под»", 72, font, () =>
            {
                game.SetAutomatic(!game.Automatic);
                SettingsChanged?.Invoke();
            });
        }

        private Text CreateSwitch(string name, string label, float top, Font font, System.Action toggle)
        {
            var button = CreatePlainButton(_options, name, new Color32(239, 230, 196, 255), toggle);
            _switches.Add(button);
            Place((RectTransform)button.transform, Vector2.up, new Vector2(12, -top), new Vector2(440, 56));
            var caption = CreateText(button.transform, "Label", label, 26, FontStyle.Normal, Ink, TextAnchor.MiddleLeft, font);
            Place(caption.rectTransform, Vector2.up, new Vector2(12, 0), new Vector2(326, 56));
            var badge = CreateImage(button.transform, "State", Ink);
            badge.raycastTarget = false;
            Place(badge.rectTransform, Vector2.up, new Vector2(342, -5), new Vector2(92, 46));
            var text = CreateText(badge.transform, "Value", "", 26, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter, font);
            Stretch(text.rectTransform);
            return text;
        }

        private static void ShowState(Text text, bool enabled)
        {
            string value = enabled ? "Да" : "Нет";
            if (text.text == value) return;
            text.text = value;
            text.transform.parent.GetComponent<Image>().color = enabled ? Selected : Ink;
        }

        internal void LayoutControls()
        {
            Vector2 canvas = ((RectTransform)_bar.parent).rect.size;
            // На узком экране второй ряд остаётся в нижних 18% кадра, вне поля вязки.
            bool stack = canvas.x < 1300f;
            float width = stack ? 960f : 1440f;
            float height = stack ? 288f : 138f;
            float scale = Mathf.Clamp(Mathf.Min((canvas.x - 24f) / width, canvas.y * 0.15f / height), 0.1f, 1f);
            _bar.localScale = _options.localScale = Vector3.one * scale;
            _bar.anchoredPosition = new Vector2(stack ? 0f : 240f * scale, 14f);
            _options.anchoredPosition = new Vector2(stack ? 0f : -488f * scale, 14f + (stack ? 150f * scale : 0f));
        }

        public void Render(float pixelsPerUnit, float deltaTime = 0f)
        {
            if (!_game.Completed) _tension = 0f;
            if (Tightened) return;
            foreach (var ring in _rings) ring.enabled = false;
            if (_arrow != null) _arrow.enabled = _arrowHalo.enabled = false;
            _buffer.Clear();
            for (int i = 0; i < _game.Points.Count; i++) _buffer.Add(_game.Points[i]);
            if (_game.Return == null && _buffer[_buffer.Count - 1] != _game.End) _buffer.Add(_game.End);
            Polyline fold = null;
            var drawn = _buffer;
            if (_game.ActiveStrand.IsMovingBight && _buffer.Count > 1)
            {
                fold = new Polyline(_buffer);
                drawn = BightGeometry.Outline(_buffer, _game.ActiveStrand.bightHalfGap, out _);
            }
            LineFactory.SetPoints(_outline, drawn, ref _positions);
            if (_buffer.Count > 1)
                _mainSections.Draw(fold ?? new Polyline(_buffer), _game.Switched, fold != null);
            else _mainSections.Hide();

            if (_other != null) DrawOther();
            for (int i = 0; i < _tops.Length; i++)
            {
                bool secondPass = i >= _game.PrimaryCount;
                var hit = i < _game.Crossings.Count ? _game.Crossings[i] : default;
                // Под перекладиной или под верхней парой уже виден нужный слой.
                bool active = i < _game.Crossings.Count &&
                    (hit.Over || !(secondPass || hit.External && _game.IsAnchor));
                _tops[i].enabled = _shadows[i].enabled = active;
                _doubleTops[i]?.Hide();
                _doubleShadows[i]?.Hide();
                if (!active) continue;

                bool second = secondPass || (hit.External && !hit.Over);
                if (_game.Switched && i < _game.Split) second = !second;
                float center = hit.Over ? hit.Later : hit.Earlier;
                var topColor = CrossingColor(second, center);
                LineFactory.SetColor(_tops[i], topColor);
                if (fold != null && !second)
                {
                    _tops[i].enabled = _shadows[i].enabled = false;
                    float half = _settings.crossingHalfLength;
                    _doubleTops[i].SetColor(topColor);
                    _doubleTops[i].Render(fold, center - half, center + half, false);
                    _doubleShadows[i].Render(fold, center - half * 0.7f, center + half * 0.7f, false);
                    continue;
                }
                float extra = _game.Return != null ? 0.26f : 0f;
                DrawRange(_tops[i], center, Mathf.Min(_settings.crossingHalfLength, 0.4f) + extra, second);
                DrawRange(_shadows[i], center, _settings.ropeWidth * _settings.shadowLengthInWidths * 0.5f + extra, second);
            }

            _failure.Show(_game.Failed, _game.ErrorsLeft);
            _bar.gameObject.SetActive(!_game.Completed && !_game.Failed);
            _options.gameObject.SetActive(!_game.Completed && !_game.Failed);
            if (_game.Failed)
            {
                _guide.Hide();
                _marker.Hide();
                return;
            }
            if (_game.Completed)
            {
                _marker.Hide();
                _guide.Hide();
                Tighten(deltaTime);
                return;
            }

            foreach (var toggle in _switches) toggle.gameObject.SetActive(!_game.Reviewing);
            _nextError.gameObject.SetActive(_game.Reviewing);
            if (_game.Reviewing)
            {
                _guide.Hide();
                _marker.Hide();
                RenderErrors(pixelsPerUnit);
                return;
            }

            Color color = _game.HasError ? _settings.errorColor : _game.Waiting ? Blue : _settings.gripColor;
            if (ShowGuide && !_game.GeometryError)
            {
                _marker.Hide();
                _guide.Render(_path.Current(), _game.ReturnDistance, _game.End, _game.End, _game.Holding, false, color, pixelsPerUnit);
            }
            else
            {
                _guide.Hide();
                _marker.Render(_game.End, _diameter / pixelsPerUnit * (_game.Holding ? 1.15f : 1f), color, 1);
            }
            ShowState(_guideState, ShowGuide);
            ShowState(_autoState, _game.Automatic);
            _undo.interactable = _game.CanUndo;
            _over.interactable = _under.interactable = !_game.GeometryError && !_game.Automatic && _game.CanChoose;
            Tint(_over, _game.SelectedOver == true);
            Tint(_under, _game.SelectedOver == false);
            _status.color = _game.HasError ? new Color32(164, 41, 29, 255) : Ink;
            _status.text = _game.GeometryError ? "Проверь форму. Нажми «Отменить»"
                : _game.HasError ? (_game.Waiting ? "Попробуй ещё раз" : "Не та ветвь")
                : _game.Waiting ? "Провести конец…"
                : _game.SelectedOver.HasValue ? (_game.SelectedOver.Value ? "Следующий проход над верёвкой" : "Следующий проход под верёвкой")
                : _game.CanFinishOnRelease ? "Тяни дальше или отпусти"
                : !_game.CanChoose ? "Выведи конец"
                : _game.Automatic ? "Слой выбирается автоматически" : "Можно выбрать заранее";
        }

        private void RenderErrors(float pixelsPerUnit)
        {
            _nextError.interactable = _game.ErrorsLeft > 1;
            _undo.interactable = _game.CanUndo;
            _over.interactable = _under.interactable = true;
            bool over = _game.Crossings[_game.Focus].Over;
            Tint(_over, false);
            Tint(_under, false);
            _status.color = new Color32(164, 41, 29, 255);
            _status.text = _game.HasError ? "Этот слой уже выбран" :
                $"Перехлёст №{_game.Focus + 1}\nСейчас {(over ? "над" : "под")}";
            int used = 0;
            for (int i = 0; i < _game.Crossings.Count; i++)
            {
                if (!_game.IsWrong(i)) continue;
                if (used == _rings.Count)
                {
                    _rings.Add(Mark("ReviewHalo", true));
                    _rings.Add(Mark("ReviewRing", true));
                }
                bool focused = i == _game.Focus;
                Vector2 center = _game.Crossings[i].Position;
                float px = 1f / pixelsPerUnit;
                float radius = Mathf.Max(_settings.ropeWidth * 1.45f, 19f * px) * (focused ? 1.26f : 1f);
                int order = KnotSorting.OverlayOrder + (focused ? 2 : 0);
                var halo = _rings[used++];
                var ring = _rings[used++];
                var red = focused ? new Color32(193, 13, 49, 255) : new Color32(117, 17, 47, 255);
                DrawMark(halo, center, (focused ? 13 : 9) * px, Color.white, order);
                DrawMark(ring, center, (focused ? 7 : 4) * px, red, order + 1);
                for (int j = 0; j < 40; j++)
                {
                    float angle = j * Mathf.PI / 20;
                    var point = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius;
                    halo.SetPosition(j, point);
                    ring.SetPosition(j, point);
                }
                if (!focused) continue;
                if (_arrow == null)
                {
                    _arrowHalo = Mark("ArrowHalo", false);
                    _arrow = Mark("ReviewArrow", false);
                }
                var tip = center + Vector2.up * (radius + 12 * px);
                DrawMark(_arrowHalo, tip, 15 * px, Color.white, order + 2);
                DrawMark(_arrow, tip, 9 * px, red, order + 3);
                _arrow.SetPosition(0, new Vector3(-15, 15) * px);
                _arrow.SetPosition(1, Vector3.zero);
                _arrow.SetPosition(2, new Vector3(15, 15) * px);
                for (int j = 0; j < 3; j++) _arrowHalo.SetPosition(j, _arrow.GetPosition(j));
            }
        }

        private LineRenderer Mark(string name, bool circle)
        {
            var line = LineFactory.Create(_strands.parent, name, _rope.sharedMaterial, .05f, Color.white,
                KnotSorting.OverlayOrder);
            line.loop = circle;
            line.positionCount = circle ? 40 : 3;
            return line;
        }

        private static void DrawMark(LineRenderer line, Vector2 center, float width, Color color, int order)
        {
            line.enabled = true;
            line.transform.localPosition = center;
            line.widthMultiplier = width;
            line.sortingOrder = order;
            LineFactory.SetColor(line, color);
        }

        // Единое поле смещения для обеих ветвей, обводок и верхних слоёв.
        // Витки сходятся к центру, на свободных концах смещение затухает.
        private void Tighten(float deltaTime)
        {
            _tension = Mathf.Clamp01(_tension + deltaTime / .65f);
            float pull = .21f * Mathf.SmoothStep(0f, 1f, _tension);
            Vector2 center = Vector2.zero;
            foreach (var hit in _game.Crossings) center += hit.Position;
            center /= _game.Crossings.Count;
            float radius = 1f;
            foreach (var hit in _game.Crossings) radius = Mathf.Max(radius, Vector2.Distance(hit.Position, center));
            _strands.GetComponentsInChildren(false, _lines);
            foreach (var line in _lines)
            {
                if (!line.enabled || line.positionCount == 0) continue;
                int count = line.positionCount;
                if (_positions.Length < count) _positions = new Vector3[Mathf.NextPowerOfTwo(count)];
                line.GetPositions(_positions);
                for (int i = 0; i < count; i++)
                {
                    Vector2 point = _positions[i];
                    Vector2 offset = center - point;
                    float weight = 1f - Mathf.SmoothStep(0f, 1f, (offset.magnitude - radius) / (radius + 1f));
                    if (_game.IsAnchor)
                    {
                        var bar = _game.Other;
                        bar.ClosestDistance(point, 0, bar.Length, out float gap);
                        weight *= Mathf.SmoothStep(0f, 1f, gap / (radius + .5f));
                    }
                    _positions[i] = point + offset * (pull * weight);
                }
                line.SetPositions(_positions);
            }
        }

        private Color CrossingColor(bool other, float distance)
        {
            if (other && !_game.Switched && _game.Return == null) return _settings.secondStandingColor;
            bool second = _game.Switched ? !other : other;
            int split = _game.HasReturn ? _game.PrimaryCount : _game.Split;
            int i = second ? split : 0;
            while (i < _game.Crossings.Count && (second || i != split) &&
                   _game.Crossings[i].Later < distance - 0.001f) i++;
            return _settings.SegmentColor(_game.HintAt(i, second));
        }

        private void DrawOther()
        {
            _otherSections.Hide();
            _other.enabled = _otherOutline.enabled = _game.Other != null || _game.Return != null;
            if (!_other.enabled) return;
            LineFactory.SetColor(_other, _settings.secondStandingColor);
            if (_game.HasSlack)
            {
                // На месте взятой середины остаются две ветви, каждая соединена со своим концом.
                var right = _game.FixedTail;
                right.CopyRange(0, right.Length, _buffer);
                if (_game.Switched)
                {
                    var rest = new List<Vector2>();
                    _game.Other.CopyRange(_game.GapTo, _game.Other.Length, rest);
                    rest.Reverse();
                    _buffer.AddRange(rest);
                    _buffer.Add(_game.Points[0]);
                }
                else _buffer.Add(_game.End);
                LineFactory.SetPoints(_tailOutline, _buffer, ref _positions);
                if (_game.Switched)
                {
                    _buffer.Reverse();
                    float offset = Vector2.Distance(_buffer[0], _buffer[1]) - _game.GapTo;
                    _tailSections.Draw(new Polyline(_buffer), false, false, offset);
                }
                else
                {
                    _tailSections.Hide();
                    _tail.enabled = true;
                    LineFactory.SetColor(_tail, _settings.SegmentColor(_game.HintIndex));
                    LineFactory.SetPoints(_tail, _buffer, ref _positions);
                }
                if (!_game.Switched)
                {
                    _other.enabled = _otherOutline.enabled = false;
                    return;
                }
                _game.Other.CopyRange(0, _game.GapFrom, _buffer);
                _buffer.Add(_game.Points[0]);
            }
            else if (_game.Return == null)
                _game.Other.CopyRange(0, _game.Other.Length, _buffer);
            else
            {
                var lane = _game.Return.Lane;
                lane.CopyRange(0, _game.ReturnDistance, _buffer);
                var outward = (lane.Start - lane.PointAt(0.35f)).normalized;
                _buffer.Insert(0, lane.Start + outward * 1.5f);
            }
            LineFactory.SetPoints(_otherOutline, _buffer, ref _positions);
            if (_game.Switched || _game.Return != null)
                _otherSections.Draw(new Polyline(_buffer), _game.Return != null, false, _game.Return != null ? 1.5f : 0);
            else LineFactory.SetPoints(_other, _buffer, ref _positions);
        }

        private static void Tint(Button button, bool selected)
        {
            var colors = button.colors;
            Color color = selected ? Selected : Blue;
            if (colors.normalColor == color) return;
            colors.normalColor = colors.selectedColor = color;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.15f);
            colors.pressedColor = Color.Lerp(color, Color.black, 0.2f);
            button.colors = colors;
        }

        // Верхняя ветвь привязана к длине в момент пересечения. Новые соседние
        // витки не могут перехватить её при поиске ближайшей точки.
        private void DrawRange(LineRenderer line, float center, float half, bool second)
        {
            _buffer.Clear();
            float from = center - half, to = center + half;
            if (second)
            {
                var linePath = _game.Return?.Lane ?? _game.Other;
                if (_game.Return != null) to = Mathf.Min(to, _game.ReturnDistance);
                linePath.CopyRange(from, to, _buffer);
                LineFactory.SetPoints(line, _buffer, ref _positions);
                return;
            }
            var points = _game.Points;
            var lengths = _game.Lengths;
            for (int i = 1; i < points.Count; i++)
            {
                float a = lengths[i - 1], b = lengths[i];
                if (b <= from) continue;
                if (a >= to) break;
                if (_buffer.Count == 0)
                    _buffer.Add(Vector2.Lerp(points[i - 1], points[i], Mathf.InverseLerp(a, b, from)));
                _buffer.Add(Vector2.Lerp(points[i - 1], points[i], Mathf.InverseLerp(a, b, to)));
            }
            LineFactory.SetPoints(line, _buffer, ref _positions);
        }
    }
}
