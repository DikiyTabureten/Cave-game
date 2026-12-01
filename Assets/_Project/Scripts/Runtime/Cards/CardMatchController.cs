using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static CaveGame.UiFactory;

namespace CaveGame.Cards
{
    /// <summary>
    /// Экран «Карточки», раунд «Узнай узел»: слева картинки узлов, справа названия. Живёт в сцене главного меню
    /// поверх него; интерфейс собирается кодом при первом открытии. Пары проверяет <see cref="CardRound"/>,
    /// здесь — только нажатия, анимации и экран итога.
    /// </summary>
    public class CardMatchController : MonoBehaviour
    {
        // Выше холста меню: экран закрывает его целиком.
        private const int CanvasSortingOrder = 10;
        private const float HeaderButtonWidth = 240f;

        [SerializeField] private KnotCardCatalog catalog;
        [SerializeField] private CardModeSettings settings;
        [SerializeField] private KnotVisualSettings visuals = new KnotVisualSettings();
        [SerializeField] private ArtStyleSettings artStyle;

        private readonly System.Random _random = new System.Random();
        private readonly List<CardView> _left = new List<CardView>();
        private readonly List<CardView> _right = new List<CardView>();
        private readonly Dictionary<CardView, Coroutine> _animations = new Dictionary<CardView, Coroutine>();

        private GameObject _canvas;
        private RectTransform _safeArea;
        private RectTransform _table;
        private Text _counter;
        private Text _message;
        private GameObject _summary;
        private Text _summaryMistakes;
        private Text _summaryConfusions;
        private Vector2 _laidOutFor;

        // Шрифты из настроек графики; null — встроенный (тогда заголовки и счётчики полужирные, как раньше).
        private Font HeadingFont => ArtStyleSettings.Heading(artStyle);
        private Font BodyFont => ArtStyleSettings.Body(artStyle);
        private Font ButtonFont => ArtStyleSettings.Button(artStyle);
        private FontStyle HeadingStyle => HeadingFont != null ? FontStyle.Normal : FontStyle.Bold;
        private FontStyle BodyBoldStyle => BodyFont != null ? FontStyle.Normal : FontStyle.Bold;

        private CardRound _round;
        // Пока качаются карточки после ошибки, нажатия не принимаются: игрок видит, какая пара была неверной.
        private float _lockedUntil;

        public bool IsOpen => _canvas != null && _canvas.activeSelf;

        public event Action Closed;

        public void Open()
        {
            if (_canvas == null) BuildUi();
            _canvas.SetActive(true);
            StartRound();
        }

        public void Close()
        {
            StopAllCoroutines();
            _animations.Clear();
            if (_canvas != null) _canvas.SetActive(false);
            Closed?.Invoke();
        }

        private void Update()
        {
            if (!IsOpen) return;
            // Окно или телефон повернули: раскладка пересчитывается, карточки встают на новые места.
            if (_safeArea.rect.size != _laidOutFor) LayoutTable();
        }

        private void BuildUi()
        {
            _safeArea = CreateCanvas(transform, "CardsUI");
            _canvas = _safeArea.parent.gameObject;
            _canvas.GetComponent<Canvas>().sortingOrder = CanvasSortingOrder;

            // Непрозрачный фон на весь экран, в том числе под вырезами: меню под ним не видно и не нажимается.
            var background = CreateImage(_canvas.transform, "Background", visuals.backgroundColor);
            Stretch(background.rectTransform);
            background.transform.SetAsFirstSibling();

            var menu = CreateButton(_safeArea, "Menu", CardTexts.MenuButton, 40, Close, ButtonFont);
            Place((RectTransform)menu.transform, new Vector2(0f, 1f), new Vector2(CardTableLayout.SideMargin, -40f),
                new Vector2(HeaderButtonWidth, MinButtonHeight));

            var title = CreateText(_safeArea, "Title", CardTexts.RoundTitle, 72, HeadingStyle, visuals.ropeColor,
                TextAnchor.MiddleCenter, HeadingFont);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.offsetMin = new Vector2(CardTableLayout.SideMargin + HeaderButtonWidth, -160f);
            title.rectTransform.offsetMax = new Vector2(-(CardTableLayout.SideMargin + HeaderButtonWidth), -40f);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 36;
            title.resizeTextMaxSize = 72;

            _counter = CreateText(_safeArea, "Mistakes", CardTexts.MistakeCounter(0), 40, BodyBoldStyle, MutedTextColor,
                TextAnchor.MiddleRight, BodyFont);
            Place(_counter.rectTransform, new Vector2(1f, 1f),
                new Vector2(-(CardTableLayout.SideMargin + HeaderButtonWidth), -40f), new Vector2(HeaderButtonWidth, MinButtonHeight));

            _table = new GameObject("Table", typeof(RectTransform)).GetComponent<RectTransform>();
            _table.SetParent(_safeArea, false);
            _table.anchorMin = Vector2.zero;
            _table.anchorMax = Vector2.one;
            _table.offsetMin = new Vector2(CardTableLayout.SideMargin, CardTableLayout.BottomMargin);
            _table.offsetMax = new Vector2(-CardTableLayout.SideMargin, -CardTableLayout.HeaderHeight);

            _message = CreateText(_table, "Message", "", 40, FontStyle.Normal, MutedTextColor, TextAnchor.MiddleCenter,
                BodyFont);
            Stretch(_message.rectTransform);

            BuildSummary();

            // Холст создан со стандартными настройками масштаба, а нужные выставлены позже: при включении
            // в Open() CanvasScaler сразу применит их, и первая раскладка посчитается уже в единицах 1920×1080.
            _canvas.SetActive(false);
        }

