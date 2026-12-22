using System;
using UnityEngine;
using UnityEngine.UI;
using static CaveGame.UiFactory;

namespace CaveGame
{
    /// <summary>
    /// Интерфейс сцены вязки, собирается кодом. Подсказка шага — вклеенная карточка со скотчем: название узла,
    /// плашка «Шаг N из M», текст шага; кнопка «Меню» — такая же карточка. Внизу — сообщение об ошибке,
    /// поверх — экран «Узел завязан!» с кнопками «Заново» и «Следующий узел» / «В меню».
    /// Раскладка карточек — <see cref="HudLayout"/>, вид — <see cref="HudStyle"/>. Анимации — в <see cref="Tick"/>:
    /// карточка неподвижна, новый текст шага «пишется» по буквам, плашка с числом шага «подпрыгивает».
    /// </summary>
    public sealed class KnotHud
    {
        private const float Margin = 60f;

        private readonly RectTransform _root;
        private readonly HudStyle _style;
        private readonly Vector4 _spriteInset;
        private readonly Font _titleFont;
        private readonly Font _pillFont;
        private readonly Font _bodyFont;

        private readonly RectTransform _hintCard;
        private readonly CanvasGroup _hintGroup;
        private readonly Text _title;
        private readonly RectTransform _pill;
        private readonly Text _pillText;
        private readonly Text _hint;
        private readonly RectTransform _menu;
        private readonly Text _deviation;
        private readonly GameObject _completion;
        private readonly string _fact;
        private readonly bool _camp;
        private Text _result;

        private Vector2 _laidOutFor = new Vector2(-1f, -1f);
        private bool _hasStep;
        /// <summary>Полный текст шага: в <see cref="_hint"/> во время печати лежит он же с прозрачным хвостом.</summary>
        private string _fullHint = "";
        private float _typeTime = -1f;
        private float _pillTime = -1f;

        internal RectTransform HintCard => _hintCard;
        internal RectTransform MenuCard => _menu;

        public event Action RestartRequested;
        public event Action NextRequested;
        public event Action MenuRequested;

