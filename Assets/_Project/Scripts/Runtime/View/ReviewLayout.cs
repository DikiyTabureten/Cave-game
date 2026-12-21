using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    // Координаты в единицах холста. Оставляем на листе место для номера и подписи.
    public static class ReviewLayout
    {
        public const int Limit = 3;

        public static int Start(IReadOnlyList<int> wrong, int focus)
        {
            for (int i = 0; i < wrong.Count; i++)
                if (wrong[i] == focus) return i - i % Limit;
            return 0;
        }

        public static bool TryPlace(Vector2 hit, Rect sheet, IReadOnlyList<Rect> occupied,
            IReadOnlyList<Vector2> rope, out Rect result)
        {
            result = default;
            float best = float.MaxValue;
            for (int i = 0; i < 48; i++)
            {
                float angle = i * Mathf.PI / 24;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                for (int distance = 220; distance <= 550; distance += 110)
                {
                    Vector2 center = hit + direction * distance;
                    var box = new Rect(center.x - 113, center.y - 65, 226, 130);
                    if (!sheet.Contains(box.min) || !sheet.Contains(box.max)) continue;
                    bool blocked = false;
                    foreach (var panel in occupied)
                        if (box.Overlaps(panel)) { blocked = true; break; }
                    if (blocked) continue;
                    // В тесном месте лучше сдвинуть пометку дальше, чем закрыть виток.
                    float score = Mathf.Abs(distance - 330) + 60 * (1 + direction.x);
                    foreach (var p in rope)
                    {
                        if (box.Contains(p)) score += 1000;
                        if (score >= best) break;
                    }
                    if (score >= best) continue;
                    best = score;
                    result = box;
                }
            }
            return best < float.MaxValue;
        }
    }
}
