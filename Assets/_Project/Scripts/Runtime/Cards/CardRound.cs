using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaveGame.Cards
{
    public enum CardColumn
    {
        Left,
        Right,
    }

    public enum CardContentKind
    {
        Image,
        Text,
    }

    /// <summary>Что показано на карточке: картинка или текст.</summary>
    public readonly struct CardContent
    {
        public CardContentKind Kind { get; }
        public Sprite Image { get; }
        public string Text { get; }

        private CardContent(CardContentKind kind, Sprite image, string text)
        {
            Kind = kind;
            Image = image;
            Text = text;
        }

        public static CardContent FromImage(Sprite image) => new CardContent(CardContentKind.Image, image, null);
        public static CardContent FromText(string text) => new CardContent(CardContentKind.Text, null, text);
    }

    /// <summary>Карточка раунда. Пара — две карточки разных столбцов с одним <see cref="KnotId"/>.</summary>
    public sealed class RoundCard
    {
        public string KnotId { get; }
        public string Title { get; }
        public CardContent Content { get; }

        /// <summary>Пара угадана, карточка убрана со стола (место остаётся пустым).</summary>
        public bool Removed { get; internal set; }

        public RoundCard(string knotId, string title, CardContent content)
        {
            KnotId = knotId ?? throw new ArgumentNullException(nameof(knotId));
            Title = title;
            Content = content;
        }
    }

    /// <summary>Ссылка на карточку: столбец и номер в нём.</summary>
    public readonly struct CardRef : IEquatable<CardRef>
    {
        public CardColumn Column { get; }
        public int Index { get; }

        public CardRef(CardColumn column, int index)
        {
            Column = column;
            Index = index;
        }

        public bool Equals(CardRef other) => Column == other.Column && Index == other.Index;
        public override bool Equals(object obj) => obj is CardRef other && Equals(other);
        public override int GetHashCode() => ((int)Column * 397) ^ Index;
        public override string ToString() => $"{Column}[{Index}]";
    }

    public enum CardSelectResult
    {
        /// <summary>Нажатие ничего не изменило: карточка убрана или раунд окончен.</summary>
        Ignored,
        Selected,
        Deselected,
        /// <summary>Выделение перенесено на другую карточку того же столбца.</summary>
        Moved,
        Match,
        Mismatch,
        /// <summary>Угадана последняя пара.</summary>
        RoundComplete,
    }

    /// <summary>Результат нажатия.</summary>
    public readonly struct CardSelectOutcome
    {
        public CardSelectResult Result { get; }

        /// <summary>Нажатая карточка.</summary>
        public CardRef Pressed { get; }

        /// <summary>Карточка, выделенная до нажатия (для Moved, Match, Mismatch, RoundComplete, Deselected).</summary>
        public CardRef? Previous { get; }

        public CardSelectOutcome(CardSelectResult result, CardRef pressed, CardRef? previous)
        {
            Result = result;
            Pressed = pressed;
            Previous = previous;
        }

        /// <summary>Номер левой карточки пары (для Match, Mismatch, RoundComplete), иначе -1.</summary>
        public int LeftIndex => IndexIn(CardColumn.Left);

        /// <summary>Номер правой карточки пары (для Match, Mismatch, RoundComplete), иначе -1.</summary>
        public int RightIndex => IndexIn(CardColumn.Right);

        private int IndexIn(CardColumn column)
        {
            if (Result != CardSelectResult.Match && Result != CardSelectResult.Mismatch &&
                Result != CardSelectResult.RoundComplete) return -1;
            if (Pressed.Column == column) return Pressed.Index;
            return Previous.HasValue && Previous.Value.Column == column ? Previous.Value.Index : -1;
        }
    }

    /// <summary>
    /// Ошибка: показан узел левой карточки (картинка), выбран узел правой (название) —
    /// независимо от того, с какого столбца начал игрок.
    /// </summary>
    public readonly struct CardMistake
    {
        public string ShownKnotId { get; }
        public string ChosenKnotId { get; }

        /// <summary>С какого столбца игрок начал эту пару.</summary>
        public CardColumn FirstColumn { get; }

        public CardMistake(string shownKnotId, string chosenKnotId, CardColumn firstColumn)
        {
            ShownKnotId = shownKnotId;
            ChosenKnotId = chosenKnotId;
            FirstColumn = firstColumn;
        }
    }

    /// <summary>Пара узлов, которые путали (без направления), и сколько раз.</summary>
    public readonly struct KnotConfusion
    {
        public string KnotA { get; }
        public string KnotB { get; }
        public int Count { get; }

        public KnotConfusion(string knotA, string knotB, int count)
        {
            KnotA = knotA;
            KnotB = knotB;
            Count = count;
        }
    }

    /// <summary>Итог раунда.</summary>
    public sealed class CardRoundSummary
    {
        public int MistakeCount { get; }

        /// <summary>Пары, которые путали: по убыванию числа ошибок, при равенстве — в порядке первой ошибки.</summary>
        public IReadOnlyList<KnotConfusion> ConfusedPairs { get; }

        public CardRoundSummary(int mistakeCount, IReadOnlyList<KnotConfusion> confusedPairs)
        {
            MistakeCount = mistakeCount;
            ConfusedPairs = confusedPairs;
        }
    }

    /// <summary>
    /// Состояние раунда: два столбца карточек, выделение, оставшиеся пары, журнал ошибок.
    /// Чистая логика — представление только вызывает <see cref="Select"/> и показывает результат.
    /// </summary>
    public sealed class CardRound
    {
        private readonly List<RoundCard> _left;
        private readonly List<RoundCard> _right;
        private readonly List<CardMistake> _mistakes = new List<CardMistake>();
        private readonly Dictionary<string, string> _titles = new Dictionary<string, string>(StringComparer.Ordinal);

        public IReadOnlyList<RoundCard> Left => _left;
        public IReadOnlyList<RoundCard> Right => _right;

        /// <summary>Выделенная карточка или null.</summary>
        public CardRef? Selected { get; private set; }

        public bool MemoryMode { get; set; }
        private bool _waitingForCover;
        public void CoverMismatch() => _waitingForCover = false;

        public int RemainingPairs { get; private set; }
        public int MistakeCount => _mistakes.Count;
        public IReadOnlyList<CardMistake> Mistakes => _mistakes;
        public bool IsComplete => RemainingPairs == 0;

        public CardRound(IReadOnlyList<RoundCard> left, IReadOnlyList<RoundCard> right)
        {
            if (left == null) throw new ArgumentNullException(nameof(left));
            if (right == null) throw new ArgumentNullException(nameof(right));
            if (left.Count != right.Count)
                throw new ArgumentException("В столбцах должно быть одинаковое число карточек.");

            _left = new List<RoundCard>(left);
            _right = new List<RoundCard>(right);

            foreach (var card in _left)
            {
                if (_titles.ContainsKey(card.KnotId))
                    throw new ArgumentException($"Узел «{card.KnotId}» дважды в левом столбце.");
                _titles[card.KnotId] = card.Title;
            }

            var rightIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var card in _right)
            {
                if (!rightIds.Add(card.KnotId))
                    throw new ArgumentException($"Узел «{card.KnotId}» дважды в правом столбце.");
                if (!_titles.ContainsKey(card.KnotId))
                    throw new ArgumentException($"У правой карточки «{card.KnotId}» нет пары слева.");
            }

            RemainingPairs = _left.Count;
        }

        /// <summary>Название узла этого раунда по идентификатору (для итога «Чаще всего путаешь»).</summary>
        public string TitleOf(string knotId) => knotId != null && _titles.TryGetValue(knotId, out var t) ? t : knotId;

        public RoundCard CardAt(CardRef card) => Column(card.Column)[card.Index];

        public CardSelectOutcome Select(CardColumn column, int index)
        {
            var cards = Column(column);
            if (index < 0 || index >= cards.Count)
                throw new ArgumentOutOfRangeException(nameof(index), index, $"В столбце {cards.Count} карточек.");

            var pressed = new CardRef(column, index);
            var previous = Selected;

            if (_waitingForCover || IsComplete || cards[index].Removed)
                return new CardSelectOutcome(CardSelectResult.Ignored, pressed, previous);

            if (!previous.HasValue)
            {
                Selected = pressed;
                return new CardSelectOutcome(CardSelectResult.Selected, pressed, null);
            }

            var prev = previous.Value;
            if (MemoryMode && prev.Equals(pressed))
                return new CardSelectOutcome(CardSelectResult.Ignored, pressed, prev);

            if (prev.Equals(pressed))
            {
                Selected = null;
                return new CardSelectOutcome(CardSelectResult.Deselected, pressed, prev);
            }

            if (!MemoryMode && prev.Column == column)
            {
                Selected = pressed;
                return new CardSelectOutcome(CardSelectResult.Moved, pressed, prev);
            }

            Selected = null;
            // В режиме памяти обе открытые карточки могут оказаться из одного столбца.
            var leftCard = CardAt(column == CardColumn.Left ? pressed : prev);
            var rightCard = CardAt(column == CardColumn.Left ? prev : pressed);

            if (leftCard.KnotId == rightCard.KnotId)
            {
                leftCard.Removed = true;
                rightCard.Removed = true;
                RemainingPairs--;
                var result = IsComplete ? CardSelectResult.RoundComplete : CardSelectResult.Match;
                return new CardSelectOutcome(result, pressed, prev);
            }

            _waitingForCover = MemoryMode;
            _mistakes.Add(new CardMistake(leftCard.KnotId, rightCard.KnotId, prev.Column));
            return new CardSelectOutcome(CardSelectResult.Mismatch, pressed, prev);
        }

        public CardRoundSummary Summarize()
        {
            var order = new List<(string a, string b)>();
            var counts = new Dictionary<(string a, string b), int>();
            foreach (var mistake in _mistakes)
            {
                var key = string.CompareOrdinal(mistake.ShownKnotId, mistake.ChosenKnotId) <= 0
                    ? (mistake.ShownKnotId, mistake.ChosenKnotId)
                    : (mistake.ChosenKnotId, mistake.ShownKnotId);
                if (counts.TryGetValue(key, out var n)) counts[key] = n + 1;
                else
                {
                    counts[key] = 1;
                    order.Add(key);
                }
            }

            var pairs = new List<KnotConfusion>(order.Count);
            foreach (var key in order) pairs.Add(new KnotConfusion(key.a, key.b, counts[key]));

            // Устойчивая сортировка: при равном числе — в порядке первой ошибки.
            var sorted = new List<KnotConfusion>(pairs.Count);
            for (var i = 0; i < pairs.Count; i++)
            {
                var at = sorted.Count;
                while (at > 0 && sorted[at - 1].Count < pairs[i].Count) at--;
                sorted.Insert(at, pairs[i]);
            }

            return new CardRoundSummary(_mistakes.Count, sorted);
        }

        private List<RoundCard> Column(CardColumn column) => column == CardColumn.Left ? _left : _right;
    }
}
