using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Чистая раскладка интерфейса сцены вязки: где стоят карточка подсказки и кнопка «Меню»,
    /// высота карточки по содержимому и кривые анимаций. Координаты — единицы холста,
    /// x вправо от левого края, y вниз от верхнего края безопасной области.
    /// </summary>
    public static class HudLayout
    {
        public readonly struct Result
        {
            /// <summary>Карточка подсказки без тени: левый верхний угол, ширина, высота.</summary>
            public readonly Rect Hint;
            public readonly float HintRotation;
            public readonly Rect Menu;
            public readonly float MenuRotation;
            /// <summary>Узкий экран: подсказка во всю ширину под кнопкой «Меню», без наклона.</summary>
            public readonly bool Narrow;

            public Result(Rect hint, float hintRotation, Rect menu, float menuRotation, bool narrow)
            {
                Hint = hint;
                HintRotation = hintRotation;
                Menu = menu;
                MenuRotation = menuRotation;
                Narrow = narrow;
            }
        }

        /// <summary>Размер холста для экрана: CanvasScaler, Scale With Screen Size, 1920×1080, Match 0.5.</summary>
        public static Vector2 CanvasSize(Vector2 screen)
        {
            var reference = UiFactory.ReferenceResolution;
            if (screen.x <= 0f || screen.y <= 0f) return reference;
            float logW = Mathf.Log(screen.x / reference.x, 2f);
            float logH = Mathf.Log(screen.y / reference.y, 2f);
            float scale = Mathf.Pow(2f, Mathf.Lerp(logW, logH, UiFactory.MatchWidthOrHeight));
            return screen / scale;
        }

        /// <param name="canvas">Размер безопасной области в единицах холста.</param>
        /// <param name="hintHeight">Высота карточки подсказки по содержимому (<see cref="HintHeight"/>).</param>
        public static Result Compute(Vector2 canvas, HudStyle style, float hintHeight)
        {
            float margin = style.narrowMargin;
            var menuSize = style.menuSize;

            // Широкий экран: позиции заданы на кадре страницы 1920×1080. Фон вписан «cover» —
            // кадр страницы масштабируется так же и обрезается по одной из осей.
            var reference = UiFactory.ReferenceResolution;
            float frameScale = Mathf.Max(canvas.x / reference.x, canvas.y / reference.y);
            var frameOrigin = (canvas - reference * frameScale) * 0.5f;

            float menuX = Mathf.Min(frameOrigin.x + style.menuPosition.x * frameScale, canvas.x - margin - menuSize.x);
            float menuY = Mathf.Clamp(frameOrigin.y + style.menuPosition.y * frameScale, margin,
                canvas.y - margin - menuSize.y);
            float hintX = Mathf.Max(frameOrigin.x + style.hintPosition.x * frameScale, margin);
            float hintY = Mathf.Max(frameOrigin.y + style.hintPosition.y * frameScale, margin);

            // Подсказка не доходит до кнопки: сначала сдвигаем её влево, потом сужаем.
            float room = menuX - margin;
            float hintWidth = style.hintWidth;
            if (hintX + hintWidth > room) hintX = Mathf.Max(margin, room - hintWidth);
            hintWidth = Mathf.Min(hintWidth, room - hintX);

            bool portrait = canvas.y > canvas.x;
            bool cramped = hintWidth < style.hintWidth * 0.75f;
            if (!portrait && !cramped)
            {
                return new Result(new Rect(hintX, hintY, hintWidth, hintHeight), style.hintRotation,
                    new Rect(menuX, menuY, menuSize.x, menuSize.y), style.menuRotation, false);
            }

            // Узкий экран: «Меню» в правом верхнем углу, подсказка во всю ширину под ним, без наклона.
            var menu = new Rect(canvas.x - margin - menuSize.x, margin, menuSize.x, menuSize.y);
            var hint = new Rect(margin, menu.yMax + style.narrowGap, canvas.x - 2f * margin, hintHeight);
            return new Result(hint, 0f, menu, style.menuRotation, true);
        }

        /// <summary>Высота карточки: отступы + название + плашка + текст шага, не меньше минимума.</summary>
        public static float HintHeight(HudStyle style, float titleHeight, float textHeight)
        {
            HintOffsets(style, titleHeight, out _, out float textTop);
            return Mathf.Max(style.hintMinHeight, textTop + textHeight + style.hintPadding.w);
        }

        /// <summary>Верх плашки и верх текста шага от верхнего края карточки.</summary>
        public static void HintOffsets(HudStyle style, float titleHeight, out float pillTop, out float textTop)
        {
            pillTop = style.hintPadding.y + titleHeight + style.pillGap;
            textTop = pillTop + style.pillHeight + style.textGap;
        }

        /// <summary>Сколько символов текста длины <paramref name="length"/> уже «написано» через <paramref name="time"/> с.</summary>
        public static int TypedCount(HudStyle style, float time, int length)
        {
            if (style.typeSpeed <= 0f) return length;
            return Mathf.Clamp(Mathf.FloorToInt(time * style.typeSpeed + 1e-4f), 0, length);
        }

        /// <summary>
        /// Текст с «написанными» первыми <paramref name="count"/> символами: остальные — прозрачные, но остаются
        /// в строке, поэтому переносы сразу как у полного текста и слова не перескакивают на новую строку.
        /// </summary>
        public static string TypedText(string text, int count)
        {
            if (string.IsNullOrEmpty(text) || count >= text.Length) return text;
            count = Mathf.Max(0, count);
            // Не разрываем суррогатную пару.
            if (count > 0 && char.IsHighSurrogate(text[count - 1])) count--;
            return text.Substring(0, count) + "<color=#00000000>" + text.Substring(count) + "</color>";
        }

        /// <summary>Масштаб плашки «Шаг N из M» при смене только числа: pillPopScale → 1.</summary>
        public static float PillPop(HudStyle style, float time)
        {
            if (style.pillPopDuration <= 0f) return 1f;
            float t = Mathf.Clamp01(time / style.pillPopDuration);
            float eased = 1f - (1f - t) * (1f - t);
            return Mathf.Lerp(style.pillPopScale, 1f, eased);
        }
    }
}