        private void BuildSummary()
        {
            var panel = CreateImage(_safeArea, "Summary", visuals.backgroundColor);
            Stretch(panel.rectTransform);
            _summary = panel.gameObject;

            var box = new GameObject("Box", typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(panel.transform, false);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(860f, 760f);

            var title = CreateText(box, "Title", CardTexts.SummaryTitle, 72, HeadingStyle, visuals.ropeColor,
                TextAnchor.MiddleCenter, HeadingFont);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(-430f, 0f), new Vector2(860f, 110f));

            _summaryMistakes = CreateText(box, "Mistakes", "", 48, BodyBoldStyle, TextColor, TextAnchor.MiddleCenter,
                BodyFont);
            Place(_summaryMistakes.rectTransform, new Vector2(0.5f, 1f), new Vector2(-430f, -130f), new Vector2(860f, 70f));

            _summaryConfusions = CreateText(box, "Confusions", "", 40, FontStyle.Normal, MutedTextColor,
                TextAnchor.MiddleCenter, BodyFont);
            Place(_summaryConfusions.rectTransform, new Vector2(0.5f, 1f), new Vector2(-430f, -220f), new Vector2(860f, 200f));

            var again = CreateButton(box, "Again", CardTexts.AgainButton, 44, StartRound, ButtonFont);
            Place((RectTransform)again.transform, new Vector2(0.5f, 1f), new Vector2(-418f, -470f),
                new Vector2(406f, MinButtonHeight));
            var menu = CreateButton(box, "Menu", CardTexts.MenuButton, 44, PanelColor, Close, ButtonFont);
            Place((RectTransform)menu.transform, new Vector2(0.5f, 1f), new Vector2(12f, -470f),
                new Vector2(406f, MinButtonHeight));

            _summary.SetActive(false);
        }

        private void StartRound()
        {
            StopAllCoroutines();
            _animations.Clear();
            _lockedUntil = 0f;
            _summary.SetActive(false);
            ClearTable();

            try
            {
                if (catalog == null || settings == null)
                {
                    throw new InvalidOperationException("Не назначены каталог карточек или настройки режима. " +
                                                        "Пересоберите сцены через Tools/Cave Game/Build All Scenes.");
                }
                _round = CardRoundBuilder.Build(catalog.entries, settings.PairCount, _random);
            }
            catch (Exception e) when (e is InvalidOperationException || e is ArgumentException)
            {
                Debug.LogError($"Карточки: {e.Message}", this);
                _round = null;
                _message.text = "Не получилось собрать раунд: в каталоге мало узлов с картинками.";
                _counter.text = "";
                return;
            }

            _message.text = "";
            Color select = visuals.gripColor;
            for (int i = 0; i < _round.Left.Count; i++)
            {
                _left.Add(new CardView(_table, new CardRef(CardColumn.Left, i), _round.Left[i], select, OnCardClicked, BodyFont));
            }
            for (int i = 0; i < _round.Right.Count; i++)
            {
                _right.Add(new CardView(_table, new CardRef(CardColumn.Right, i), _round.Right[i], select, OnCardClicked, BodyFont));
            }
            RefreshCounter();
            LayoutTable();
        }

        private void ClearTable()
        {
            foreach (var view in _left) Destroy(view.Root.gameObject);
            foreach (var view in _right) Destroy(view.Root.gameObject);
            _left.Clear();
            _right.Clear();
        }

