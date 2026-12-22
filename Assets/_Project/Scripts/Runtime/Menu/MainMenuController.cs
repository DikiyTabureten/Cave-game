using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CaveGame.Cards;
using static CaveGame.UiFactory;

namespace CaveGame
{
    /// <summary>
    /// Главное меню: заголовок, вкладки режимов («Обучение», «Проверь себя»), кнопка режима «Карточки»
    /// и карточки узлов вкладки из каталога.
    /// Интерфейс собирается кодом на старте; открывается вкладка, из которой выбирали узел в прошлый раз.
    /// Карточки лежат в прокручиваемом списке: колесо мыши, перетаскивание и полоса прокрутки справа.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        private const float CardWidth = 960f; // «Восьмёрка одним концом» в одну строку
        private const float CardHeight = 125f; // не меньше UiFactory.MinButtonHeight — под палец
        private const float CardSpacing = 20f;
        private const float ListTop = -335f;
        private const float ListBottom = 40f; // отступ списка от нижнего края экрана
        private const float TabSpacing = 24f;
        // Две вкладки и кнопка «Карточки» в один ряд во всю ширину карточек.
        private const float TabWidth = (CardWidth - 2f * TabSpacing) / 3f;
        private const int TabFontSize = 36;

        private static readonly string[] TabTitles = { "Обучение", "Проверь себя" };

        private static readonly string[] TabHints =
        {
            "Веди верёвку по пунктиру",
            "Вяжи сам и проверяй порядок пересечений"
        };

        [SerializeField] private KnotCatalog catalog;
        [SerializeField] private Camera targetCamera;
        [Tooltip("Экран «Карточки» в этой же сцене; пусто — кнопки «Карточки» нет")]
        [SerializeField] private CardMatchController cards;
        [SerializeField] private KnotVisualSettings visuals = new KnotVisualSettings();

        private readonly Button[] _tabs = new Button[TabTitles.Length];
        private Text _hint;
        private ScrollRect _list;
        private KnotMode _mode;
        private CampMenu _camp;
        private RectTransform _training;

        private void Awake()
        {
            if (catalog == null)
            {
                Debug.LogError("MainMenuController: не назначен каталог узлов. " +
                               "Пересоберите сцены через Tools/Cave Game/Build All Scenes.", this);
                enabled = false;
                return;
            }

            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera != null)
            {
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = visuals.backgroundColor;
            }

