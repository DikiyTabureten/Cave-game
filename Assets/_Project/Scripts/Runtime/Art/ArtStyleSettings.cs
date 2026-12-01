using CaveGame.Cards;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Настройки графики «полевого блокнота»: шрифты интерфейса (Bitter Bold для заголовков,
    /// Fira Sans Regular для текста, Fira Sans Medium для кнопок) и стиль экрана «Карточки».
    /// Шрифты динамические (TTF с данными в сборке), работают в WebGL и на телефоне.
    /// </summary>
    [CreateAssetMenu(menuName = "Cave Game/Art Style Settings", fileName = "ArtStyleSettings")]
    public class ArtStyleSettings : ScriptableObject
    {
        /// <summary>Набор символов, который обязан быть в каждом шрифте: латиница, кириллица с «Ё/ё», цифры, знаки.</summary>
        public const string RequiredCharacters =
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz" +
            "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя" +
            "0123456789" +
            ".,:;!?()[]\"'-+=/%*&#@" +
            "«»—–…№";

        [Tooltip("Заголовки: Bitter Bold")]
        public Font headingFont;

        [Tooltip("Текст карточек и интерфейса: Fira Sans Regular")]
        public Font bodyFont;

        [Tooltip("Кнопки: Fira Sans Medium")]
        public Font buttonFont;

        [Header("Экран «Карточки»: спрайты")]
        [Tooltip("Фон: страница блокнота, bg_cards_notebook")]
        public Sprite cardsBackground;
        [Tooltip("Карточка по состояниям, 9-slice")]
        public Sprite cardIdle;
        public Sprite cardSelected;
        public Sprite cardCorrect;
        public Sprite cardWrong;
        [Tooltip("Штампы ✓ и ✗")]
        public Sprite stampCorrect;
        public Sprite stampWrong;

        [Tooltip("Цвета, размеры, сетка и анимации экрана «Карточки»")]
        public CardArtStyle cards = new CardArtStyle();

        [Header("Верёвка «тушь + заливка»: картинки карточек и сцена вязки")]
        [Tooltip("Рисовать верёвку в сцене вязки в этом стиле. Картинки карточек — всегда в нём.")]
        public bool inkRopeInGame = true;
        public KnotInkStyle knotInk = new KnotInkStyle();
        [Tooltip("Материал тени-штриховки (ink_hatch, Tile)")]
        public Material inkHatchMaterial;
        [Tooltip("Материал заливки «свивкой» (rope_lay, Tile)")]
        public Material ropeLayMaterial;

        [Header("Сцена вязки: пунктир пути, шевроны, мишень, маркер конца")]
        public GuideStyle guide = new GuideStyle();

        [Header("Сцена вязки: подсказка шага и кнопка «Меню» на карточках")]
        public HudStyle hud = new HudStyle();

        // Без настроек (или без шрифта в них) возвращается null: UiFactory тогда берёт встроенный шрифт.
        public static Font Heading(ArtStyleSettings settings) => settings != null ? settings.headingFont : null;
        public static Font Body(ArtStyleSettings settings) => settings != null ? settings.bodyFont : null;
        public static Font Button(ArtStyleSettings settings) => settings != null ? settings.buttonFont : null;
    }
}