        /// <param name="hasNextKnot">Есть ли в каталоге следующий узел: иначе на экране завершения кнопка «В меню».</param>
        /// <param name="art">Шрифты и спрайты карточек; null — встроенный шрифт и простые прямоугольники.</param>
        public KnotHud(Transform parent, KnotDefinition knot, KnotVisualSettings settings, bool hasNextKnot,
            ArtStyleSettings art = null, bool camp = false)
        {
            _camp = camp;
            _root = CreateCanvas(parent, "HUD");
            _style = art != null && art.hud != null ? art.hud : new HudStyle();
            _spriteInset = art != null && art.cards != null ? art.cards.spriteInset : Vector4.zero;
            _titleFont = ArtStyleSettings.Heading(art);
            _pillFont = ArtStyleSettings.Button(art);
            _bodyFont = ArtStyleSettings.Body(art);
            var cardIdle = art != null ? art.cardIdle : null;
            var cardSelected = art != null ? art.cardSelected : null;

            // Подсказка шага: карточка с центром-пивотом — так наклон и «вклеивание» идут от середины.
            var card = new GameObject("HintCard", typeof(RectTransform), typeof(CanvasGroup));
            card.transform.SetParent(_root, false);
            _hintCard = (RectTransform)card.transform;
            _hintCard.anchorMin = _hintCard.anchorMax = new Vector2(0f, 1f);
            _hintCard.pivot = new Vector2(0.5f, 0.5f);
            _hintGroup = card.GetComponent<CanvasGroup>();
            // Карточка не ловит касания: под ней можно взять верёвку, как и раньше под текстом.
            _hintGroup.blocksRaycasts = false;
            _hintGroup.interactable = false;

            CreateCardBack(_hintCard, "Back", cardIdle);

            var tape = CreateImage(_hintCard, "Tape", Color.white);
            tape.sprite = _style.tape;
            tape.raycastTarget = false;
            if (_style.tape == null) tape.color = new Color(1f, 1f, 1f, 0.45f);
            var tapeRect = tape.rectTransform;
            tapeRect.anchorMin = tapeRect.anchorMax = new Vector2(0.5f, 1f);
            tapeRect.pivot = new Vector2(0.5f, 0.5f);
            tapeRect.sizeDelta = _style.tapeSize;
            tapeRect.anchoredPosition = new Vector2(0f, _style.tapeSize.y * 0.5f - _style.tapeOverlap);
            tapeRect.localRotation = Quaternion.Euler(0f, 0f, _style.tapeRotation);

            _title = CreateText(_hintCard, "Title", knot.displayName, _style.titleSize,
                _titleFont != null ? FontStyle.Normal : FontStyle.Bold, _style.ink, TextAnchor.UpperLeft, _titleFont);

            var pill = CreateImage(_hintCard, "StepPill", _style.pillColor);
            pill.sprite = _style.pill;
            pill.type = Image.Type.Sliced;
            pill.raycastTarget = false;
            _pill = pill.rectTransform;
            _pill.anchorMin = _pill.anchorMax = new Vector2(0f, 1f);
            _pill.pivot = new Vector2(0.5f, 0.5f);
            _pillText = CreateText(_pill, "StepCounter", "", _style.pillTextSize,
                _pillFont != null ? FontStyle.Normal : FontStyle.Bold, _style.pillTextColor, TextAnchor.MiddleCenter,
                _pillFont);
            _pillText.horizontalOverflow = HorizontalWrapMode.Overflow;
            Stretch(_pillText.rectTransform);

            _hint = CreateText(_hintCard, "Hint", "", _style.hintTextSize, FontStyle.Normal, _style.ink,
                TextAnchor.UpperLeft, _bodyFont);
            _hint.lineSpacing = _style.hintLineSpacing;
            _hint.supportRichText = true; // печать прячет ещё не «написанный» хвост тегом <color>

            // Кнопка «Меню» — карточка: при наведении и нажатии card_selected.
            var menu = new GameObject("MenuButton", typeof(RectTransform));
            menu.transform.SetParent(_root, false);
            _menu = (RectTransform)menu.transform;
            _menu.anchorMin = _menu.anchorMax = new Vector2(0f, 1f);
            _menu.pivot = new Vector2(0.5f, 0.5f);
            var menuBack = CreateCardBack(_menu, "Back", cardIdle);
            menuBack.raycastTarget = true;
            var button = menuBack.gameObject.AddComponent<Button>();
            button.targetGraphic = menuBack;
            if (cardIdle != null && cardSelected != null)
            {
                button.transition = Selectable.Transition.SpriteSwap;
                button.spriteState = new SpriteState
                {
                    highlightedSprite = cardSelected,
                    pressedSprite = cardSelected,
                    selectedSprite = cardIdle,
                    disabledSprite = cardIdle
                };
            }
            button.onClick.AddListener(() => MenuRequested?.Invoke());
            var menuLabel = CreateText(_menu, "Label", _camp ? "К карте" : "Меню", _style.menuTextSize,
                _pillFont != null ? FontStyle.Normal : FontStyle.Bold, _style.ink, TextAnchor.MiddleCenter, _pillFont);
            Stretch(menuLabel.rectTransform);

            _deviation = CreateText(_root, "Deviation", "Верни конец к пунктиру", 36, FontStyle.Bold,
                settings.errorColor, TextAnchor.LowerCenter);
            Place(_deviation.rectTransform, new Vector2(0.5f, 0), new Vector2(-600, 60 + Margin), new Vector2(1200, 60));
            _deviation.enabled = false;

            _fact = knot.description;
            _completion = CreateCompletionScreen(_root, knot, settings, hasNextKnot, art);
            _completion.SetActive(false);
        }

        public void ShowStep(int index, int count, string hint)
        {
            // Карточка стоит на месте. Новое число шага — плашка «подпрыгивает», новый текст — «пишется» заново.
            string pill = $"Шаг {index + 1} из {count}";
            hint ??= "";
            bool dirty = false;

            if (_pillText.text != pill)
            {
                _pillText.text = pill;
                _pillTime = _hasStep ? 0f : -1f;
                dirty = true;
            }

            if (_fullHint != hint)
            {
                _fullHint = hint;
                _typeTime = 0f;
                dirty = true;
            }

            _hasStep = true;
            if (dirty)
            {
                Layout();
                ShowTyped();
            }
        }