            BuildUi();
            ShowTab(KnotSelection.Mode);
            bool returning = KnotSelection.Navigator != null;
            int? lesson = KnotSelection.CampLesson;
            var chapter = KnotSelection.Chapter;
            bool firstStar = KnotSelection.ShowFirstStar;
            if (lesson.HasValue) KnotSelection.Reset();
            if (cards != null && cards.Catalog != null)
            {
                _camp = new CampMenu(transform, cards.Catalog, cards.Art, _training);
                if (firstStar) _camp.FirstStar();
                else if (lesson.HasValue) _camp.ShowChapter(chapter);
                else if (returning) _camp.Training();
                else _camp.Home();
            }
        }

        private void Update()
        {
            if (!BackButton.WasPressed()) return;
            if (cards != null && cards.IsOpen) cards.Close();
            else if (_camp != null && _camp.Back()) return;
            else Application.Quit();
        }

        private ArtStyleSettings Art => cards != null ? cards.Art : null;

        private void BuildUi()
        {
            var root = CreateCanvas(transform, "MenuUI");
            _training = root;
            var background = CampMenu.CreateLandscape(root);
            background.texture = Resources.Load<Texture2D>(HikeChapter.Camp.Background);
            var shade = CreateImage(root, "Dusk", new Color32(8, 19, 30, 95));
            shade.raycastTarget = false;
            Stretch(shade.rectTransform);

            var column = new GameObject("Training", typeof(RectTransform)).GetComponent<RectTransform>();
            column.SetParent(root, false);
            column.anchorMin = new Vector2(.5f, 0);
            column.anchorMax = new Vector2(.5f, 1);
            column.sizeDelta = new Vector2(CardWidth, 0);
            column.anchoredPosition = new Vector2(-360, 0);
            root = column;
            var font = ArtStyleSettings.Button(Art);
            if (cards != null && cards.Catalog != null)
            {
                var back = CreateButton(root, "Home", "Главная", 32, () => _camp.Home(), font);
                Place((RectTransform)back.transform, Vector2.up, new Vector2(0, -48), new Vector2(190, 86));
            }

            var title = CreateText(root, "Title", "Свободная тренировка", 54, FontStyle.Normal, TextColor, TextAnchor.MiddleLeft, ArtStyleSettings.Heading(Art));
            Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(-255, -38), new Vector2(735, 106));

            float tabsLeft = -CardWidth / 2f;
            for (int i = 0; i < TabTitles.Length; i++)
            {
                var mode = (KnotMode)i;
                _tabs[i] = CreateButton(root, $"Tab_{mode}", TabTitles[i], TabFontSize, () => ShowTab(mode), font);
                Place((RectTransform)_tabs[i].transform, new Vector2(0.5f, 1),
                    new Vector2(tabsLeft + i * (TabWidth + TabSpacing), -163), new Vector2(TabWidth, 96));
            }

            // «Карточки» — не вкладка, а отдельный режим: открывает свой экран поверх меню.
            if (cards != null)
            {
                var cardsButton = CreateButton(root, "Cards", "Карточки", TabFontSize, cards.Open, font);
                Place((RectTransform)cardsButton.transform, new Vector2(0.5f, 1),
                    new Vector2(tabsLeft + TabTitles.Length * (TabWidth + TabSpacing), -163),
                    new Vector2(TabWidth, 96));
            }

            _hint = CreateText(root, "Hint", "", 32, FontStyle.Normal, TextColor, TextAnchor.MiddleLeft, ArtStyleSettings.Body(Art));
            Place(_hint.rectTransform, new Vector2(0.5f, 1), new Vector2(tabsLeft, -269), new Vector2(CardWidth, 50));

            // Карточки по центру экрана, полоса прокрутки — справа от них.
            _list = CreateScrollList(root, "Cards");
            var list = (RectTransform)_list.transform;
            list.anchorMin = new Vector2(0.5f, 0f);
            list.anchorMax = new Vector2(0.5f, 1f);
            list.offsetMin = new Vector2(-CardWidth / 2f, ListBottom);
            list.offsetMax = new Vector2(CardWidth / 2f + ScrollbarGap + ScrollbarWidth, ListTop);
        }

        /// <summary>Показывает карточки узлов вкладки; активная вкладка подсвечена.</summary>
        private void ShowTab(KnotMode mode)
        {
            _mode = mode;
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool active = (KnotMode)i == mode;
                SetActionColor(_tabs[i], active ? Gold : ButtonColor);
            }
            _hint.text = TabHints[(int)mode];

            var cards = _list.content;
            for (int i = cards.childCount - 1; i >= 0; i--) Destroy(cards.GetChild(i).gameObject);
            var knots = catalog.Available(mode);
            for (int i = 0; i < knots.Count; i++)
            {
                CreateCard(cards, knots, i);
            }
            SetListHeight(_list, ListHeight(knots.Count, CardHeight, CardSpacing));
        }

        private void CreateCard(RectTransform root, List<KnotDefinition> knots, int index)
        {
            var knot = knots[index];
            var mode = _mode;
            var card = CreatePlainButton(root, $"Card_{knot.name}", PanelColor, () => OpenKnot(knots, index, mode));
            float top = -index * (CardHeight + CardSpacing);
            Place((RectTransform)card.transform, new Vector2(0.5f, 1), new Vector2(-CardWidth / 2f, top),
                new Vector2(CardWidth, CardHeight));

            var number = CreateText(card.transform, "Number", (index + 1).ToString("00"), 44, FontStyle.Normal,
                Gold, TextAnchor.MiddleCenter, ArtStyleSettings.Heading(Art));
            Place(number.rectTransform, new Vector2(0, 1), new Vector2(30, 0), new Vector2(90, CardHeight));

            var title = CreateText(card.transform, "Name", knot.displayName, 40, FontStyle.Normal, TextColor,
                TextAnchor.LowerLeft, ArtStyleSettings.Heading(Art));
            title.resizeTextMaxSize = title.fontSize;
            title.resizeTextMinSize = 32;
            title.resizeTextForBestFit = true;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            Place(title.rectTransform, new Vector2(0, 1), new Vector2(140, -12), new Vector2(CardWidth - 170, 62));

            string subtitle = catalog.IsFree(mode, knot) ? KnotType(knot.name)
                : (mode == KnotMode.SelfCheck ? "Обмотки  •  " : "") + RussianText.Steps(knot.steps.Count);
            var steps = CreateText(card.transform, "Steps", subtitle, 28, FontStyle.Normal,
                MutedTextColor, TextAnchor.UpperLeft, ArtStyleSettings.Body(Art));
            Place(steps.rectTransform, new Vector2(0, 1), new Vector2(140, -78), new Vector2(CardWidth - 170, 40));
        }

        public static string KnotType(string assetName) => assetName switch
        {
            "FigureEight" => "Стопорный узел",
            "TwoHalfHitches" or "CloveHitch" or "CloveLoops" => "Крепление к опоре",
            "Bowline" or "FigureEightFollowThroughTrace" or "FigureEightBight" or "FigureNine"
                => "Незатягивающаяся петля",
            "CounterFigureEight" or "SheetBend" or "DoubleSheetBend" or "Grapevine" => "Соединение верёвок",
            "SquareKnot" => "Обвязка предметов",
            "ReefKnotSingleEnd" => "Быстроразвязываемая обвязка",
            "BunnyEars" => "Двойная петля",
            "AlpineButterfly" => "Петля в середине верёвки",
            "Prusik" or "Klemheist" => "Схватывающий узел",
            "TautLine" => "Регулируемая петля",
            _ => "Свободная вязка"
        };

        private static void OpenKnot(List<KnotDefinition> knots, int index, KnotMode mode)
        {
            KnotSelection.Select(knots, index, mode);
            SceneManager.LoadScene(SceneNames.KnotPrototype);
        }
    }
}
