using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Настройки графики «полевого блокнота». Пока — шрифты интерфейса:
    /// Bitter Bold для заголовков, Fira Sans Regular для текста, Fira Sans Medium для кнопок.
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

        // Без настроек (или без шрифта в них) возвращается null: UiFactory тогда берёт встроенный шрифт.
        public static Font Heading(ArtStyleSettings settings) => settings != null ? settings.headingFont : null;
        public static Font Body(ArtStyleSettings settings) => settings != null ? settings.bodyFont : null;
        public static Font Button(ArtStyleSettings settings) => settings != null ? settings.buttonFont : null;
    }
}
