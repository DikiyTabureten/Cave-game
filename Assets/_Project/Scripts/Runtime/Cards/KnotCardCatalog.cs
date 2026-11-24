using System.Collections.Generic;
using UnityEngine;

namespace CaveGame.Cards
{
    /// <summary>
    /// Каталог карточек. Добавить узел или заменить картинку — правка этого ассета, без кода.
    /// </summary>
    [CreateAssetMenu(menuName = "Cave Game/Knot Card Catalog", fileName = "KnotCardCatalog")]
    public class KnotCardCatalog : ScriptableObject
    {
        public List<KnotCardEntry> entries = new List<KnotCardEntry>();
    }
}
