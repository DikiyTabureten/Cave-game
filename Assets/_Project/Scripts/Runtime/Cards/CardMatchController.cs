using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using static CaveGame.UiFactory;

namespace CaveGame.Cards
{
    /// <summary>Выбор режима, карточки и итоги на странице блокнота.</summary>
    public class CardMatchController : MonoBehaviour
    {
        // Выше холста меню: экран закрывает его целиком.
        private const int CanvasSortingOrder = 10;
        private const float CounterHeight = 58f;

        [SerializeField] private KnotCardCatalog catalog;
        [SerializeField] private CardModeSettings settings;
        [SerializeField] private KnotVisualSettings visuals = new KnotVisualSettings();
        [SerializeField] private ArtStyleSettings artStyle;

        internal KnotCardCatalog Catalog => catalog;
        internal ArtStyleSettings Art => artStyle;

        private readonly System.Random _random = new System.Random();
        private readonly List<CardView> _left = new List<CardView>();
        private readonly List<CardView> _right = new List<CardView>();
        private readonly Dictionary<CardView, Coroutine> _animations = new Dictionary<CardView, Coroutine>();

        private ArtStyleSettings _art;
        private GameObject _canvas;
        private RectTransform _safeArea;
        private RectTransform _grid;
        private Text _mistakes;
        private Text _pairs;
        private Text _message;
        private GameObject _summary;
        private Text _summaryMistakes;
        private Text _summaryConfusions;
        private Vector2 _laidOutFor;

        // Шрифты из настроек графики; null — встроенный (тогда заголовки полужирные, как раньше).
        private Font HeadingFont => ArtStyleSettings.Heading(artStyle);
        private Font BodyFont => ArtStyleSettings.Body(artStyle);
        private Font ButtonFont => ArtStyleSettings.Button(artStyle);
        private Font NotebookFont => ButtonFont != null ? ButtonFont : BodyFont;
        private FontStyle HeadingStyle => HeadingFont != null ? FontStyle.Normal : FontStyle.Bold;
        private CardArtStyle Style => _art.cards;

        private enum Mode { Menu, Match, Memory, Situation }
        private Mode _mode;
        private Text _title, _task, _backLabel;
        private RectTransform _underline;
        private static SituationDeck _deck = new SituationDeck();
        private SituationRound _situation;
        private Text _question;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetDeck() => _deck = new SituationDeck();
        private CardRound _round;
        // Пока идёт «неверно» (штамп и покачивание), нажатия не принимаются: игрок видит, какая пара была неверной.
        private float _lockedUntil;

        public bool IsOpen => _canvas != null && _canvas.activeSelf;

        public event Action Closed;

        public void Open()
        {
            if (_canvas == null) BuildUi();
            _canvas.SetActive(true);
            ShowModes();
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
            // Окно или телефон повернули: сетка и шапка пересчитываются.
            if (_safeArea.rect.size != _laidOutFor) LayoutScreen();
        }

        private Color Ink(float alpha)
        {
            var c = Style.ink;
            c.a *= alpha;
            return c;
        }

        private void BuildUi()
        {
            // Без ассета настроек — стиль по умолчанию, вместо спрайтов простые прямоугольники.
            _art = artStyle != null ? artStyle : ScriptableObject.CreateInstance<ArtStyleSettings>();

            _safeArea = CreateCanvas(transform, "CardsUI");
            _canvas = _safeArea.parent.gameObject;
            _canvas.GetComponent<Canvas>().sortingOrder = CanvasSortingOrder;

            BuildBackground();
            BuildHeader();

            _grid = new GameObject("Grid", typeof(RectTransform)).GetComponent<RectTransform>();
            _grid.SetParent(_safeArea, false);
            _grid.anchorMin = _grid.anchorMax = new Vector2(0f, 1f);
            _grid.pivot = new Vector2(0f, 1f);

            _message = CreateText(_safeArea, "Message", "", Style.cardTextSize, FontStyle.Normal, Ink(1f),
                TextAnchor.MiddleCenter, BodyFont);
            Stretch(_message.rectTransform);

            BuildSummary();

            // Холст создан со стандартными настройками масштаба, а нужные выставлены позже: при включении
            // в Open() CanvasScaler сразу применит их, и первая раскладка посчитается уже в единицах 1920×1080.
            _canvas.SetActive(false);
        }

