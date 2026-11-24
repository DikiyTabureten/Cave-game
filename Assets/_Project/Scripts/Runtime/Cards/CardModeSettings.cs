using UnityEngine;

namespace CaveGame.Cards
{
    /// <summary>Настройки режима «Карточки».</summary>
    [CreateAssetMenu(menuName = "Cave Game/Card Mode Settings", fileName = "CardModeSettings")]
    public class CardModeSettings : ScriptableObject
    {
        [Tooltip("Число пар в раунде. Минимум 2.")]
        [Min(CardRoundBuilder.MinPairs)]
        public int pairCount = 4;

        [Header("Анимации, секунды")]
        [Tooltip("Зелёная или красная подсветка пары.")]
        [Min(0f)] public float highlightDuration = 0.35f;

        [Tooltip("Исчезновение угаданной пары.")]
        [Min(0f)] public float fadeDuration = 0.25f;

        [Tooltip("Покачивание карточек при ошибке.")]
        [Min(0f)] public float shakeDuration = 0.35f;

        [Tooltip("Размах покачивания, доля ширины карточки.")]
        [Min(0f)] public float shakeStrength = 0.05f;

        /// <summary>Число пар не меньше <see cref="CardRoundBuilder.MinPairs"/>.</summary>
        public int PairCount => Mathf.Max(CardRoundBuilder.MinPairs, pairCount);
    }
}
