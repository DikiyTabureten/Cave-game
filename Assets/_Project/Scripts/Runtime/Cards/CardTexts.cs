using System.Text;

namespace CaveGame.Cards
{
    /// <summary>Подписи экрана «Карточки».</summary>
    public static class CardTexts
    {
        public const string RoundTitle = "Узнай узел";
        public const string RoundTask = "Выбери узел слева и его название справа";
        public const string SummaryTitle = "Раунд пройден";
        public const string NoMistakes = "Без ошибок!";
        public const string MenuButton = "В меню";
        public const string AgainButton = "Ещё раунд";

        /// <summary>Сколько пар путаницы показывать в итоге.</summary>
        public const int MaxConfusionsShown = 2;

        /// <summary>Счётчик на экране раунда: «Ошибки: 3».</summary>
        public static string MistakeCounter(int count) => $"Ошибки: {count}";

        /// <summary>Счётчик угаданных пар: «Пары: 1 / 4».</summary>
        public static string PairsCounter(int found, int total) => $"Пары: {found} / {total}";

        /// <summary>«1 ошибка», «3 ошибки», «5 ошибок».</summary>
        public static string Mistakes(int count) =>
            $"{count} {RussianText.Plural(count, "ошибка", "ошибки", "ошибок")}";

        /// <summary>
        /// «Чаще всего путаешь:» и до двух пар названий, по убыванию числа ошибок; без ошибок — «Без ошибок!».
        /// </summary>
        public static string Confusions(CardRound round, CardRoundSummary summary)
        {
            if (summary.MistakeCount == 0 || summary.ConfusedPairs.Count == 0) return NoMistakes;

            var text = new StringBuilder("Чаще всего путаешь:");
            for (int i = 0; i < summary.ConfusedPairs.Count && i < MaxConfusionsShown; i++)
            {
                var pair = summary.ConfusedPairs[i];
                text.Append('\n').Append(round.TitleOf(pair.KnotA)).Append(" и ").Append(round.TitleOf(pair.KnotB));
            }
            return text.ToString();
        }
    }
}