        /// <summary>
        /// Страница блокнота на весь экран, в том числе под вырезами: закрывает кадр целиком (cover), лишнее по краям
        /// обрезается. Ловит нажатия, чтобы меню под экраном не нажималось.
        /// </summary>
        private void BuildBackground()
        {
            var sprite = _art.cardsBackground;
            var background = CreateImage(_canvas.transform, "Background", sprite != null ? Color.white : visuals.backgroundColor);
            background.sprite = sprite;
            background.transform.SetAsFirstSibling();
            var rect = background.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.anchoredPosition = Vector2.zero;
            if (sprite == null)
            {
                Stretch(rect);
                return;
            }
            var fitter = background.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
        }

        private Text CreateCounter(string name)
        {
            var tape = CreateImage(_safeArea, name + "Tape", Color.white);
            tape.sprite = _art.hud?.tape;
            tape.raycastTarget = false;
            var label = CreateText(tape.transform, name, "", Style.counterSize, FontStyle.Normal,
                Ink(Style.counterAlpha), TextAnchor.MiddleCenter, NotebookFont);
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(14, 0);
            label.rectTransform.offsetMax = new Vector2(-14, 0);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Style.cardTextMinSize;
            label.resizeTextMaxSize = Style.counterSize;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        private void BuildHeader()
        {
            var style = Style;
            var menu = CreateAction(_safeArea, "Menu", CardTexts.MenuButton, Back);
            _backLabel = menu.GetComponentInChildren<Text>(true);
            Place(menu, new Vector2(0f, 1f), new Vector2(style.menuButtonPosition.x, -style.menuButtonPosition.y),
                style.menuButtonSize);

            var title = CreateText(_safeArea, "Title", CardTexts.RoundTitle, style.titleSize, HeadingStyle, Ink(1f),
                TextAnchor.MiddleCenter, HeadingFont);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(-480f, -style.titleTop), new Vector2(960f, 80f));
            _title = title;
            title.horizontalOverflow = HorizontalWrapMode.Overflow;

            var underline = new GameObject("Underline", typeof(RectTransform), typeof(CanvasRenderer), typeof(InkUnderline)).GetComponent<InkUnderline>();
            underline.transform.SetParent(_safeArea, false);
            _underline = underline.rectTransform;
            underline.raycastTarget = false;
            underline.color = style.underline;
            underline.Configure(style.underlineThickness, style.underlineWobble);
            float width = title.preferredWidth * style.underlineWidthFactor;
            float height = style.underlineThickness + 4f * style.underlineWobble;
            Place(underline.rectTransform, new Vector2(0.5f, 1f), new Vector2(-width * 0.5f, -(style.underlineY - height * 0.5f)),
                new Vector2(width, height));

            var task = CreateText(_safeArea, "Task", CardTexts.RoundTask, style.subtitleSize, FontStyle.Normal,
                Ink(style.subtitleAlpha), TextAnchor.MiddleCenter, NotebookFont);
            _task = task;
            Place(task.rectTransform, new Vector2(0.5f, 1f), new Vector2(-480f, -style.subtitleTop), new Vector2(960f, 40f));
            var rim = task.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color32(255, 247, 204, 210);
            rim.effectDistance = new Vector2(1.5f, -1.5f);

            _mistakes = CreateCounter("Mistakes");
            _pairs = CreateCounter("Pairs");
        }

