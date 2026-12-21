using System.Collections.Generic;

namespace CaveGame.Cards
{
    public sealed class SituationRound
    {
        public string Question { get; }
        public string Explanation { get; }
        public KnotCardEntry Answer { get; }
        public IReadOnlyList<KnotCardEntry> Options { get; }
        public int MistakeCount { get; private set; }
        private readonly HashSet<int> _attempts = new HashSet<int>();
        private bool _complete;

        internal SituationRound(string question, string explanation, KnotCardEntry answer,
            IReadOnlyList<KnotCardEntry> options)
        {
            Question = question;
            Explanation = explanation;
            Answer = answer;
            Options = options;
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
