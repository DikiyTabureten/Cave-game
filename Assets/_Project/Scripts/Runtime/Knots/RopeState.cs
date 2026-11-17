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
        // Сколько точек уложенного было после каждого пройденного шага пряди.
        private readonly Dictionary<string, List<int>> _stepEnds = new Dictionary<string, List<int>>();
        // Последняя пройденная обмотка вокруг линии у каждой пряди.
        private readonly Dictionary<string, WrapRecord> _lastWrap = new Dictionary<string, WrapRecord>();
        // Пряди, у которых последний уложенный шаг — след игрока.
        private readonly HashSet<string> _endsWithTrail = new HashSet<string>();

        public RopeState(IEnumerable<Strand> strands)
        {
            foreach (var strand in strands)
            {
                _start[strand.id] = new List<Vector2>(strand.startPath);
                _worked[strand.id] = new List<Vector2>();
                _stepEnds[strand.id] = new List<int>();
            }
        }

        public bool Has(string strandId) => strandId != null && _start.ContainsKey(strandId);

        public IReadOnlyList<Vector2> StartPath(string strandId) => Get(_start, strandId);

        /// <summary>
        /// Уложенное пройденными шагами, от конца исходного положения. Пусто, пока шагов пряди не было.
        /// </summary>
        public IReadOnlyList<Vector2> Worked(string strandId) => Get(_worked, strandId);

        /// <summary>Сколько шагов пряди уже уложено.</summary>
        public int WorkedStepCount(string strandId) => Get(_stepEnds, strandId).Count;

        /// <summary>Уложенное первыми <paramref name="count"/> шагами пряди (меньше, если шагов пока меньше).</summary>
        public IReadOnlyList<Vector2> WorkedSteps(string strandId, int count)
        {
            var ends = Get(_stepEnds, strandId);
            var worked = Get(_worked, strandId);
            if (count <= 0 || ends.Count == 0) return new List<Vector2>();
            return worked.GetRange(0, ends[Mathf.Min(count, ends.Count) - 1]);
        }

        /// <summary>Где сейчас ходовой конец пряди.</summary>
        public Vector2 EndOf(string strandId)
        {
            var worked = Get(_worked, strandId);
            if (worked.Count > 0) return worked[worked.Count - 1];

            var start = Get(_start, strandId);
            if (start.Count == 0) throw new InvalidOperationException($"У пряди «{strandId}» не задано исходное положение.");
            return start[start.Count - 1];
        }

        /// <summary>Последняя пройденная обмотка пряди вокруг линии: слои её витков; null — такой не было.</summary>
        public WrapRecord LastWrap(string strandId)
        {
            Get(_start, strandId);
            return _lastWrap.TryGetValue(strandId, out var record) ? record : null;
        }

        /// <summary>Прядь прошла обмотку вокруг линии: её витки видны следующим шагам.</summary>
        public void RecordWrap(string strandId, WrapRecord record)
        {
            Get(_start, strandId);
            _lastWrap[strandId] = record;
        }

        /// <summary>
        /// Последний уложенный шаг пряди — след игрока (обмотка), а не путь из данных: следующий ход по точкам
        /// начинается из реального конца следа.
        /// </summary>
        public bool EndsWithTrail(string strandId)
        {
            Get(_start, strandId);
            return _endsWithTrail.Contains(strandId);
        }

        /// <summary>Шаг пряди пройден: его путь продолжает уложенную часть.</summary>
        /// <param name="isTrail">Уложен след игрока, а не путь из данных.</param>
        public void Append(string strandId, IReadOnlyList<Vector2> points, bool isTrail = false)
        {
            if (isTrail) _endsWithTrail.Add(strandId);
            else _endsWithTrail.Remove(strandId);
            var worked = Get(_worked, strandId);
            // Первая точка шага совпадает с концом предыдущего: не дублируем её.
            for (int i = worked.Count == 0 ? 0 : 1; i < points.Count; i++)
            {
                worked.Add(points[i]);
            }
            Get(_stepEnds, strandId).Add(worked.Count);
        }

        private static List<T> Get<T>(Dictionary<string, List<T>> map, string strandId)
        {
            if (strandId == null || !map.TryGetValue(strandId, out var list))
            {
                throw new ArgumentException($"Прядь «{strandId}» не найдена.", nameof(strandId));
            }
            return list;
        }
    }
}
