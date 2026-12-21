using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static CaveGame.UiFactory;

namespace CaveGame
{
    internal sealed class ReviewNotes
    {
        private static readonly Color Red = new Color32(163, 33, 27, 255);
        private static readonly Color Paper = new Color32(255, 246, 216, 255);
        private readonly RectTransform _root, _echo, _ring;
        private float _radius;
        private readonly Text _comment;
        private readonly FreeKnotSession _game;
        private readonly Transform _world;
        private readonly List<Vector2> _rope = new List<Vector2>();
        private readonly List<Rect> _occupied = new List<Rect>();
        private readonly List<int> _wrong = new List<int>();
        private readonly Note[] _notes = new Note[ReviewLayout.Limit];
        private int _focus = -1, _left;
        private Rect _sheet, _hint;
        private readonly Font _font;

        private sealed class Note
        {
            public RectTransform Badge;
            public Text Number, Caption;
            public ReviewShape Disc;
            public ReviewArrow Arrow;
            public int Index;
        }

        public ReviewNotes(RectTransform canvas, Transform world, FreeKnotSession game)
        {
            _game = game;
            _world = world;
            _font = Resources.Load<Font>("Caveat");
            _root = Child(canvas, "ReviewNotes");
            Stretch(_root);
            for (int i = 0; i < _notes.Length; i++) _notes[i] = MakeNote();
            var ring = Child(_root, "ReviewRing").gameObject.AddComponent<ReviewShape>();
            ring.Kind = ReviewShape.Shape.Ring;
            ring.raycastTarget = false;
            ring.color = new Color32(185, 21, 44, 255);
            _ring = ring.rectTransform;
            var paper = Child(_root, "EchoNote").gameObject.AddComponent<ReviewShape>();
            paper.Kind = ReviewShape.Shape.Paper;
            paper.color = Paper;
            paper.raycastTarget = false;
            _echo = paper.rectTransform;
            _echo.sizeDelta = new Vector2(365, 136);
            _echo.localRotation = Quaternion.Euler(0, 0, 3);
            paper.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(4, -7);
            var portrait = Child(_echo, "Echo").gameObject.AddComponent<ReviewShape>();
            portrait.Kind = ReviewShape.Shape.Echo;
            portrait.raycastTarget = false;
            Place(portrait.rectTransform, Vector2.up, new Vector2(8, -10), Vector2.one * 115);
            _comment = CreateText(_echo, "Comment", "", 36, FontStyle.Bold, new Color32(36, 57, 78, 255),
                TextAnchor.MiddleCenter, _font);
            Place(_comment.rectTransform, Vector2.up, new Vector2(121, -5), new Vector2(229, 126));
        }

