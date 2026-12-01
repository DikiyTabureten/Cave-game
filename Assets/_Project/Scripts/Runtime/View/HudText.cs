using UnityEngine;

namespace CaveGame
{
    /// <summary>Замер текста uGUI без объектов сцены: сколько строк займёт текст при данной ширине.</summary>
    public static class HudText
    {
        private static TextGenerator _generator;

        public static int LineCount(Font font, string text, int size, float width, float lineSpacing)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            _generator ??= new TextGenerator();
            _generator.Populate(text, Settings(font, size, width, lineSpacing));
            return _generator.lineCount;
        }

        /// <summary>Высота текста в единицах холста при данной ширине (перенос по словам).</summary>
        public static float Height(Font font, string text, int size, float width, float lineSpacing)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            _generator ??= new TextGenerator();
            return _generator.GetPreferredHeight(text, Settings(font, size, width, lineSpacing));
        }

        /// <summary>Ширина текста в одну строку.</summary>
        public static float Width(Font font, string text, int size)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            _generator ??= new TextGenerator();
            var settings = Settings(font, size, 0f, 1f);
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            return _generator.GetPreferredWidth(text, settings);
        }

        private static TextGenerationSettings Settings(Font font, int size, float width, float lineSpacing)
        {
            return new TextGenerationSettings
            {
                font = font != null ? font : UiFactory.Font,
                fontSize = size,
                fontStyle = FontStyle.Normal,
                lineSpacing = lineSpacing,
                richText = false,
                scaleFactor = 1f,
                color = Color.white,
                textAnchor = TextAnchor.UpperLeft,
                horizontalOverflow = HorizontalWrapMode.Wrap,
                verticalOverflow = VerticalWrapMode.Overflow,
                generationExtents = new Vector2(width, 0f),
                pivot = Vector2.zero,
                updateBounds = false,
                generateOutOfBounds = true,
                alignByGeometry = false,
                resizeTextForBestFit = false
            };
        }

        /// <summary>Наибольший размер шрифта от <paramref name="maxSize"/> до <paramref name="minSize"/>,
        /// при котором текст помещается в <paramref name="maxLines"/> строк; не влезает — минимальный.</summary>
        public static int FitSize(Font font, string text, int maxSize, int minSize, float width, float lineSpacing,
            int maxLines)
        {
            for (int size = maxSize; size > minSize; size--)
            {
                if (LineCount(font, text, size, width, lineSpacing) <= maxLines) return size;
            }
            return minSize;
        }
    }
}
