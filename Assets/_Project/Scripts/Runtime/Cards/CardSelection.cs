using System;
using System.Collections.Generic;

namespace CaveGame.Cards
{
    /// <summary>
    /// Стратегия выбора узлов в раунд. Сейчас — равновероятная; позже её заменит взвешенная по ошибкам.
    /// </summary>
    public interface ICardSelectionStrategy
    {
        /// <summary>
        /// Выбирает до <paramref name="count"/> разных узлов из <paramref name="candidates"/>
        /// (все кандидаты уже подходят для раунда).
        /// </summary>
        IReadOnlyList<KnotCardEntry> Choose(IReadOnlyList<KnotCardEntry> candidates, int count, Random random);
    }

    /// <summary>Равновероятный выбор без повторов (частичное перемешивание Фишера — Йетса).</summary>
    public sealed class UniformCardSelection : ICardSelectionStrategy
    {
        public IReadOnlyList<KnotCardEntry> Choose(IReadOnlyList<KnotCardEntry> candidates, int count, Random random)
        {
            if (candidates == null) throw new ArgumentNullException(nameof(candidates));
            if (random == null) throw new ArgumentNullException(nameof(random));

            var pool = new List<KnotCardEntry>(candidates);
            var take = Math.Min(Math.Max(count, 0), pool.Count);
            for (var i = 0; i < take; i++)
            {
                var j = random.Next(i, pool.Count);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            return pool.GetRange(0, take);
        }
    }
}
