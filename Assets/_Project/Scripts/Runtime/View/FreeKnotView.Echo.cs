using UnityEngine;
using UnityEngine.UI;
using static CaveGame.UiFactory;
using Step = CaveGame.EchoPractice.Action;

namespace CaveGame
{
    public sealed partial class FreeKnotView
    {
        private EchoPractice _echo;
        private Button _ask, _skip, _resume, _repeat;
        private RectTransform _lens, _endLine;
        private Text _echoCaption;
        private bool _help;
        private float _idle;
        private int _lastCount;
        private static readonly Color Amber = new Color32(255, 190, 72, 255);

        internal bool EchoBusy => _echo != null && (_echo.Locked || _help);

        internal void StartEcho(TraceStep trace, Font font)
        {
            _echo = new EchoPractice(_game, trace);
            ShowGuide = true;
            // Используем уже зарезервированные области команд и настроек.
            _ask = CreatePlainButton(_bar, "AskEcho", Ink, () =>
            {
                if (!_echo.Locked && !_game.Holding) _help = !_help;
            });
            Place((RectTransform)_ask.transform, Vector2.up, new Vector2(10, -10), new Vector2(270, 118));
            var face = new GameObject("Echo", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            face.transform.SetParent(_ask.transform, false);
            face.texture = Resources.Load<Texture2D>("BaseCamp");
            face.uvRect = new Rect(.70f, .52f, .134f, .44f);
            face.raycastTarget = false;
            Place(face.rectTransform, Vector2.up, Vector2.zero, new Vector2(68, 118));
            _echoCaption = CreateText(_ask.transform, "EchoCaption", "", 26, FontStyle.Normal,
                Color.white, TextAnchor.MiddleCenter, font);
            Place(_echoCaption.rectTransform, Vector2.up, new Vector2(73, 0), new Vector2(190, 118));

            _lens = CreateImage(_options, "Loupe", new Color32(255, 249, 220, 255)).rectTransform;
            Place(_lens, Vector2.up, new Vector2(5, -4), new Vector2(134, 130));
            Stroke(_lens, 128, 128, 0, Ink);
            Stroke(_lens, 116, 116, 0, new Color32(255, 239, 194, 255));
            Strand(0, new Color32(69, 173, 166, 255));
            _endLine = Strand(-72, new Color32(246, 139, 43, 255));

            _skip = CreateButton(_options, "SkipEcho", "Пропустить", 30, Ink, SkipEcho, font);
            _resume = CreateButton(_options, "EchoContinue", "Теперь я!", 30, Selected, _echo.Continue, font);
            foreach (var button in new[] { _skip, _resume })
                Place((RectTransform)button.transform, Vector2.up, new Vector2(150, -14), new Vector2(300, 110));
            _repeat = CreateButton(_options, "RepeatEcho", "Повторить «Вверх ногами»", 27, Blue, () =>
            {
                _help = false;
                _idle = 0;
                _echo.Replay();
                ShowGuide = true;
                SettingsChanged?.Invoke();
            }, font);
            Place((RectTransform)_repeat.transform, Vector2.up, new Vector2(10, -14), new Vector2(444, 110));
        }

        private RectTransform Strand(float angle, Color tint)
        {
            var edge = Stroke(_lens, 104, 29, angle, Ink);
            Stroke(edge, 98, 19, 0, tint);
            return edge;
        }

        private static RectTransform Stroke(RectTransform parent, float width, float height, float angle, Color tint)
        {
            var line = new GameObject("Stroke", typeof(RectTransform), typeof(CampMark)).GetComponent<CampMark>();
            line.transform.SetParent(parent, false);
            line.raycastTarget = false;
            line.color = tint;
            line.rectTransform.sizeDelta = new Vector2(width, height);
            line.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
            return line.rectTransform;
        }

        internal void TickEcho(float seconds) => _echo.Tick(seconds);

        internal void SkipEcho()
        {
            _help = false;
            _idle = 0;
            _echo.Skip();
        }

        private void Command(Step action)
        {
            _idle = 0;
            if (_echo != null) _echo.Act(action);
            else if (action == Step.Undo) _game.Undo();
            else _game.Choose(action == Step.Over);
        }

        private void RenderEcho(float seconds)
        {
            var step = _echo.Current;
            bool lesson = _echo.Locked;
            bool active = !_game.Reviewing && !_game.Failed && !_game.Completed;
            _ask.gameObject.SetActive(active);
            _status.gameObject.SetActive(!active);
            _lens.gameObject.SetActive(lesson);
            _skip.gameObject.SetActive(lesson && step != Step.Continue);
            _resume.gameObject.SetActive(step == Step.Continue);
            _repeat.gameObject.SetActive(_help);
            if (!active) return;

            if (_game.Holding || _lastCount != _game.Crossings.Count || EchoBusy) _idle = 0;
            else _idle += seconds;
            _lastCount = _game.Crossings.Count;
            _echoCaption.text = lesson ? "Вверх ногами" : _help ? "Понятно" : "Спросить Эхо";
            _ask.interactable = !lesson;
            if (!lesson && !_help && _game.SelectedOver.HasValue)
                _echoCaption.text = _game.SelectedOver.Value ? "Дальше над" : "Дальше под";
            _endLine.gameObject.SetActive(step != Step.Demo);
            // Фон и ободок остаются под обеими прядями.
            if (lesson) _endLine.SetSiblingIndex(step == Step.Under || step == Step.Continue ? 2 : 3);
            if (EchoBusy)
            {
                _over.interactable = step == Step.Over;
                _under.interactable = step == Step.Under;
                _undo.interactable = step == Step.Undo;
            }
            Highlight(_over, step == Step.Over, _game.SelectedOver == true ? Selected : Blue);
            Highlight(_under, step == Step.Under, _game.SelectedOver == false ? Selected : Blue);
            Highlight(_undo, step == Step.Undo, Ink);
        }

        private static void Highlight(Button button, bool lit, Color normal)
        {
            Color tint = lit ? Amber : normal;
            var colors = button.colors;
            if (colors.normalColor == tint) return;
            colors.normalColor = colors.selectedColor = tint;
            colors.highlightedColor = Color.Lerp(tint, Color.white, .15f);
            button.colors = colors;
            button.GetComponentInChildren<Text>().color = lit ? Ink : TextColor;
        }

        internal string EchoHint()
        {
            switch (_echo.Current)
            {
                case Step.Demo: return "Эхо — Вверх ногами! Следи за концом. Я покажу первую петлю.";
                case Step.Over: return "Эхо — В лупе оранжевый конец идёт поверх шнура. Нажми «Над».";
                case Step.Undo: return "Эхо — Погоди… Я же вверх ногами! Давай попробуем иначе. Нажми «Отменить».";
                case Step.Under: return "Эхо — Петля осталась. Теперь нажми «Под» и посмотри на оранжевый конец.";
                case Step.Continue: return "Эхо — Видишь, как он скрылся? Оба начала верны. Дальше веди сам по пунктиру.";
            }
            if (_game.Reviewing) return _game.Crossings[_game.Focus].Over
                ? "Эхо — Здесь конец сверху. Нажми «Под», чтобы исправить пересечение."
                : "Эхо — Здесь конец снизу. Нажми «Над», чтобы исправить пересечение.";
            if (_game.Completed || _game.Failed) return _game.Message;
            if (!_help && _game.HasError) return _game.Message;
            if (_help || _idle >= 10)
            {
                if (_game.Waiting)
                    return _game.Crossings.Count == 0 ? "Эхо — Начать можно сверху или снизу. Потом чередуй слои."
                        : "Эхо — В этой восьмёрке слои чередуются. Если передумал, нажми «Отменить».";
                if (!ShowGuide) return "Эхо — Можно включить пунктир. Для второй звезды выбирай все слои вручную.";
                return "Эхо — Возьми конец и веди по пунктиру. «Отменить» возвращает на один ход назад.";
            }
            if (_game.Waiting) return _game.Message;
            if (_game.CanFinishOnRelease) return "Эхо — Можно отпустить конец.";
            return _game.Crossings.Count switch
            {
                0 => "Эхо — Возьми конец и сделай петлю. На первом пересечении можно выбрать любой слой.",
                1 => "Эхо — Снова возьми конец и обведи шнур с другой стороны.",
                2 => "Эхо — Продень конец в первую петлю.",
                3 => "Эхо — Выведи конец из петли через последнее пересечение.",
                _ => "Эхо — Выведи хвост вправо и отпусти."
            };
        }
    }
}
