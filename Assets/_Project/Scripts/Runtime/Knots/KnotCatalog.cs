using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>Вкладка меню — игровой режим.</summary>
    public enum KnotMode
    {
        /// <summary>Обучение: игрок ведёт верёвку по пунктиру.</summary>
        Training,

        /// <summary>«Проверь себя»: игрок вяжет по правилам обмотки — считаются витки и их направление.</summary>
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

        [Tooltip("Вкладка «Проверь себя»")]
        public List<KnotDefinition> selfCheckKnots = new List<KnotDefinition>();

        /// <summary>Узлы вкладки «Обучение» без пустых слотов.</summary>
        public List<KnotDefinition> AvailableKnots => Available(KnotMode.Training);

        /// <summary>Узлы вкладки без пустых слотов.</summary>
        public List<KnotDefinition> Available(KnotMode mode)
        {
            var source = mode == KnotMode.SelfCheck ? selfCheckKnots : knots;
            var result = new List<KnotDefinition>(source.Count);
            foreach (var knot in source)
            {
                if (knot != null) result.Add(knot);
            }
            return result;
        }
    }
}
