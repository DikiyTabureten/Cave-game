using UnityEngine;

namespace CaveGame.Cards
{
    /// <summary>
    /// Раскладка стола «Карточки» в координатах холста (1920×1080, Match 0.5): два столбца по числу пар,
    /// всё помещается без прокрутки. Карточки стоят на своих местах весь раунд — угаданные оставляют пустоту.
    /// </summary>
    public readonly struct CardTableLayout
    {
        /// <summary>Минимальный размер карточки — под палец (как высота кнопок меню).</summary>
        public const float MinCardHeight = UiFactory.MinButtonHeight;
        public const float MaxCardHeight = 320f;
        public const float MaxCardWidth = 520f;
        public const float RowGap = 20f;
        public const float ColumnGap = 48f;

        /// <summary>Шапка экрана: кнопка «В меню», заголовок, счётчик ошибок.</summary>
        public const float HeaderHeight = 190f;
        public const float SideMargin = 40f;
        public const float BottomMargin = 40f;

        public Vector2 CardSize { get; }
        public Vector2 TableSize { get; }
        public int Rows { get; }

        private CardTableLayout(Vector2 cardSize, int rows)
        {
            CardSize = cardSize;
            Rows = rows;
            TableSize = new Vector2(cardSize.x * 2f + ColumnGap, rows * cardSize.y + Mathf.Max(0, rows - 1) * RowGap);
        }

        /// <summary>Место под стол на экране размера <paramref name="screen"/> (в единицах холста).</summary>
        public static Vector2 TableArea(Vector2 screen)
        {
            return new Vector2(Mathf.Max(0f, screen.x - 2f * SideMargin), Mathf.Max(0f, screen.y - HeaderHeight - BottomMargin));
        }

        /// <summary>
        /// Карточки как можно крупнее в пределах <paramref name="area"/>, но не крупнее <see cref="MaxCardWidth"/> ×
        /// <see cref="MaxCardHeight"/> и не мельче <see cref="MinCardHeight"/>. Карточка не выше своей ширины.
        /// </summary>
        public static CardTableLayout Compute(Vector2 area, int rows)
        {
            rows = Mathf.Max(1, rows);
            float width = Mathf.Max(MinCardHeight, Mathf.Min(MaxCardWidth, (area.x - ColumnGap) * 0.5f));
            float height = (area.y - (rows - 1) * RowGap) / rows;
            height = Mathf.Clamp(height, MinCardHeight, Mathf.Min(MaxCardHeight, width));
            return new CardTableLayout(new Vector2(width, height), rows);
        }

        /// <summary>Центр карточки относительно центра стола.</summary>
        public Vector2 CardCenter(CardColumn column, int row)
        {
            float x = (CardSize.x + ColumnGap) * 0.5f * (column == CardColumn.Left ? -1f : 1f);
            float y = TableSize.y * 0.5f - CardSize.y * 0.5f - row * (CardSize.y + RowGap);
            return new Vector2(x, y);
        }
    }
}