        private void BuildSummary()
        {
            var style = Style;
            // Прозрачная панель на весь экран: ловит нажатия мимо карточки итога.
            var panel = CreateImage(_safeArea, "Summary", Color.clear);
            Stretch(panel.rectTransform);
            _summary = panel.gameObject;

            var box = CreateCardBack(panel.rectTransform, "Box", _art.cardIdle);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            box.anchoredPosition = new Vector2(0f, -40f);
            box.sizeDelta = style.summaryCardSize;
            float w = style.summaryCardSize.x;

            var title = CreateText(box, "Title", CardTexts.SummaryTitle, style.titleSize, HeadingStyle, Ink(1f),
                TextAnchor.MiddleCenter, HeadingFont);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(-w * 0.5f, -40f), new Vector2(w, 80f));

            _summaryMistakes = CreateText(box, "Mistakes", "", style.summaryTextSize, FontStyle.Normal, Ink(1f),
                TextAnchor.MiddleCenter, BodyFont);
            Place(_summaryMistakes.rectTransform, new Vector2(0.5f, 1f), new Vector2(-w * 0.5f, -130f), new Vector2(w, 56f));

            _summaryConfusions = CreateText(box, "Confusions", "", style.cardTextSize, FontStyle.Normal,
                Ink(style.subtitleAlpha), TextAnchor.MiddleCenter, BodyFont);
            Place(_summaryConfusions.rectTransform, new Vector2(0.5f, 1f), new Vector2(-w * 0.5f + 40f, -196f),
                new Vector2(w - 80f, 150f));

            var button = style.summaryButtonSize;
            float gap = 40f;
            var again = CreateAction(box, "Again", CardTexts.AgainButton, StartRound, true);
            Place(again, new Vector2(0.5f, 0f), new Vector2(-button.x - gap * 0.5f, button.y + 50f), button);
            var menu = CreateAction(box, "Menu", "К режимам", ShowModes);
            Place(menu, new Vector2(0.5f, 0f), new Vector2(gap * 0.5f, button.y + 50f), button);

            _summary.SetActive(false);
        }

        /// <summary>
        /// Фон-карточка (9-slice) за прямоугольником <paramref name="parent"/>-ребёнка: возвращает прямоугольник самой
        /// карточки, спрайт с тенью выходит за него на поля из стиля.
        /// </summary>
        private RectTransform CreateCardBack(RectTransform parent, string name, Sprite sprite)
        {
            var root = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            var image = CreateImage(root, "Back", sprite != null ? Color.white : ButtonColor);
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            Stretch(image.rectTransform);
            if (sprite != null) SetSpriteInset(image.rectTransform);
            return root;
        }

        private void SetSpriteInset(RectTransform rect)
        {
            var inset = Style.spriteInset; // слева, сверху, справа, снизу
            rect.offsetMin = new Vector2(-inset.x, -inset.w);
            rect.offsetMax = new Vector2(inset.z, inset.y);
        }

        /// <summary>
        /// Кнопка-карточка: card_idle, при наведении и нажатии — card_selected. Нажимается сама карточка, без тени.
        /// </summary>
        private RectTransform CreateAction(Transform parent, string name, string label, Action onClick, bool primary = false)
        {
            return (RectTransform)CreateButton(parent, name, label, Style.buttonSize,
                primary ? Gold : ButtonColor, onClick, ButtonFont).transform;
        }

