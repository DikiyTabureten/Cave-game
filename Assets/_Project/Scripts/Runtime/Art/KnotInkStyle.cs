using System;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Стиль картинок узлов «тушь + заливка». Каждая прядь — четыре слоя снизу вверх:
    /// тень-штриховка, контур тушью, заливка «свивкой», блик. Все размеры и смещения — в долях толщины пряди <c>w</c>.
    /// Применяется только при съёмке картинок карточек; игровые виды сцены вязки его не используют.
    /// Лежит в <see cref="ArtStyleSettings"/>, правится в инспекторе.
    /// </summary>
    [Serializable]
    public class KnotInkStyle
    {
        public enum Layer
        {
            Hatch = 0,
            Contour = 1,
            Fill = 2,
            Highlight = 3
        }

        /// <summary>Сколько слоёв стиля помещается в один слой сортировки игры.</summary>
        public const int LayerCount = 4;

        /// <summary>Толщина, смещение и цвет одного слоя.</summary>
        public readonly struct LayerShape
        {
            public readonly float Width;
            public readonly Vector2 Offset;
            public readonly Color Color;

            public LayerShape(float width, Vector2 offset, Color color)
            {
                Width = width;
                Offset = offset;
                Color = color;
            }
        }

        [Tooltip("Тушь: контур и штриховка.")]
        public Color ink = new Color32(0x2E, 0x28, 0x1D, 0xFF);

        [Header("1. Тень-штриховка (ink_hatch)")]
        [Tooltip("Толщина — в толщинах пряди.")]
        [Min(0f)] public float hatchWidth = 1.5f;
        [Tooltip("Смещение вправо-вниз — в толщинах пряди.")]
        public Vector2 hatchOffset = new Vector2(0.3f, -0.45f);
        [Range(0f, 1f)] public float hatchAlpha = 0.55f;
        [Tooltip("Длина одной плитки штриховки вдоль линии — в толщинах линии тени.")]
        [Min(0.05f)] public float hatchTile = 1f;
        [Tooltip("Тень верхнего участка перехлёста короче с каждого конца (в толщинах пряди): " +
                 "иначе штриховка ложится на продолжение той же пряди.")]
        [Min(0f)] public float crossingHatchTrim = 0.5f;

        [Header("2. Контур тушью")]
        [Tooltip("Толщина — в толщинах пряди.")]
        [Min(1f)] public float contourWidth = 1.3f;

        [Header("3. Заливка (rope_lay)")]
        [Tooltip("Длина одной плитки «свивки» вдоль верёвки — в толщинах пряди (текстура 64×32).")]
        [Min(0.05f)] public float layTile = 2f;

        [Header("4. Блик")]
        [Min(0f)] public float highlightWidth = 0.18f;
        [Tooltip("Смещение влево-вверх — в толщинах пряди.")]
        public Vector2 highlightOffset = new Vector2(-0.1f, 0.15f);
        public Color highlightColor = new Color(1f, 1f, 1f, 0.35f);

        [Header("Опоры: перекладина, карабин")]
        [Tooltip("Контур тушью вокруг опоры, пиксели картинки 512×512.")]
        [Min(0f)] public float anchorContourPixels = 3f;

        /// <summary>
        /// Порядок отрисовки слоя: каждый слой сортировки игры раскрывается в <see cref="LayerCount"/> подряд идущих.
        /// Так все слои верхней пряди перехлёста лежат выше всех слоёв нижней.
        /// </summary>
        public static int SortingOrder(int gameOrder, Layer layer) => gameOrder * LayerCount + (int)layer;

        /// <summary>Слой пряди толщиной <paramref name="w"/> и цвета <paramref name="strandColor"/>.</summary>
        public LayerShape Shape(Layer layer, float w, Color strandColor)
        {
            switch (layer)
            {
                case Layer.Hatch:
                    return new LayerShape(hatchWidth * w, hatchOffset * w, WithAlpha(ink, hatchAlpha));
                case Layer.Contour:
                    return new LayerShape(contourWidth * w, Vector2.zero, WithAlpha(ink, 1f));
                case Layer.Fill:
                    return new LayerShape(w, Vector2.zero, strandColor);
                default:
                    return new LayerShape(highlightWidth * w, highlightOffset * w, highlightColor);
            }
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
