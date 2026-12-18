using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>Вкладка меню — игровой режим.</summary>
    public enum KnotMode
    {
        /// <summary>Обучение: игрок ведёт верёвку по пунктиру.</summary>
        Training,

        /// <summary>«Проверь себя»: свободная вязка.</summary>
        SelfCheck
    }

    /// <summary>
    /// Упорядоченные списки узлов по вкладкам меню. Порядок = порядок в меню и для кнопки «Следующий узел».
    /// </summary>
    [CreateAssetMenu(menuName = "Cave Game/Knot Catalog", fileName = "KnotCatalog")]
    public class KnotCatalog : ScriptableObject
    {
        [Tooltip("Вкладка «Обучение»")]
        public List<KnotDefinition> knots = new List<KnotDefinition>();

        [Tooltip("Дополнительные задания вкладки «Проверь себя»")]
        public List<KnotDefinition> selfCheckKnots = new List<KnotDefinition>();

        [Tooltip("Образцы для свободной вязки в начале вкладки «Проверь себя»")]
        public List<KnotDefinition> freeKnots = new List<KnotDefinition>();

        public bool IsFree(KnotMode mode, KnotDefinition knot) =>
            mode == KnotMode.SelfCheck && knot != null && freeKnots.Contains(knot);

        /// <summary>Узлы вкладки «Обучение» без пустых слотов.</summary>
        public List<KnotDefinition> AvailableKnots => Available(KnotMode.Training);

        /// <summary>Узлы вкладки без пустых слотов.</summary>
        public List<KnotDefinition> Available(KnotMode mode)
        {
            var source = mode == KnotMode.SelfCheck ? selfCheckKnots : knots;
            var result = new List<KnotDefinition>(source.Count);
            if (mode == KnotMode.SelfCheck)
            {
                foreach (var knot in freeKnots)
                    if (knot != null) result.Add(knot);
            }
            foreach (var knot in source)
            {
                if (knot != null && !IsFree(mode, knot)) result.Add(knot);
            }
            return result;
        }
    }
}
