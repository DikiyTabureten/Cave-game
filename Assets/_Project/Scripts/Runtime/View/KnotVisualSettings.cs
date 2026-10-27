using System;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Внешний вид прототипа: толщины, цвета, размеры. Настраивается в инспекторе KnotPrototypeController.
    /// </summary>
    [Serializable]
    public class KnotVisualSettings
    {
        [Header("Верёвка")]
        [Min(0.01f)] public float ropeWidth = 0.22f;
        [Tooltip("Акцентный цвет: заголовок «Узел завязан!» и запасной цвет верёвки")]
        public Color ropeColor = new Color(1f, 0.72f, 0.25f);
        [Tooltip("Цвет неподвижной коренной части")]
        public Color standingColor = new Color(0.86f, 0.83f, 0.76f);
        [Tooltip("Цвета шагов по порядку: каждый пройденный шаг окрашивается своим цветом. " +
                 "Если шагов больше, палитра повторяется. Соседние цвета контрастны; красный, голубой и бежевый " +
                 "заняты ошибкой, хватом и коренными частями.")]
        public Color[] stepColors =
        {
            new Color(1f, 0.65f, 0.2f),     // оранжевый
            new Color(0.4f, 0.85f, 0.5f),   // зелёный
            new Color(0.72f, 0.55f, 1f),    // фиолетовый
            new Color(1f, 0.55f, 0.78f),    // розовый
            new Color(0.95f, 0.9f, 0.35f),  // жёлтый
            new Color(0.3f, 0.82f, 0.75f),  // бирюзовый
            new Color(0.48f, 0.6f, 1f),     // васильковый
            new Color(0.72f, 0.92f, 0.32f), // лаймовый
            new Color(0.88f, 0.5f, 0.95f),  // орхидея
            new Color(1f, 0.75f, 0.55f),    // персиковый
            new Color(0.65f, 0.95f, 0.82f), // мятный
            new Color(0.88f, 0.55f, 0.35f), // медный
            new Color(0.81f, 0.76f, 1f)     // лавандовый
        };
        [Tooltip("Коренная часть второй пряди (у встречных узлов)")]
        public Color secondStandingColor = new Color(0.6f, 0.78f, 0.92f);
        [Tooltip("Непрозрачность хвата на конце неактивной пряди: его видно, но он приглушён")]
        [Range(0f, 1f)] public float inactiveEndAlpha = 0.35f;
        [Tooltip("Тёмная обводка вокруг всей верёвки")]
        public Color outlineColor = new Color(0.12f, 0.08f, 0.04f);
        [Min(1f)] public float outlineScale = 1.35f;

        [Header("Перехлёсты")]
        [Tooltip("Тень под верхним участком в месте пересечения. Цвет близок к фону: нижняя ветка выглядит прерванной, как на схеме узла.")]
        public Color shadowColor = new Color(0.035f, 0.04f, 0.05f, 1f);
        [Tooltip("Ширина тени относительно толщины верёвки")]
        [Min(1f)] public float shadowScale = 1.7f;
        [Tooltip("Длина тени вдоль верхнего участка, в толщинах верёвки")]
        [Min(0.5f)] public float shadowLengthInWidths = 2.2f;
        [Tooltip("Половина длины верхнего участка, который рисуется поверх нижнего")]
        [Min(0.05f)] public float crossingHalfLength = 0.55f;

        [Header("Направляющая")]
        public Color guideColor = new Color(1f, 1f, 1f, 0.4f);
        [Min(0.01f)] public float guideWidth = 0.09f;
        [Min(0.05f)] public float dashLength = 0.25f;

        [Header("Хват")]
        [Min(0.05f)] public float gripDiameter = 0.5f;
        [Tooltip("Во сколько раз крупнее хват на телефоне — чтобы его было видно из-под пальца")]
        [Min(1f)] public float mobileGripScale = 1.8f;
        public Color gripColor = new Color(0.3f, 0.85f, 1f);

        [Header("Опора")]
        public Color supportColor = new Color(0.55f, 0.6f, 0.68f);
        public Color supportOutlineColor = new Color(0.22f, 0.25f, 0.3f);

        [Header("Ошибка и фон")]
        public Color errorColor = new Color(1f, 0.3f, 0.3f);
        public Color backgroundColor = new Color(0.07f, 0.08f, 0.1f);

        /// <summary>
        /// Цвет участка верёвки: коренной части (<see cref="KnotCrossing.StandingPart"/>) или шага с данным индексом.
        /// </summary>
        public Color SegmentColor(int stepIndex)
        {
            if (stepIndex == KnotCrossing.StandingPart) return standingColor;
            if (stepColors == null || stepColors.Length == 0) return ropeColor;
            return stepColors[stepIndex % stepColors.Length];
        }
    }
}
