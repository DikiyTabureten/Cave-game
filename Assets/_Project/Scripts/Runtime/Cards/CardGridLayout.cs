using UnityEngine;

namespace CaveGame.Cards
{
    // В «Выбери узел» под изображением есть подпись. Место для действия оставляем
    // с начала раунда, чтобы при ответе карточки не смещались под указателем.
    public readonly struct SituationLayout
    {
        public static readonly Vector2 Size = new Vector2(1184, 720);
        public static readonly Rect Question = new Rect(0, 0, Size.x, 100);
        public static readonly Rect QuestionText = new Rect(32, 0, Question.width - 64, Question.height);
        public static Rect Option(int i) => new Rect(i % 2 * 608, 112 + i / 2 * 256, 576, 236);
        public static readonly Rect Picture = new Rect(16, 11, 544, 170);
        public static readonly Rect Label = new Rect(12, 181, 552, 47);
        public static readonly Rect Tie = new Rect((Size.x - 440) / 2, 628, 440, 92);
        public readonly Vector2 TopLeft;
        public readonly float Scale;

        public SituationLayout(Vector2 screen, CardArtStyle style)
        {
            var area = CardGridLayout.TableArea(screen, style);
            area.height += style.tableBottom * .5f;
            Scale = Mathf.Max(.01f, Mathf.Min(style.maxGridScale, area.width / Size.x, area.height / Size.y));
            TopLeft = area.center - Size * (Scale * .5f);
        }
    }

    /// <summary>
    /// Сетка карточек «Карточки» в координатах холста (1920×1080, Match 0.5), ось y — вниз от верха экрана.
    /// Сетка из макета (два столбца, карточка 440×150, шаг строк 172) ставится по центру стола и целиком
    /// уменьшается, если не помещается: пропорции и отступы сохраняются, прокрутки нет.
    /// На 16:9 карточки стоят точно как на макете: x = 470 и 1010, первая строка y = 282.
    /// </summary>
    public readonly struct CardGridLayout
    {
        public float Scale { get; }
        public int Rows { get; }

        /// <summary>Размер сетки в натуральную величину (до масштаба).</summary>
        public Vector2 GridSize { get; }

        /// <summary>Левый верхний угол сетки на экране.</summary>
        public Vector2 GridTopLeft { get; }

        private readonly Vector2 _cardSize;
        private readonly float _columnPitch;
        private readonly float _rowPitch;

        private CardGridLayout(float scale, int rows, Vector2 gridSize, Vector2 gridTopLeft, CardArtStyle style)
        {
            Scale = scale;
            Rows = rows;
            GridSize = gridSize;
            GridTopLeft = gridTopLeft;
            _cardSize = style.cardSize;
            _columnPitch = style.columnPitch;
            _rowPitch = style.rowPitch;
        }

        public Vector2 CardSizeOnScreen => _cardSize * Scale;

        /// <summary>Место под стол: под шапкой, над нижним отступом, с отступами по бокам.</summary>
        public static Rect TableArea(Vector2 screen, CardArtStyle style)
        {
            float width = Mathf.Max(0f, screen.x - 2f * style.sideMargin);
            float height = Mathf.Max(0f, screen.y - style.tableTop - style.tableBottom);
            return new Rect(style.sideMargin, style.tableTop, width, height);
        }

        /// <summary>Размер сетки из <paramref name="rows"/> строк в натуральную величину.</summary>
        public static Vector2 NaturalGridSize(int rows, CardArtStyle style)
        {
            rows = Mathf.Max(1, rows);
            return new Vector2(style.columnPitch + style.cardSize.x, (rows - 1) * style.rowPitch + style.cardSize.y);
        }

        public static CardGridLayout Compute(Vector2 screen, int rows, CardArtStyle style)
        {
            rows = Mathf.Max(1, rows);
            var area = TableArea(screen, style);
            var grid = NaturalGridSize(rows, style);
            float scale = Mathf.Min(style.maxGridScale, area.width / grid.x, area.height / grid.y);
            scale = Mathf.Max(0.01f, scale);
            var topLeft = area.center - grid * scale * 0.5f;
            return new CardGridLayout(scale, rows, grid, topLeft, style);
        }

        /// <summary>Левый верхний угол карточки внутри сетки, до масштаба (y — вниз).</summary>
        public static Vector2 CardTopLeftInGrid(CardColumn column, int row, CardArtStyle style)
        {
            return new Vector2(column == CardColumn.Left ? 0f : style.columnPitch, row * style.rowPitch);
        }

        /// <summary>Левый верхний угол карточки на экране (y — вниз от верха).</summary>
        public Vector2 CardTopLeftOnScreen(CardColumn column, int row)
        {
            var inGrid = new Vector2(column == CardColumn.Left ? 0f : _columnPitch, row * _rowPitch);
            return GridTopLeft + inGrid * Scale;
        }

        /// <summary>
        /// Отступ счётчиков шапки от краёв экрана: на ПК — как на макете, на узком экране меньше,
        /// чтобы не налезать на заголовок.
        /// </summary>
        public static float HeaderInset(float screenWidth, CardArtStyle style)
        {
            return Mathf.Clamp(screenWidth * style.headerInsetFraction, style.headerInsetMin, style.headerInsetMax);
        }

        public const float CounterWidth = 212f;

        // Сохраняем 400 единиц под заголовок между полосками скотча.
        public static float CounterInset(float width, CardArtStyle style) =>
            Mathf.Max(style.sideMargin, Mathf.Min(HeaderInset(width, style), (width - 400f) / 2 - CounterWidth));
    }
}