        private RectTransform CreateCardButton(Transform parent, string name, string label, Action onClick)
        {
            var root = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(parent, false);

            var back = CreateImage(root, "Back", _art.cardIdle != null ? Color.white : ButtonColor);
            back.sprite = _art.cardIdle;
            back.type = Image.Type.Sliced;
            back.raycastTarget = false;
            Stretch(back.rectTransform);
            if (_art.cardIdle != null) SetSpriteInset(back.rectTransform);

            var hit = CreateImage(root, "Hit", Color.clear);
            Stretch(hit.rectTransform);
            var button = hit.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            if (_art.cardIdle != null && _art.cardSelected != null)
            {
                button.transition = Selectable.Transition.SpriteSwap;
                var sprites = button.spriteState;
                sprites.highlightedSprite = _art.cardSelected;
                sprites.pressedSprite = _art.cardSelected;
                // После нажатия кнопка остаётся «выбранной» в EventSystem — пусть при этом выглядит обычной.
                sprites.selectedSprite = _art.cardIdle;
                sprites.disabledSprite = _art.cardIdle;
                button.spriteState = sprites;
            }
            button.onClick.AddListener(() => onClick());

            var text = CreateText(root, "Label", label, Style.buttonSize, ButtonFont != null ? FontStyle.Normal : FontStyle.Bold,
                Ink(1f), TextAnchor.MiddleCenter, ButtonFont);
            Stretch(text.rectTransform);
            return root;
        }

        private void Back()
        {
            if (_mode == Mode.Menu) Close();
            else ShowModes();
        }

        private void ShowModes()
        {
            _mode = Mode.Menu;
            ResetTable("Карточки", "Выбери режим");
            ModeButton(Mode.Match, CardTexts.RoundTitle, "Соедини рисунки с названиями", 0);
            ModeButton(Mode.Memory, "Найди пару", "Запомни, где лежат парные карточки", 1);
            ModeButton(Mode.Situation, "Выбери узел", "Реши задачу и завяжи узел", 2);
            LayoutScreen();
        }

        private void ModeButton(Mode mode, string title, string hint, int row)
        {
            var button = CreateAction(_grid, mode.ToString(), title, () =>
            {
                _mode = mode;
                StartRound();
            });
            var heading = button.GetComponentInChildren<Text>();
            heading.font = HeadingFont != null ? HeadingFont : heading.font;
            heading.fontSize = heading.resizeTextMaxSize = 36;
            heading.rectTransform.anchorMin = new Vector2(0, .42f);
            heading.alignment = TextAnchor.LowerCenter;

            var description = CreateText(button, "Hint", hint, Style.buttonSize, FontStyle.Normal,
                MutedTextColor, TextAnchor.UpperCenter, BodyFont);
            Stretch(description.rectTransform);
            description.rectTransform.anchorMax = new Vector2(1, .4f);

            float width = CardGridLayout.NaturalGridSize(3, Style).x;
            Place(button, new Vector2(0f, 1f), new Vector2(width * .1f, -row * Style.rowPitch),
                new Vector2(width * .8f, Style.cardSize.y));
        }

        private void ResetTable(string title, string task)
        {
            _title.text = title;
            _task.color = Ink(Style.subtitleAlpha);
            _task.text = task;
            _backLabel.text = _mode == Mode.Menu ? CardTexts.MenuButton : "К режимам";
            float width = _title.preferredWidth * Style.underlineWidthFactor;
            _underline.sizeDelta = new Vector2(width, _underline.sizeDelta.y);
            _underline.anchoredPosition = new Vector2(-width * .5f, _underline.anchoredPosition.y);
            _mistakes.text = _pairs.text = _message.text = "";
            _mistakes.transform.parent.gameObject.SetActive(false);
            _pairs.transform.parent.gameObject.SetActive(false);
            _round = null;
            _situation = null;
            StopAllCoroutines();
            _animations.Clear();
            _lockedUntil = 0f;
            _summary.SetActive(false);
            _grid.gameObject.SetActive(true);
            foreach (Transform child in _grid)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            _left.Clear();
            _right.Clear();
        }

