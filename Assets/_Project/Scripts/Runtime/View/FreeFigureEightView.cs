using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static CaveGame.UiFactory;

namespace CaveGame
{
    /// <summary>Линия попытки, четыре локальных перехлёста и управление одним указателем.</summary>
    public sealed class FreeFigureEightView
    {
        private readonly FreeFigureEight _game;
        private readonly KnotVisualSettings _settings;
        private readonly LineRenderer _outline, _rope;
        private readonly LineRenderer[] _tops = new LineRenderer[4];
        private readonly LineRenderer[] _shadows = new LineRenderer[4];
        private readonly List<Vector2> _buffer = new List<Vector2>(512);
        private Vector3[] _positions = new Vector3[512];
        private readonly EndMarkerView _marker;
        private readonly float _diameter;
        private readonly RectTransform _bar, _options;
        private readonly Text _guideState, _autoState;
        private readonly KnotGuideView _guide;
        private readonly Polyline[] _paths;
        public bool ShowGuide { get; set; }
        public event System.Action SettingsChanged;
        private readonly Button _over, _under, _undo;
        private readonly Text _status;
        private static readonly Color Ink = new Color32(45, 50, 56, 255);
        private static readonly Color Blue = new Color32(31, 82, 147, 255);
        private static readonly Color Selected = new Color32(42, 114, 63, 255);

        public FreeFigureEightView(Transform parent, RectTransform canvas, FreeFigureEight game,
            KnotVisualSettings settings, Material material, ArtStyleSettings art, float markerScale, KnotLayout layout)
        {
            _game = game;
            _settings = settings;
            float w = settings.ropeWidth;
            _outline = LineFactory.Create(parent, "FreeOutline", material, w * settings.outlineScale,
                settings.outlineColor, KnotSorting.OutlineOrder);
            _rope = LineFactory.Create(parent, "FreeRope", material, w, settings.ropeColor, KnotSorting.RopeOrder);
            for (int i = 0; i < _tops.Length; i++)
            {
                _shadows[i] = KnotRopeView.CreateShadow(parent, $"Crossing{i + 1}_Shadow", material, settings,
                    KnotSorting.CrossingShadowOrder(i));
                _tops[i] = LineFactory.Create(parent, $"Crossing{i + 1}_Top", material, w, settings.ropeColor,
                    KnotSorting.CrossingTopOrder(i));
            }

            var guide = art != null && art.guide != null ? art.guide : new GuideStyle();
            _diameter = guide.endDiameter * markerScale;
            _marker = new EndMarkerView(parent, "FreeEnd", guide, material, KnotSorting.OverlayOrder);
            _guide = new KnotGuideView(parent, material, settings, guide, markerScale);
            _guide.Hide();
            _paths = game.BuildGuides(layout);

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

        private void LayoutControls(Vector2 canvas)
        {
            // На узком экране второй ряд остаётся в нижних 18% кадра, вне поля вязки.
            bool stack = canvas.x < 1300f;
            float width = stack ? 960f : 1440f;
            float height = stack ? 288f : 138f;
            float scale = Mathf.Clamp(Mathf.Min((canvas.x - 24f) / width, canvas.y * 0.15f / height), 0.1f, 1f);
            _bar.localScale = _options.localScale = Vector3.one * scale;
            _bar.anchoredPosition = new Vector2(stack ? 0f : 240f * scale, 14f);
            _options.anchoredPosition = new Vector2(stack ? 0f : -488f * scale, 14f + (stack ? 150f * scale : 0f));
        }

        public void Render(float pixelsPerUnit)
        {
            _buffer.Clear();
            for (int i = 0; i < _game.Points.Count; i++) _buffer.Add(_game.Points[i]);
            if (_buffer[_buffer.Count - 1] != _game.End) _buffer.Add(_game.End);
            LineFactory.SetPoints(_outline, _buffer, ref _positions);
            LineFactory.SetPoints(_rope, _buffer, ref _positions);

            for (int i = 0; i < _tops.Length; i++)
            {
                bool active = i < _game.Crossings.Count;
                _tops[i].enabled = _shadows[i].enabled = active;
                if (!active) continue;
                var hit = _game.Crossings[i];
                float center = hit.Over ? hit.Later : hit.Earlier;
                DrawRange(_tops[i], center, Mathf.Min(_settings.crossingHalfLength, 0.4f));
                DrawRange(_shadows[i], center, _settings.ropeWidth * _settings.shadowLengthInWidths * 0.5f);
            }

            _bar.gameObject.SetActive(!_game.Completed);
            _options.gameObject.SetActive(!_game.Completed);
            if (_game.Completed)
            {
                _marker.Hide();
                _guide.Hide();
                return;
            }

            Color color = _game.HasError ? _settings.errorColor : _game.Waiting ? Blue : _settings.gripColor;
            if (ShowGuide)
            {
                _marker.Hide();
                _guide.Render(_paths[_game.Crossings.Count], 0f, _game.End, _game.End, _game.Holding, false, color, pixelsPerUnit);
            }
            else
            {
                _guide.Hide();
                _marker.Render(_game.End, _diameter / pixelsPerUnit * (_game.Holding ? 1.15f : 1f), color, 1);
            }
            LayoutControls(((RectTransform)_bar.parent).rect.size);
            ShowState(_guideState, ShowGuide);
            ShowState(_autoState, _game.Automatic);
            _undo.interactable = _game.CanUndo;
            _over.interactable = _under.interactable = !_game.Automatic && _game.Crossings.Count < 4;
            Tint(_over, _game.SelectedOver == true);
            Tint(_under, _game.SelectedOver == false);
            _status.color = _game.HasError ? new Color32(164, 41, 29, 255) : Ink;
            _status.text = _game.HasError ? (_game.Waiting ? "Попробуй ещё раз" : "Не та ветвь")
                : _game.Waiting ? "Провести конец…"
                : _game.SelectedOver.HasValue ? (_game.SelectedOver.Value ? "Следующий проход над верёвкой" : "Следующий проход под верёвкой")
                : _game.Crossings.Count == 4 ? "Вытяни конец вправо"
                : _game.Automatic ? "Слой выбирается автоматически" : "Можно выбрать заранее";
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
        private void DrawRange(LineRenderer line, float center, float half)
        {
            _buffer.Clear();
            float from = center - half, to = center + half;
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
