using UnityEngine;

namespace CaveGame.Cards
{
    /// <summary>
    /// Настройки режима «Карточки». Внешний вид и длительности анимаций — в <see cref="ArtStyleSettings"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Cave Game/Card Mode Settings", fileName = "CardModeSettings")]
    public class CardModeSettings : ScriptableObject
    {
        [Tooltip("Число пар в раунде. Минимум 2.")]
        [Min(CardRoundBuilder.MinPairs)]
        public int pairCount = 4;

        /// <summary>Число пар не меньше <see cref="CardRoundBuilder.MinPairs"/>.</summary>
        public int PairCount => Mathf.Max(CardRoundBuilder.MinPairs, pairCount);
    }
}