        /// <summary>Каждый кадр: раскладка под размер экрана, печать текста и плашка.</summary>
        public void Tick(float deltaTime)
        {
            if (_root.rect.size != _laidOutFor) Layout();

            if (_typeTime >= 0f)
            {
                _typeTime += deltaTime;
                ShowTyped();
            }

            if (_pillTime >= 0f)
            {
                _pillTime += deltaTime;
                _pill.localScale = Vector3.one * HudLayout.PillPop(_style, _pillTime);
                if (_pillTime >= _style.pillPopDuration) _pillTime = -1f;
            }
        }

        public void ShowDeviation(bool visible)
        {
            _deviation.text = "Верни конец к пунктиру";
            _deviation.enabled = visible;
        }

        /// <summary>Схватили конец не той пряди: подсказываем, какой нужен.</summary>
        public void ShowWrongStrand()
        {
            _deviation.text = "Это другой конец. Возьми тот, у которого пунктир";
            _deviation.enabled = true;
        }

        public void ShowFreeResult(FreeKnotSession game)
        {
            string score = game.Accuracy.HasValue
                ? $"Точность до исправлений — {game.Accuracy}% (вручную {game.ManualCount} из {game.Crossings.Count})"
                : "Все перехлёсты выбраны автоматически.";
            _result.resizeTextForBestFit = true;
            _result.resizeTextMinSize = 18;
            _result.resizeTextMaxSize = 30;
            _result.verticalOverflow = VerticalWrapMode.Truncate;
            _result.text = score + "\n" + _fact;
        }

        public void ShowCampResult(int stars, string note)
        {
            _result.resizeTextForBestFit = true;
            _result.resizeTextMinSize = 18;
            _result.resizeTextMaxSize = 30;
            _result.verticalOverflow = VerticalWrapMode.Truncate;
            _result.text = $"Звёзды урока  {stars} / 3   •   {note}\n{_fact}";
        }

        public void ShowCompletion(bool visible)
        {
            _completion.SetActive(visible);
            _hintCard.gameObject.SetActive(!visible);
            if (visible) _deviation.enabled = false;
        }

        /// <summary>Текст шага, «написанный» к текущему моменту печати.</summary>
        private void ShowTyped()
        {
            int typed = _typeTime >= 0f ? HudLayout.TypedCount(_style, _typeTime, _fullHint.Length) : _fullHint.Length;
            _hint.text = HudLayout.TypedText(_fullHint, typed);
            if (typed >= _fullHint.Length) _typeTime = -1f;
        }

        /// <summary>Высота карточки по содержимому, место карточек на экране, позиции строк внутри.</summary>
        private void Layout()
        {
            var canvas = _root.rect.size;
            _laidOutFor = canvas;
            if (canvas.x <= 0f || canvas.y <= 0f) return;

            // Ширину карточки знаем только после раскладки; высота от ширины не зависит, кроме переноса строк —
            // поэтому сначала раскладка с оценочной высотой, потом замер текста по итоговой ширине.
            var layout = HudLayout.Compute(canvas, _style, _style.hintMinHeight);
            float width = layout.Hint.width;
            float inner = width - _style.hintPadding.x - _style.hintPadding.z;

            float titleHeight = HudText.Height(_titleFont, _title.text, _style.titleSize, inner, 1f);
            // Мерим полный текст, а не уже «написанную» часть: карточка сразу нужной высоты и не растёт при печати.
            int hintSize = HudText.FitSize(_bodyFont, _fullHint, _style.hintTextSize, _style.hintTextMinSize, inner,
                _style.hintLineSpacing, _style.hintMaxLines);
            _hint.fontSize = hintSize;
            float hintHeight = HudText.Height(_bodyFont, _fullHint, hintSize, inner, _style.hintLineSpacing);
            float height = HudLayout.HintHeight(_style, titleHeight, hintHeight);
            layout = HudLayout.Compute(canvas, _style, height);

            PlaceCard(_hintCard, layout.Hint, layout.HintRotation);
            PlaceCard(_menu, layout.Menu, layout.MenuRotation);

            HudLayout.HintOffsets(_style, titleHeight, out float pillTop, out float textTop);
            PlaceTop(_title.rectTransform, _style.hintPadding.x, _style.hintPadding.y, inner, titleHeight);
            float pillWidth = HudText.Width(_pillFont, _pillText.text, _style.pillTextSize) + 2f * _style.pillPadding;
            _pill.sizeDelta = new Vector2(pillWidth, _style.pillHeight);
            _pill.anchoredPosition = new Vector2(_style.hintPadding.x + pillWidth * 0.5f,
                -(pillTop + _style.pillHeight * 0.5f));
            PlaceTop(_hint.rectTransform, _style.hintPadding.x, textTop, inner, hintHeight);
        }

