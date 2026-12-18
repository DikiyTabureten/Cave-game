using System;
using System.Collections.Generic;

namespace CaveGame.Cards
{
    /// <summary>
    /// Сборщик раунда «Узнай узел»: слева картинки узлов, справа их названия, оба столбца перемешаны независимо.
    /// Другие типы раундов («ситуация», «факт») задают своё содержимое через <c>leftContent</c> / <c>rightContent</c>
    /// и свой отбор кандидатов через <c>isCandidate</c>.
    /// </summary>
    public static class CardRoundBuilder
    {
        public const int MinPairs = 2;

        /// <summary>Картинка узла.</summary>
        public static CardContent ImageOf(KnotCardEntry entry) => CardContent.FromImage(entry.image);

        /// <summary>Название узла.</summary>
        public static CardContent TitleOf(KnotCardEntry entry) => CardContent.FromText(entry.Title);

        /// <param name="catalog">Записи каталога; в раунд попадают только подходящие (<see cref="KnotCardEntry.IsPlayable"/>).</param>
        /// <param name="pairCount">Желаемое число пар; если подходящих узлов меньше — раунд из всех.</param>
        /// <param name="random">Генератор случайных чисел (с seed — для повторяемости).</param>
        /// <param name="strategy">Выбор узлов; по умолчанию равновероятный.</param>
        /// <exception cref="InvalidOperationException">Подходящих узлов меньше двух.</exception>
        /// <exception cref="ArgumentException">В каталоге повторяется <c>knotId</c>.</exception>
        public static CardRound Build(
            IEnumerable<KnotCardEntry> catalog,
            int pairCount,
            Random random,
            ICardSelectionStrategy strategy = null,
            Func<KnotCardEntry, CardContent> leftContent = null,
            Func<KnotCardEntry, CardContent> rightContent = null,
            Func<KnotCardEntry, bool> isCandidate = null)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (pairCount < MinPairs)
                throw new ArgumentOutOfRangeException(nameof(pairCount), pairCount,
                    $"В раунде должно быть не меньше {MinPairs} пар.");

            strategy ??= new UniformCardSelection();
            leftContent ??= ImageOf;
            rightContent ??= TitleOf;
            isCandidate ??= e => e.IsPlayable;

            var candidates = new List<KnotCardEntry>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in catalog)
            {
                if (entry == null || !isCandidate(entry)) continue;
                if (!ids.Add(entry.knotId))
                    throw new ArgumentException($"В каталоге карточек узел «{entry.knotId}» встречается дважды.",
                        nameof(catalog));
                candidates.Add(entry);
            }

            if (candidates.Count < MinPairs)
                throw new InvalidOperationException(
                    $"Для раунда нужно хотя бы {MinPairs} узла, включённых в режим и с картинкой; " +
                    $"в каталоге таких {candidates.Count}.");

            var chosen = new List<KnotCardEntry>(strategy.Choose(candidates, pairCount, random));
            if (chosen.Count < MinPairs)
                throw new InvalidOperationException(
                    $"Стратегия выбора вернула {chosen.Count} узл., а нужно хотя бы {MinPairs}.");

            Shuffle(chosen, random);
            var left = new List<RoundCard>(chosen.Count);
            foreach (var entry in chosen) left.Add(new RoundCard(entry.knotId, entry.Title, leftContent(entry)));

            Shuffle(chosen, random);
            var right = new List<RoundCard>(chosen.Count);
            foreach (var entry in chosen) right.Add(new RoundCard(entry.knotId, entry.Title, rightContent(entry)));

            return new CardRound(left, right);
        }

        internal static void Shuffle<T>(IList<T> list, Random random)
        {
            for (var i = list.Count - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
