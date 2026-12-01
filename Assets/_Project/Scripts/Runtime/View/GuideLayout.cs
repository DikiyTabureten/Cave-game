using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Чистая геометрия пунктира пути: шевроны направления, перевод пикселей кадра 1080 в юниты, фаза штриха.
    /// Размеры стиля заданы в пикселях кадра высотой 1080; юниты = px / PPU, PPU = 1080 / (2 · orthographicSize).
    /// </summary>
    public static class GuideLayout
    {
        public const float ReferenceHeight = 1080f;

        /// <summary>Шеврон: точка на пути и угол касательной в сторону движения (0° — вправо, +X).</summary>
        public readonly struct Chevron
        {
            public readonly Vector2 Position;
            public readonly float AngleDegrees;

            public Chevron(Vector2 position, float angleDegrees)
            {
                Position = position;
                AngleDegrees = angleDegrees;
            }
        }

        /// <summary>Сколько пикселей кадра высотой 1080 приходится на юнит при данном размере камеры.</summary>
        public static float PixelsPerUnit(float orthographicSize)
        {
            return ReferenceHeight / (2f * Mathf.Max(1e-4f, orthographicSize));
        }

        public static float PixelsToUnits(float pixels, float pixelsPerUnit)
        {
            return pixels / Mathf.Max(1e-4f, pixelsPerUnit);
        }

        /// <summary>
        /// С какой дистанции пути начинать штриховую линию, чтобы рисунок штриха лежал на пути неподвижно
        /// и смещался к цели на <paramref name="shift"/>. Текстура линии всегда начинается с начала штриха,
        /// поэтому линия начинается на ближайшем «начале штриха» позади конца верёвки (не дальше периода);
        /// этот хвостик скрыт под верёвкой и маркером конца.
        /// </summary>
        public static float DashStart(float ropeDistance, float period, float shift)
        {
            if (period <= 0f) return ropeDistance;
            return ropeDistance - Mathf.Repeat(ropeDistance - shift, period);
        }

        /// <summary>
        /// Расставляет шевроны вдоль пути: первый — в <paramref name="first"/> от начала, дальше через
        /// <paramref name="spacing"/>, но не ближе <paramref name="targetClearance"/> к концу. Если путь короче
        /// <paramref name="shortPath"/> — один шеврон посередине. Единицы любые, но одинаковые для всех аргументов.
        /// </summary>
        public static void PlaceChevrons(IReadOnlyList<Vector2> path, float first, float spacing, float targetClearance,
            float shortPath, List<Chevron> result)
        {
            result.Clear();
            if (path == null || path.Count < 2) return;

            float length = 0f;
            for (int i = 1; i < path.Count; i++) length += Vector2.Distance(path[i - 1], path[i]);
            if (length <= 1e-5f) return;

            if (length < shortPath)
            {
                result.Add(At(path, length * 0.5f));
                return;
            }

            if (spacing <= 0f) spacing = length;
            float last = length - targetClearance + 1e-4f;
            for (float d = first; d <= last; d += spacing) result.Add(At(path, d));
        }

        /// <summary>Точка на расстоянии <paramref name="distance"/> от начала и направление её отрезка.</summary>
        private static Chevron At(IReadOnlyList<Vector2> path, float distance)
        {
            float walked = 0f;
            Vector2 direction = Vector2.right;
            for (int i = 1; i < path.Count; i++)
            {
                Vector2 a = path[i - 1];
                Vector2 b = path[i];
                float segment = Vector2.Distance(a, b);
                if (segment <= 1e-6f) continue;

                direction = (b - a) / segment;
                if (walked + segment >= distance || i == path.Count - 1)
                {
                    float t = Mathf.Clamp01((distance - walked) / segment);
                    return new Chevron(Vector2.Lerp(a, b, t), Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
                }
                walked += segment;
            }
            return new Chevron(path[path.Count - 1], Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }
    }
}