        private static void PlaceCard(RectTransform card, Rect rect, float rotation)
        {
            card.sizeDelta = rect.size;
            card.anchoredPosition = new Vector2(rect.x + rect.width * 0.5f, -(rect.y + rect.height * 0.5f));
            card.localRotation = Quaternion.Euler(0f, 0f, rotation);
        }

        private static void PlaceTop(RectTransform rect, float left, float top, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(left, -top);
            rect.sizeDelta = new Vector2(width, height);
        }

        /// <summary>Фон карточки: card_* в 9-slice, поля спрайта (тень) выходят за прямоугольник карточки.</summary>
        private Image CreateCardBack(RectTransform parent, string name, Sprite sprite)
        {
            var image = CreateImage(parent, name, sprite != null ? Color.white : PaperFallback);
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            Stretch(image.rectTransform);
            if (sprite != null)
            {
                var inset = _spriteInset; // слева, сверху, справа, снизу
                image.rectTransform.offsetMin = new Vector2(-inset.x, -inset.w);
                image.rectTransform.offsetMax = new Vector2(inset.z, inset.y);
            }
            return image;
        }

        private static readonly Color PaperFallback = new Color32(0xFB, 0xF5, 0xE2, 0xFF);

        private GameObject CreateCompletionScreen(RectTransform root, KnotDefinition knot, KnotVisualSettings settings,
            bool hasNextKnot, ArtStyleSettings art)
        {
            // Панель сверху, в зоне интерфейса: завязанный узел под ней остаётся виден целиком.
            // Ширина 1200 оставляет справа место под кнопку «Меню».
            var panel = CreateImage(root, "CompletionScreen", PanelColor);
            Place(panel.rectTransform, new Vector2(0.5f, 1), new Vector2(-600, -24), new Vector2(1200, 310));

            var heading = ArtStyleSettings.Heading(art);
            var title = CreateText(panel.rectTransform, "Title", "Узел завязан!", 72,
                heading != null ? FontStyle.Normal : FontStyle.Bold, settings.ropeColor, TextAnchor.UpperLeft, heading);
            Place(title.rectTransform, new Vector2(0, 1), new Vector2(50, -30), new Vector2(740, 100));

            _result = CreateText(panel.rectTransform, "Description", knot.description, 30, FontStyle.Normal,
                TextColor, TextAnchor.UpperLeft, ArtStyleSettings.Body(art));
            Place(_result.rectTransform, new Vector2(0, 1), new Vector2(50, -135), new Vector2(740, 120));

            // Справа столбиком: «Заново», под ней «Следующий узел» или «В меню».
            var again = CreateButton(panel.rectTransform, "AgainButton", KnotSelection.WithEcho ? "Без подсказок" : "Заново", 34, () => RestartRequested?.Invoke(),
                ArtStyleSettings.Button(art));
            Place((RectTransform)again.transform, new Vector2(1, 1), new Vector2(-40 - 340, -30),
                new Vector2(340, MinButtonHeight));

            var forward = hasNextKnot
                ? CreateButton(panel.rectTransform, "NextButton", "Следующий узел", 34, AccentButton(settings),
                    () => NextRequested?.Invoke(), ArtStyleSettings.Button(art))
                : CreateButton(panel.rectTransform, "MenuButton", _camp ? "К карте" : "В меню", 34, AccentButton(settings),
                    () => MenuRequested?.Invoke(), ArtStyleSettings.Button(art));
            Place((RectTransform)forward.transform, new Vector2(1, 1), new Vector2(-40 - 340, -30 - MinButtonHeight - 15),
                new Vector2(340, MinButtonHeight));

            return panel.gameObject;
        }

        private static Color AccentButton(KnotVisualSettings settings)
        {
            // Основное действие — чуть ярче остальных кнопок, в тон акцентного цвета.
            return Color.Lerp(ButtonColor, settings.ropeColor, 0.35f);
        }
    }
}
