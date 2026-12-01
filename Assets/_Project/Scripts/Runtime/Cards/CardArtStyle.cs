using System;
using UnityEngine;

namespace CaveGame.Cards
{
    /// <summary>
    /// Внешний вид экрана «Карточки»: цвета, размеры шрифтов, сетка карточек, анимации.
    /// Значения по умолчанию — из макета (кадр 1920×1080, раздел «Стиль» задачи про графику).
    /// Лежит в <see cref="ArtStyleSettings"/>, правится в инспекторе.
    /// </summary>
    [Serializable]
    public class CardArtStyle
    {
        [Header("Цвета")]
        [Tooltip("Тушь: текст, заголовки.")]
        public Color ink = new Color32(0x2E, 0x28, 0x1D, 0xFF);

        [Tooltip("Прозрачность подзаголовка-задания.")]
        [Range(0f, 1f)] public float subtitleAlpha = 0.7f;

        [Tooltip("Прозрачность счётчиков «Ошибки» и «Пары».")]
        [Range(0f, 1f)] public float counterAlpha = 0.75f;

        [Tooltip("Подчёркивание заголовка.")]
        public Color underline = new Color32(0xC0, 0x39, 0x2B, 0x99);

        [Header("Шрифты, размер при высоте 1080")]
        public int titleSize = 52;
        public int subtitleSize = 24;
        public int cardTextSize = 27;
        [Tooltip("Если название не влезает в 3 строки, шрифт уменьшается до этого размера.")]
        public int cardTextMinSize = 20;
        public int counterSize = 24;
        public int buttonSize = 28;
        [Tooltip("Строка «N ошибок» на экране итога.")]
        public int summaryTextSize = 32;

        [Header("Шапка, кадр 1920×1080")]
        [Tooltip("Верх строки заголовка.")]
        public float titleTop = 120f;
        [Tooltip("Центр подчёркивания по высоте.")]
        public float underlineY = 202f;
        [Tooltip("Ширина подчёркивания — доля ширины заголовка.")]
        public float underlineWidthFactor = 0.65f;
        public float underlineThickness = 3f;
        [Tooltip("Неровность подчёркивания, пиксели.")]
        public float underlineWobble = 1.5f;
        [Tooltip("Верх строки подзаголовка.")]
        public float subtitleTop = 212f;
        [Tooltip("Верх счётчика ошибок (слева).")]
        public float mistakesTop = 142f;
        [Tooltip("Верх счётчика пар (справа).")]
        public float pairsTop = 152f;
        [Tooltip("Отступ счётчиков от краёв экрана — доля ширины, в пределах min…max.")]
        public float headerInsetFraction = 0.172f;
        public float headerInsetMin = 40f;
        public float headerInsetMax = 330f;
        [Tooltip("Кнопка «В меню»: левый верхний угол карточки-кнопки и её размер (без тени).")]
        public Vector2 menuButtonPosition = new Vector2(28f, 18f);
        public Vector2 menuButtonSize = new Vector2(200f, 110f);

        [Header("Сетка карточек, кадр 1920×1080")]
        [Tooltip("Карточка без тени.")]
        public Vector2 cardSize = new Vector2(440f, 150f);
        [Tooltip("Расстояние между левыми краями столбцов (470 → 1010).")]
        public float columnPitch = 540f;
        [Tooltip("Шаг строк.")]
        public float rowPitch = 172f;
        [Tooltip("Верх стола: первая строка карточек.")]
        public float tableTop = 282f;
        [Tooltip("Отступ стола от низа экрана.")]
        public float tableBottom = 132f;
        [Tooltip("Отступ стола от боков экрана (на узком экране).")]
        public float sideMargin = 40f;
        [Tooltip("Сетка не крупнее макета.")]
        public float maxGridScale = 1f;
        [Tooltip("Поля спрайта card_* вокруг карточки: слева, сверху, справа, снизу (тень и свечение).")]
        public Vector4 spriteInset = new Vector4(30f, 44f, 50f, 36f);
        [Tooltip("Отступ картинки узла от края карточки.")]
        public float picturePadding = 9f;
        [Tooltip("Отступ текста от края карточки.")]
        public float textPadding = 18f;
        [Tooltip("Насколько поднята карточка в card_selected (содержимое поднимается вместе с ней).")]
        public float selectedLift = 8f;
        [Tooltip("Наибольший случайный наклон карточки, градусы.")]
        public float maxTilt = 1f;
        [Tooltip("Размер штампа.")]
        public float stampSize = 80f;

        [Header("Экран итога")]
        public Vector2 summaryCardSize = new Vector2(860f, 560f);
        public Vector2 summaryButtonSize = new Vector2(340f, 110f);

        [Header("Анимации, секунды и градусы")]
        [Tooltip("Переход к выделенной карточке и обратно.")]
        [Min(0f)] public float selectDuration = 0.1f;
        [Tooltip("Штамп «ставится»: масштаб от stampStartScale до 1.")]
        [Min(0f)] public float stampDuration = 0.12f;
        public float stampStartScale = 1.4f;
        public float correctStampAngle = -12f;
        public float wrongStampAngle = 10f;
        [Tooltip("Пауза со штампом: после «верно» — до затухания, после «неверно» — до возврата в обычный вид.")]
        [Min(0f)] public float verdictHold = 0.25f;
        [Tooltip("Затухание угаданной карточки.")]
        [Min(0f)] public float fadeDuration = 0.35f;
        [Tooltip("Покачивание при ошибке.")]
        [Min(0f)] public float shakeDuration = 0.35f;
        [Min(1)] public int shakeOscillations = 3;
        public float shakeAngle = 3f;
        public float shakeOffset = 6f;

        /// <summary>Сколько длится «неверно»: штамп, покачивание, пауза. Всё это время нажатия не принимаются.</summary>
        public float MismatchDuration => Mathf.Max(stampDuration, shakeDuration) + verdictHold;

        /// <summary>Сколько длится «верно»: штамп, пауза, затухание.</summary>
        public float MatchDuration => stampDuration + verdictHold + fadeDuration;
    }
}