        private static RectTransform Child(Transform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private Note MakeNote()
        {
            var note = new Note();
            note.Arrow = Child(_root, "ReviewArrow").gameObject.AddComponent<ReviewArrow>();
            Stretch(note.Arrow.rectTransform);
            note.Arrow.color = Red;
            note.Arrow.raycastTarget = false;
            note.Badge = Child(_root, "ErrorBadge");
            note.Badge.sizeDelta = Vector2.one * 76;
            var border = note.Badge.gameObject.AddComponent<ReviewShape>();
            border.color = Red;
            var button = note.Badge.gameObject.AddComponent<Button>();
            button.targetGraphic = border;
            button.onClick.AddListener(() =>
            {
                if (_game.Reviewing && _game.IsWrong(note.Index))
                    _game.FocusAt(_game.Crossings[note.Index].Position);
            });
            note.Disc = Child(note.Badge, "Fill").gameObject.AddComponent<ReviewShape>();
            note.Disc.rectTransform.sizeDelta = Vector2.one * 66;
            note.Disc.raycastTarget = false;
            note.Number = CreateText(note.Badge, "Number", "", 42, FontStyle.Bold, Paper, TextAnchor.MiddleCenter, _font);
            Stretch(note.Number.rectTransform);
            note.Caption = CreateText(note.Badge, "Annotation", "", 36, FontStyle.Bold, Red, TextAnchor.MiddleCenter, _font);
            note.Caption.rectTransform.sizeDelta = new Vector2(220, 56);
            note.Caption.rectTransform.localRotation = Quaternion.Euler(0, 0, 4);
            var outline = note.Caption.gameObject.AddComponent<Outline>();
            outline.effectColor = Paper;
            outline.effectDistance = new Vector2(2, -2);
            return note;
        }

        public void Hide()
        {
            _focus = -1;
            _root.gameObject.SetActive(false);
        }

        public void Layout(Camera camera, Rect sheet, Rect[] panels, float radius)
        {
            _root.gameObject.SetActive(true);
            if (_focus == _game.Focus && _left == _game.ErrorsLeft && _sheet == sheet && _hint == panels[0]
                && Mathf.Approximately(_radius, radius)) return;
            _radius = radius;
            _focus = _game.Focus;
            _left = _game.ErrorsLeft;
            _sheet = sheet;
            _hint = panels[0];
            float scale = _root.lossyScale.x;
            Vector2 Local(Vector2 point) => _root.InverseTransformPoint(point);
            Vector2 Project(Vector2 point) => Local(camera.WorldToScreenPoint(_world.TransformPoint(point)));
            Rect Bounds(Rect r) => new Rect(Local(r.min), r.size / scale);
            var area = Bounds(sheet);
            _ring.anchoredPosition = Project(_game.Crossings[_focus].Position);
            _ring.sizeDelta = Vector2.one * (2 * radius / scale);
            _occupied.Clear();
            foreach (var panel in panels) _occupied.Add(Bounds(panel));
            _rope.Clear();
            for (int i = 0; i < _game.Points.Count; i += 4) _rope.Add(Project(_game.Points[i]));
            var other = _game.Return?.Lane ?? _game.Other;
            if (other != null)
                for (int i = 0; i < other.Count; i++) _rope.Add(Project(other[i]));
            foreach (var hit in _game.Crossings) _rope.Add(Project(hit.Position));

            _comment.text = _left == 1 ? "Остался один\nперехлёст!" : "Присмотрись\nк ветвям!";
            _echo.gameObject.SetActive(false);
            // Свободный угол страницы для реплики. Если лист заполнен, важнее сохранить видимость узла.
            foreach (var offset in new[] { new Vector2(214, 208), new Vector2(456, 102),
                new Vector2(214, 388), new Vector2(218, area.height - 254) })
            {
                var center = area.max - offset;
                var box = new Rect(center - new Vector2(196, 86), new Vector2(392, 172));
                if (!area.Contains(box.min) || !area.Contains(box.max) ||
                    _occupied.Exists(r => r.Overlaps(box)) || _rope.Exists(p => box.Contains(p))) continue;
                _echo.anchoredPosition = center;
                _echo.gameObject.SetActive(true);
                _occupied.Add(box);
                break;
            }

            _wrong.Clear();
            for (int i = 0; i < _game.Crossings.Count; i++)
                if (_game.IsWrong(i)) _wrong.Add(i);
            int used = 0;
            int start = ReviewLayout.Start(_wrong, _focus);
            for (int j = start; j < _wrong.Count && j < start + _notes.Length; j++)
            {
                int i = _wrong[j];
                Vector2 target = Project(_game.Crossings[i].Position);
                if (!ReviewLayout.TryPlace(target, area, _occupied, _rope, out var label)) continue;
                _occupied.Add(label);
                var note = _notes[used++];
                bool active = i == _focus;
                note.Index = i;
                note.Number.text = _game.ErrorNumber(i).ToString();
                note.Number.color = active ? Paper : Red;
                note.Disc.color = active ? Red : Paper;
                note.Caption.text = active ? "Проверь слой" : "Где верх?";
                float sign = label.center.y > target.y ? 1 : -1;
                var badge = label.center - Vector2.up * (sign * 25);
                note.Badge.anchoredPosition = badge;
                note.Caption.rectTransform.anchoredPosition = Vector2.up * (sign * 62);
                note.Arrow.Point(badge, target, active ? radius / scale + 9 : 18);
                note.Badge.gameObject.SetActive(true);
                note.Arrow.gameObject.SetActive(true);
            }
            for (; used < _notes.Length; used++)
            {
                _notes[used].Badge.gameObject.SetActive(false);
                _notes[used].Arrow.gameObject.SetActive(false);
            }
        }
    }
}