        private void StartRound()
        {
            if (_mode == Mode.Situation) ResetTable("Выбери узел", "Какой узел подойдёт для этой задачи?");
            else if (_mode == Mode.Memory) ResetTable("Найди пару", "Открой рисунок слева и его название справа");
            else ResetTable(CardTexts.RoundTitle, CardTexts.RoundTask);

            try
            {
                if (catalog == null || settings == null)
                {
                    throw new InvalidOperationException("Не назначены каталог карточек или настройки режима. " +
                                                        "Пересоберите сцены через Tools/Cave Game/Build All Scenes.");
                }
                if (_mode == Mode.Situation)
                {
                    BuildSituation();
                    return;
                }
                _round = CardRoundBuilder.Build(catalog.entries, settings.PairCount, _random);
                _round.MemoryMode = _mode == Mode.Memory;
            }
            catch (Exception e) when (e is InvalidOperationException || e is ArgumentException)
            {
                Debug.LogError($"Карточки: {e.Message}", this);
                _round = null;
                _message.text = "Не получилось собрать раунд: в каталоге мало узлов с картинками.";
                _mistakes.text = "";
                _pairs.text = "";
                return;
            }

            _message.text = "";
            for (int i = 0; i < _round.Left.Count; i++) _left.Add(CreateCard(CardColumn.Left, i, _round.Left[i]));
            for (int i = 0; i < _round.Right.Count; i++) _right.Add(CreateCard(CardColumn.Right, i, _round.Right[i]));
            RefreshCounters();
            LayoutScreen();
        }

        private CardView CreateCard(CardColumn column, int index, RoundCard card)
        {
            float tilt = CardMotion.RandomTilt(_random, Style.maxTilt);
            var view = new CardView(_grid, new CardRef(column, index), card, _art, tilt, OnCardClicked, BodyFont);
            // Места в сетке постоянные (в её координатах); на узком экране сетка уменьшается целиком.
            var topLeft = CardGridLayout.CardTopLeftInGrid(column, index, Style);
            view.Place(new Vector2(topLeft.x + Style.cardSize.x * 0.5f, -(topLeft.y + Style.cardSize.y * 0.5f)));
            view.ShowNormal();
            if (_round.MemoryMode) view.Cover(true);
            return view;
        }

        private static void PlaceSituation(RectTransform rect, Rect area) =>
            Place(rect, Vector2.up, new Vector2(area.x, -area.y), area.size);

        private void BuildSituation()
        {
            _situation = _deck.Deal(catalog.entries, _random);
            _mistakes.text = CardTexts.MistakeCounter(0);
            _mistakes.transform.parent.gameObject.SetActive(true);
            var paper = CreateImage(_grid, "QuestionPaper", new Color32(255, 247, 216, 226));
            paper.sprite = _art.hud?.pill;
            paper.type = Image.Type.Sliced;
            paper.raycastTarget = false;
            PlaceSituation(paper.rectTransform, SituationLayout.Question);
            _question = CreateText(_grid, "Question", _situation.Question, Style.summaryTextSize,
                FontStyle.Normal, Ink(1f), TextAnchor.MiddleCenter, NotebookFont);
            _question.resizeTextForBestFit = true;
            _question.resizeTextMinSize = Style.cardTextMinSize;
            _question.resizeTextMaxSize = Style.summaryTextSize;
            _question.verticalOverflow = VerticalWrapMode.Truncate;
            PlaceSituation(_question.rectTransform, SituationLayout.QuestionText);
            for (int i = 0; i < _situation.Options.Count; i++)
            {
                int index = i;
                var entry = _situation.Options[i];
                var button = CreateCardButton(_grid, "Option" + i, entry.Title, () => Choose(index));
                PlaceSituation(button, SituationLayout.Option(i));
                var label = button.GetComponentInChildren<Text>();
                label.resizeTextForBestFit = true;
                label.resizeTextMaxSize = Style.buttonSize;
                label.resizeTextMinSize = Style.cardTextMinSize;
                label.verticalOverflow = VerticalWrapMode.Truncate;
                PlaceSituation(label.rectTransform, SituationLayout.Label);
                var image = CreateImage(button, "Picture", Color.white);
                image.raycastTarget = false;
                image.sprite = entry.image;
                image.preserveAspect = true;
                PlaceSituation(image.rectTransform, SituationLayout.Picture);
            }
            LayoutScreen();
        }

