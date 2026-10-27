using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaveGame
{
    /// <summary>
    /// Как сейчас лежат пряди: исходное положение и то, что уложено пройденными шагами.
    /// </summary>
    public sealed class RopeState
    {
        private readonly Dictionary<string, List<Vector2>> _start = new Dictionary<string, List<Vector2>>();
        private readonly Dictionary<string, List<Vector2>> _worked = new Dictionary<string, List<Vector2>>();

        public RopeState(IEnumerable<Strand> strands)
        {
            foreach (var strand in strands)
            {
                _start[strand.id] = new List<Vector2>(strand.startPath);
                _worked[strand.id] = new List<Vector2>();
            }
        }

        public bool Has(string strandId) => strandId != null && _start.ContainsKey(strandId);

        public IReadOnlyList<Vector2> StartPath(string strandId) => Get(_start, strandId);

        /// <summary>
        /// Уложенное пройденными шагами, от конца исходного положения. Пусто, пока шагов пряди не было.
        /// </summary>
        public IReadOnlyList<Vector2> Worked(string strandId) => Get(_worked, strandId);

        /// <summary>Где сейчас ходовой конец пряди.</summary>
        public Vector2 EndOf(string strandId)
        {
            var worked = Get(_worked, strandId);
            if (worked.Count > 0) return worked[worked.Count - 1];

            var start = Get(_start, strandId);
            if (start.Count == 0) throw new InvalidOperationException($"У пряди «{strandId}» не задано исходное положение.");
            return start[start.Count - 1];
        }

        /// <summary>Шаг пряди пройден: его путь продолжает уложенную часть.</summary>
        public void Append(string strandId, IReadOnlyList<Vector2> points)
        {
            var worked = Get(_worked, strandId);
            // Первая точка шага совпадает с концом предыдущего: не дублируем её.
            for (int i = worked.Count == 0 ? 0 : 1; i < points.Count; i++)
            {
                worked.Add(points[i]);
            }
        }

        private static List<Vector2> Get(Dictionary<string, List<Vector2>> map, string strandId)
        {
            if (strandId == null || !map.TryGetValue(strandId, out var list))
            {
                throw new ArgumentException($"Прядь «{strandId}» не найдена.", nameof(strandId));
            }
            return list;
        }
    }
}
