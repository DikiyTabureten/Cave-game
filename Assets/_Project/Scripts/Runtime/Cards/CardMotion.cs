using UnityEngine;

namespace CaveGame.Cards
{
    /// <summary>Кривые анимаций карточек: штамп, покачивание, наклон. Чистые функции, без времени Unity.</summary>
    public static class CardMotion
    {
        /// <summary>
        /// Штамп «ставится»: масштаб от <paramref name="startScale"/> до 1 за <paramref name="duration"/>,
        /// с замедлением к концу — как удар печати.
        /// </summary>
        public static float StampScale(float t, float duration, float startScale)
        {
            if (duration <= 0f || t >= duration) return 1f;
            float k = Mathf.Clamp01(t / duration);
            float eased = 1f - (1f - k) * (1f - k);
            return Mathf.Lerp(startScale, 1f, eased);
        }

        /// <summary>
        /// Покачивание от −1 до 1: <paramref name="oscillations"/> колебаний за <paramref name="duration"/>,
        /// затухает к концу. В начале и после конца — 0.
        /// </summary>
        public static float Shake(float t, float duration, int oscillations)
        {
            if (duration <= 0f || t <= 0f || t >= duration) return 0f;
            float k = t / duration;
            return Mathf.Sin(2f * Mathf.PI * oscillations * k) * (1f - k);
        }

        /// <summary>Случайный наклон карточки в пределах ±<paramref name="maxDegrees"/>.</summary>
        public static float RandomTilt(System.Random random, float maxDegrees)
        {
            return (float)(random.NextDouble() * 2.0 - 1.0) * maxDegrees;
        }
    }
}