        private void Choose(int index)
        {
            var result = _situation.Choose(index);
            if (result == CardSelectResult.Ignored) return;
            var option = _grid.Find("Option" + index);
            option.GetComponentInChildren<Button>().interactable = false;
            if (result == CardSelectResult.Mismatch)
            {
                option.gameObject.AddComponent<CanvasGroup>().alpha = .48f;
                _mistakes.text = CardTexts.MistakeCounter(_situation.MistakeCount);
                _task.color = ErrorInk;
                _task.text = "Попробуй ещё раз";
                return;
            }
            _task.color = SuccessInk;
            _task.text = "Верно! Теперь завяжи узел";
            _question.text = _situation.Explanation;
            option.GetComponentInChildren<Text>().text = "Верно! " + _situation.Answer.Title;
            var next = CreateAction(_grid, "Tie", "Завязать узел", () =>
            {
                KnotSelection.Select(new[] { _situation.Answer.knot }, 0, KnotMode.SelfCheck);
                SceneManager.LoadScene(SceneNames.KnotPrototype);
            }, true);
            PlaceSituation(next, SituationLayout.Tie);
        }

        private void LayoutScreen()
        {
            var screen = _safeArea.rect.size;
            _laidOutFor = screen;
            var style = Style;

            float inset = CardGridLayout.CounterInset(screen.x, style);
            var size = new Vector2(CardGridLayout.CounterWidth, CounterHeight);
            Place((RectTransform)_mistakes.transform.parent, Vector2.up, new Vector2(inset, -style.mistakesTop), size);
            Place((RectTransform)_pairs.transform.parent, Vector2.one, new Vector2(-inset - size.x, -style.pairsTop), size);

            if (_mode == Mode.Situation)
            {
                var situation = new SituationLayout(screen, style);
                _grid.anchoredPosition = new Vector2(situation.TopLeft.x, -situation.TopLeft.y);
                _grid.sizeDelta = SituationLayout.Size;
                _grid.localScale = new Vector3(situation.Scale, situation.Scale, 1f);
                return;
            }
            int rows = _mode == Mode.Menu ? 3 : Mathf.Max(_left.Count, 1);
            var layout = CardGridLayout.Compute(screen, rows, style);
            _grid.anchoredPosition = new Vector2(layout.GridTopLeft.x, -layout.GridTopLeft.y);
            _grid.sizeDelta = layout.GridSize;
            _grid.localScale = new Vector3(layout.Scale, layout.Scale, 1f);
        }

        private CardView ViewOf(CardRef card) => card.Column == CardColumn.Left ? _left[card.Index] : _right[card.Index];

        private void OnCardClicked(CardRef card)
        {
            if (_round == null || Time.unscaledTime < _lockedUntil) return;

            var outcome = _round.Select(card.Column, card.Index);
            if (_round.MemoryMode && outcome.Result != CardSelectResult.Ignored)
                ViewOf(card).Cover(false);
            switch (outcome.Result)
            {
                case CardSelectResult.Selected:
                    Animate(ViewOf(outcome.Pressed), v => SelectAnimation(v, true));
                    break;
                case CardSelectResult.Deselected:
                    Animate(ViewOf(outcome.Pressed), v => SelectAnimation(v, false));
                    break;
                case CardSelectResult.Moved:
                    Animate(ViewOf(outcome.Previous.Value), v => SelectAnimation(v, false));
                    Animate(ViewOf(outcome.Pressed), v => SelectAnimation(v, true));
                    break;
                case CardSelectResult.Match:
                case CardSelectResult.RoundComplete:
                    Animate(ViewOf(outcome.Previous.Value), MatchAnimation);
                    Animate(ViewOf(outcome.Pressed), MatchAnimation);
                    RefreshCounters();
                    if (outcome.Result == CardSelectResult.RoundComplete) StartCoroutine(ShowSummaryLater());
                    break;
                case CardSelectResult.Mismatch:
                    if (_round.MemoryMode)
                    {
                        RefreshCounters();
                        StartCoroutine(CoverLater(ViewOf(outcome.Previous.Value), ViewOf(card)));
                        break;
                    }
                    _lockedUntil = Time.unscaledTime + Style.MismatchDuration;
                    Animate(ViewOf(outcome.Previous.Value), MismatchAnimation);
                    Animate(ViewOf(outcome.Pressed), MismatchAnimation);
                    RefreshCounters();
                    break;
            }
        }

