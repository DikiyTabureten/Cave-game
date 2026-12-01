using System;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Интерфейс сцены вязки в стиле блокнота: подсказка шага на вклеенной карточке со скотчем
    /// и кнопка «Меню» — такая же карточка. Карточки — спрайты card_idle / card_selected из <see cref="ArtStyleSettings"/>.
    /// Размеры — в единицах холста 1920×1080 (y — вниз от верхнего края). Лежит в <see cref="ArtStyleSettings"/>.
    /// </summary>
    [Serializable]
    public class HudStyle
    {
        [Header("Спрайты (Art/UI)")]
        [Tooltip("Полоска скотча, полупрозрачная")]
        public Sprite tape;
        [Tooltip("Плашка «Шаг N из M», белая, 9-slice: тонируется")]
        public Sprite pill;

        [Header("Цвета")]
        [Tooltip("Тушь: название узла, текст шага, подпись кнопки")]
        public Color ink = new Color32(0x2E, 0x28, 0x1D, 0xFF);
        [Tooltip("Плашка «Шаг N из M»")]
        public Color pillColor = new Color32(0x2F, 0x7A, 0x3B, 0xFF);
        public Color pillTextColor = Color.white;

        [Header("Подсказка шага, кадр 1920×1080")]
        [Tooltip("Левый верхний угол карточки на кадре страницы")]
        public Vector2 hintPosition = new Vector2(236f, 96f);
        public float hintWidth = 820f;
        public float hintMinHeight = 170f;
        [Tooltip("Наклон, градусы (на узком экране — 0)")]
        public float hintRotation = -1f;
        [Tooltip("Внутренние отступы: слева, сверху, справа, снизу")]
        public Vector4 hintPadding = new Vector4(30f, 24f, 30f, 26f);
        [Tooltip("Отступ плашки от названия")]
        public float pillGap = 8f;
        [Tooltip("Отступ текста шага от плашки")]
        public float textGap = 12f;

        [Header("Шрифты, размер при высоте 1080")]
        [Tooltip("Название узла: Bitter Bold")]
        public int titleSize = 46;
        [Tooltip("«Шаг N из M»: Fira Sans Medium")]
        public int pillTextSize = 22;
        [Tooltip("Текст шага: Fira Sans Regular")]
        public int hintTextSize = 26;
        [Tooltip("Если текст не влезает в hintMaxLines строк, шрифт уменьшается, но не меньше этого")]
        public int hintTextMinSize = 22;
        public float hintLineSpacing = 1.3f;
        public int hintMaxLines = 3;

        [Header("Плашка «Шаг N из M»")]
        public float pillHeight = 34f;
        [Tooltip("Поля слева и справа от текста")]
        public float pillPadding = 18f;

        [Header("Скотч")]
        public Vector2 tapeSize = new Vector2(130f, 34f);
        public float tapeRotation = -4f;
        [Tooltip("Насколько скотч заходит на верхний край карточки")]
        public float tapeOverlap = 16f;

        [Header("Кнопка «Меню»")]
        public Vector2 menuPosition = new Vector2(1610f, 105f);
        public Vector2 menuSize = new Vector2(200f, 74f);
        public float menuRotation = 1.5f;
        [Tooltip("Fira Sans Medium")]
        public int menuTextSize = 30;

        [Header("Узкий экран (телефон, портрет)")]
        [Tooltip("Поля от краёв безопасной области")]
        public float narrowMargin = 24f;
        [Tooltip("Промежуток между кнопкой «Меню» и подсказкой")]
        public float narrowGap = 16f;

        [Header("Анимации, секунды")]
        [Tooltip("Смена шага: карточка гаснет…")]
        [Min(0f)] public float fadeOutDuration = 0.1f;
        [Tooltip("…и «вклеивается» заново: масштаб appearStartScale → 1")]
        [Min(0f)] public float appearDuration = 0.15f;
        public float appearStartScale = 0.96f;
        [Tooltip("Сменилось только число шага: плашка «подпрыгивает»")]
        [Min(0f)] public float pillPopDuration = 0.15f;
        public float pillPopScale = 1.15f;
    }
}
