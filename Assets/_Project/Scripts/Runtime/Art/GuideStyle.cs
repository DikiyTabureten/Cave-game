using System;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Пунктир пути «синей шариковой ручкой», шевроны направления, мишень шага и маркер конца верёвки.
    /// Размеры — в пикселях кадра высотой 1080; в юниты переводятся через <see cref="GuideLayout"/>.
    /// Лежит в <see cref="ArtStyleSettings"/>, правится в инспекторе.
    /// </summary>
    [Serializable]
    public class GuideStyle
    {
        [Header("Спрайты (Art/Guide)")]
        [Tooltip("Штрих пунктира, белый, 64×16, Wrap Mode = Repeat")]
        public Sprite dash;
        [Tooltip("Стрелка-шеврон, белая, смотрит вправо (+X)")]
        public Sprite chevron;
        [Tooltip("Кольцо-мишень конца шага, цвета запечены")]
        public Sprite target;
        [Tooltip("Круг маркера конца верёвки, белый: тонируется цветом пряди")]
        public Sprite endFill;
        [Tooltip("Контур маркера тушью + точка в центре")]
        public Sprite endOutline;

        [Header("Цвета")]
        [Tooltip("Пунктир и шевроны")]
        public Color lineColor = new Color32(0x1F, 0x5F, 0xB0, 0xFF);
        [Tooltip("Подложка под пунктиром: отделяет его от клеток")]
        public Color underlayColor = new Color(1f, 0xFB / 255f, 0xE8 / 255f, 0.55f);
        [Tooltip("Во сколько раз гаснет пунктир, пока конец ушёл с пути")]
        [Range(0f, 1f)] public float deviationAlpha = 0.5f;

        [Header("Пунктир, px кадра 1080")]
        [Min(0f)] public float underlayWidth = 14f;
        [Min(0.5f)] public float dashWidth = 6f;
        [Tooltip("Один повтор текстуры штриха (штрих + пробел)")]
        [Min(1f)] public float dashPeriod = 32f;
        [Tooltip("Скорость «бега» штриха от конца верёвки к цели, px/с; 0 — стоит на месте")]
        [Min(0f)] public float dashSpeed = 40f;

        [Header("Шевроны, px кадра 1080")]
        [Min(1f)] public float chevronSize = 26f;
        [Tooltip("Первый шеврон — на таком расстоянии от конца верёвки")]
        [Min(0f)] public float chevronFirst = 70f;
        [Tooltip("Дальше — через каждые столько пикселей пути")]
        [Min(1f)] public float chevronSpacing = 120f;
        [Tooltip("Не ближе к цели")]
        [Min(0f)] public float chevronTargetClearance = 60f;
        [Tooltip("Путь короче — один шеврон посередине")]
        [Min(0f)] public float chevronShortPath = 200f;

        [Header("Мишень шага")]
        [Min(1f)] public float targetSize = 48f;
        [Tooltip("Пульсация масштаба 1 ↔ это значение")]
        [Min(1f)] public float targetPulseScale = 1.12f;
        [Tooltip("Период пульсации, с")]
        [Min(0.05f)] public float targetPulsePeriod = 1.2f;

        [Header("Маркер конца верёвки")]
        [Min(1f)] public float endDiameter = 44f;
        [Tooltip("Масштаб маркера, пока конец держат")]
        [Min(1f)] public float endGrabScale = 1.15f;
    }
}