        private void LayoutTable()
        {
            _laidOutFor = _safeArea.rect.size;
            int rows = Mathf.Max(_left.Count, 1);
            var layout = CardTableLayout.Compute(_table.rect.size, rows);
            for (int i = 0; i < _left.Count; i++) _left[i].Place(layout.CardCenter(CardColumn.Left, i), layout.CardSize);
            for (int i = 0; i < _right.Count; i++) _right[i].Place(layout.CardCenter(CardColumn.Right, i), layout.CardSize);
            // Выделенная карточка остаётся выделенной и после пересчёта.
            foreach (var view in AllViews())
            {
                if (_animations.ContainsKey(view) || !view.Root.gameObject.activeSelf) continue;
                if (_round != null && _round.Selected.HasValue && _round.Selected.Value.Equals(view.Ref)) view.ShowSelected();
                else view.ShowNormal();
            }
        }

        private IEnumerable<CardView> AllViews()
        {
            foreach (var view in _left) yield return view;
            foreach (var view in _right) yield return view;
        }

        private CardView ViewOf(CardRef card) => card.Column == CardColumn.Left ? _left[card.Index] : _right[card.Index];

        private void OnCardClicked(CardRef card)
        {
            if (_round == null || Time.unscaledTime < _lockedUntil) return;

            var outcome = _round.Select(card.Column, card.Index);
            switch (outcome.Result)
            {
                case CardSelectResult.Selected:
                    ViewOf(outcome.Pressed).ShowSelected();
                    break;
                case CardSelectResult.Deselected:
                    ViewOf(outcome.Pressed).ShowNormal();
                    break;
                case CardSelectResult.Moved:
                    ViewOf(outcome.Previous.Value).ShowNormal();
                    ViewOf(outcome.Pressed).ShowSelected();
                    break;
                case CardSelectResult.Match:
                case CardSelectResult.RoundComplete:
                    Animate(ViewOf(outcome.Previous.Value), MatchAnimation);
                    Animate(ViewOf(outcome.Pressed), MatchAnimation);
                    if (outcome.Result == CardSelectResult.RoundComplete) StartCoroutine(ShowSummaryLater());
                    break;
                case CardSelectResult.Mismatch:
                    _lockedUntil = Time.unscaledTime + Mathf.Max(settings.highlightDuration, settings.shakeDuration);
                    Animate(ViewOf(outcome.Previous.Value), MismatchAnimation);
                    Animate(ViewOf(outcome.Pressed), MismatchAnimation);
                    RefreshCounter();
                    break;
            }
        }

        private void RefreshCounter()
        {
            _counter.text = CardTexts.MistakeCounter(_round != null ? _round.MistakeCount : 0);
        }

        private void Animate(CardView view, Func<CardView, IEnumerator> animation)
        {
            if (_animations.TryGetValue(view, out var running) && running != null) StopCoroutine(running);
            _animations[view] = StartCoroutine(Run(view, animation(view)));
        }

        private IEnumerator Run(CardView view, IEnumerator animation)
        {
            yield return animation;
            _animations.Remove(view);
        }

        /// <summary>Верно: зелёная подсветка, затем карточка тает. Место на столе остаётся пустым.</summary>
        private IEnumerator MatchAnimation(CardView view)
        {
            view.ShowNormal();
            view.ShowHighlight(CardView.MatchColor);
            yield return Wait(settings.highlightDuration);

            for (float t = 0f; t < settings.fadeDuration; t += Time.unscaledDeltaTime)
            {
                view.SetVanish(t / settings.fadeDuration);
                yield return null;
            }
            view.Hide();
        }

        /// <summary>Неверно: красная подсветка и короткое покачивание, затем обычный вид.</summary>
        private IEnumerator MismatchAnimation(CardView view)
        {
            view.ShowNormal();
            view.ShowHighlight(visuals.errorColor);
            float amplitude = settings.shakeStrength * view.Root.sizeDelta.x;
            float duration = Mathf.Max(settings.shakeDuration, settings.highlightDuration);
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float shake = t < settings.shakeDuration
                    ? Mathf.Sin(t / settings.shakeDuration * Mathf.PI * 6f) * (1f - t / settings.shakeDuration)
                    : 0f;
                view.SetOffset(shake * amplitude);
                yield return null;
            }
            view.ResetFrameColor(visuals.gripColor);
            view.ShowNormal();
        }

        private IEnumerator ShowSummaryLater()
        {
            yield return Wait(settings.highlightDuration + settings.fadeDuration + 0.15f);

            var summary = _round.Summarize();
            _summaryMistakes.text = summary.MistakeCount == 0 ? CardTexts.NoMistakes : CardTexts.Mistakes(summary.MistakeCount);
            _summaryConfusions.text = summary.MistakeCount == 0 ? "" : CardTexts.Confusions(_round, summary);
            _summary.SetActive(true);
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }
    }
}