        private IEnumerator CoverLater(CardView first, CardView second)
        {
            foreach (var view in new[] { first, second })
            {
                if (_animations.TryGetValue(view, out var running)) StopCoroutine(running);
                _animations.Remove(view);
                view.ShowVerdict(false);
                view.SetStampScale(1f);
            }
            yield return Wait(.9f);
            first.Cover(true);
            second.Cover(true);
            _round.CoverMismatch();
        }

        private void RefreshCounters()
        {
            _mistakes.transform.parent.gameObject.SetActive(true);
            _pairs.transform.parent.gameObject.SetActive(true);
            int mistakes = _round != null ? _round.MistakeCount : 0;
            int total = _round != null ? _round.Left.Count : 0;
            int found = _round != null ? total - _round.RemainingPairs : 0;
            _mistakes.text = CardTexts.MistakeCounter(mistakes);
            _pairs.text = CardTexts.PairsCounter(found, total);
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

        /// <summary>Выделение и снятие выделения: плавный переход к card_selected и обратно.</summary>
        private IEnumerator SelectAnimation(CardView view, bool select)
        {
            float duration = Style.selectDuration;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = t / duration;
                view.SetSelected(select ? k : 1f - k);
                yield return null;
            }
            view.SetSelected(select ? 1f : 0f);
        }

        /// <summary>Верно: card_correct и штамп ✓, пауза, затем карточка тает. Место на столе остаётся пустым.</summary>
        private IEnumerator MatchAnimation(CardView view)
        {
            var style = Style;
            view.ShowNormal();
            view.ShowVerdict(true);
            yield return StampAnimation(view);
            if (_round.MemoryMode) yield break;
            yield return Wait(style.verdictHold);

            for (float t = 0f; t < style.fadeDuration; t += Time.unscaledDeltaTime)
            {
                view.SetFade(t / style.fadeDuration);
                yield return null;
            }
            view.Hide();
        }

        /// <summary>Неверно: card_wrong и штамп ✗, покачивание, пауза, затем обычный вид без штампа.</summary>
        private IEnumerator MismatchAnimation(CardView view)
        {
            var style = Style;
            view.ShowNormal();
            view.ShowVerdict(false);
            float duration = Mathf.Max(style.stampDuration, style.shakeDuration);
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                view.SetStampScale(CardMotion.StampScale(t, style.stampDuration, style.stampStartScale));
                view.SetShake(CardMotion.Shake(t, style.shakeDuration, style.shakeOscillations));
                yield return null;
            }
            view.SetStampScale(1f);
            view.SetShake(0f);
            yield return Wait(style.verdictHold);
            view.ShowNormal();
        }

        private IEnumerator StampAnimation(CardView view)
        {
            var style = Style;
            for (float t = 0f; t < style.stampDuration; t += Time.unscaledDeltaTime)
            {
                view.SetStampScale(CardMotion.StampScale(t, style.stampDuration, style.stampStartScale));
                yield return null;
            }
            view.SetStampScale(1f);
        }

        private IEnumerator ShowSummaryLater()
        {
            yield return Wait(Style.MatchDuration + 0.15f);

            var summary = _round.Summarize();
            _summaryMistakes.text = summary.MistakeCount == 0 ? CardTexts.NoMistakes : CardTexts.Mistakes(summary.MistakeCount);
            _summaryConfusions.text = summary.MistakeCount == 0 ? "" : CardTexts.Confusions(_round, summary);
            _grid.gameObject.SetActive(false);
            _summary.SetActive(true);
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }
    }
}
