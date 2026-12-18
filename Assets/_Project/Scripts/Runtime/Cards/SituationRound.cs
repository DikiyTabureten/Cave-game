using System;
using System.Collections.Generic;

namespace CaveGame.Cards
{
    public sealed class SituationRound
    {
        private static readonly Dictionary<string, string> Questions = new Dictionary<string, string>
        {
            ["figure-eight"] = "Бусина соскальзывает с конца шнурка. Какой стопор завяжешь?",
            ["bowline"] = "Для ручки макета нужна одна незатягивающаяся петля на конце шнура.",
            ["alpine-butterfly"] = "Оба конца гирлянды уже закреплены. Нужна петля посередине для звезды.",
            ["square-knot"] = "Перевяжи коробку лентой. Какой узел из двух встречных полуузлов выберешь?",
            ["clove-hitch"] = "На макете нужно закрепить шнур на стойке двумя скрещёнными витками.",
            ["grapevine"] = "Собери браслет в кольцо. На стыке нужны два встречных двойных узла."
        };

        public string Question => Questions[Answer.knotId];
        public KnotCardEntry Answer { get; }
        public IReadOnlyList<KnotCardEntry> Options { get; }
        public int MistakeCount { get; private set; }
        private readonly HashSet<int> _attempts = new HashSet<int>();
        private bool _complete;

        public SituationRound(IEnumerable<KnotCardEntry> entries, Random random)
        {
            // Отдельный набор исключает другие подходящие решения из полного каталога.
            var pool = new List<KnotCardEntry>();
            var ids = new HashSet<string>();
            foreach (var e in entries)
                if (e != null && e.IsPlayable && e.knot != null && Questions.ContainsKey(e.knotId) && ids.Add(e.knotId))
                    pool.Add(e);
            if (pool.Count < 4) throw new InvalidOperationException("Для задания нужны четыре узла с ситуациями.");
            CardRoundBuilder.Shuffle(pool, random);
            Options = pool.GetRange(0, 4);
            Answer = Options[random.Next(4)];
        }

        public CardSelectResult Choose(int index)
        {
            if (_complete || index < 0 || index >= Options.Count || !_attempts.Add(index))
                return CardSelectResult.Ignored;
            if (Options[index] == Answer)
            {
                _complete = true;
                return CardSelectResult.RoundComplete;
            }
            MistakeCount++;
            return CardSelectResult.Mismatch;
        }
    }
}
