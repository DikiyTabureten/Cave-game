using UnityEngine;

namespace CaveGame
{
    public static class FreeSheet
    {
        // Внутренние края слегка повёрнутого листа bg_knot_notebook, в пикселях исходника.
        // BackgroundFitter вписывает спрайт с обрезкой относительно центра камеры.
        public static Rect Bounds(Rect screen, Rect safe)
        {
            float scale = BackgroundFitter.CoverScale(screen.size, new Vector2(1920, 1080));
            Vector2 c = screen.center;
            return Rect.MinMaxRect(Mathf.Max(safe.xMin, c.x - 745 * scale),
                Mathf.Max(safe.yMin, c.y - 470 * scale), Mathf.Min(safe.xMax, c.x + 750 * scale),
                Mathf.Min(safe.yMax, c.y + 430 * scale));
        }

        // Отсекаем весь ход, чтобы быстрый жест не прошёл насквозь через кнопку.
        public static Vector2 Avoid(Vector2 start, Vector2 end, Rect panel, float margin)
        {
            panel.xMin -= margin;
            panel.yMin -= margin;
            panel.xMax += margin;
            panel.yMax += margin;
            if (panel.Contains(start)) return end;
            var delta = end - start;
            float enter = 0, exit = 1;
            for (int axis = 0; axis < 2; axis++)
            {
                if (Mathf.Abs(delta[axis]) < 0.001f)
                {
                    if (start[axis] < panel.min[axis] || start[axis] > panel.max[axis]) return end;
                    continue;
                }
                float a = (panel.min[axis] - start[axis]) / delta[axis];
                float b = (panel.max[axis] - start[axis]) / delta[axis];
                enter = Mathf.Max(enter, Mathf.Min(a, b));
                exit = Mathf.Min(exit, Mathf.Max(a, b));
                if (exit < enter) return end;
            }
            return Vector2.MoveTowards(start + enter * delta, start, 0.5f);
        }
    }
}
