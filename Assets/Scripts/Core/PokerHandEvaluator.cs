using System;
using System.Collections.Generic;
using System.Linq;

namespace IUPoker.Core
{
    public enum HandCategory
    {
        HighCard = 0,
        OnePair = 1,
        TwoPair = 2,
        ThreeOfAKind = 3,
        Straight = 4,
        Flush = 5,
        FullHouse = 6,
        FourOfAKind = 7,
        StraightFlush = 8
    }

    public sealed class HandValue : IComparable<HandValue>
    {
        public HandCategory Category { get; }
        public IReadOnlyList<int> TieBreakers { get; }

        public HandValue(HandCategory category, IEnumerable<int> tieBreakers)
        {
            Category = category;
            TieBreakers = tieBreakers.ToArray();
        }

        public int CompareTo(HandValue other)
        {
            if (other == null) return 1;
            int category = Category.CompareTo(other.Category);
            if (category != 0) return category;

            for (int i = 0; i < Math.Min(TieBreakers.Count, other.TieBreakers.Count); i++)
            {
                int comparison = TieBreakers[i].CompareTo(other.TieBreakers[i]);
                if (comparison != 0) return comparison;
            }

            return TieBreakers.Count.CompareTo(other.TieBreakers.Count);
        }

        public override string ToString() => Category + " [" + string.Join(",", TieBreakers) + "]";
    }

    public static class PokerHandEvaluator
    {
        // Evaluates the best five-card hand from 5 to 7 available cards.
        public static HandValue EvaluateBest(IEnumerable<PokerCard> source)
        {
            List<PokerCard> cards = source.ToList();
            if (cards.Count < 5 || cards.Count > 7)
                throw new ArgumentException("A avaliação exige de 5 a 7 cartas.");

            HandValue best = null;
            foreach (int[] indexes in Combinations(cards.Count, 5))
            {
                List<PokerCard> five = indexes.Select(i => cards[i]).ToList();
                HandValue value = EvaluateFive(five);
                if (best == null || value.CompareTo(best) > 0) best = value;
            }

            return best;
        }

        private static HandValue EvaluateFive(IReadOnlyList<PokerCard> cards)
        {
            int[] ranks = cards.Select(c => (int)c.Rank).OrderByDescending(x => x).ToArray();
            bool flush = cards.All(c => c.Suit == cards[0].Suit);
            int straightHigh = StraightHigh(ranks);

            var groups = ranks.GroupBy(x => x)
                .Select(g => new { Rank = g.Key, Count = g.Count() })
                .OrderByDescending(g => g.Count)
                .ThenByDescending(g => g.Rank)
                .ToList();

            if (flush && straightHigh > 0)
                return new HandValue(HandCategory.StraightFlush, new[] { straightHigh });

            if (groups[0].Count == 4)
                return new HandValue(HandCategory.FourOfAKind, new[] { groups[0].Rank, groups[1].Rank });

            if (groups[0].Count == 3 && groups[1].Count == 2)
                return new HandValue(HandCategory.FullHouse, new[] { groups[0].Rank, groups[1].Rank });

            if (flush)
                return new HandValue(HandCategory.Flush, ranks);

            if (straightHigh > 0)
                return new HandValue(HandCategory.Straight, new[] { straightHigh });

            if (groups[0].Count == 3)
                return new HandValue(HandCategory.ThreeOfAKind,
                    new[] { groups[0].Rank }.Concat(groups.Skip(1).Select(g => g.Rank).OrderByDescending(x => x)));

            if (groups[0].Count == 2 && groups[1].Count == 2)
                return new HandValue(HandCategory.TwoPair,
                    new[] { Math.Max(groups[0].Rank, groups[1].Rank), Math.Min(groups[0].Rank, groups[1].Rank), groups[2].Rank });

            if (groups[0].Count == 2)
                return new HandValue(HandCategory.OnePair,
                    new[] { groups[0].Rank }.Concat(groups.Skip(1).Select(g => g.Rank).OrderByDescending(x => x)));

            return new HandValue(HandCategory.HighCard, ranks);
        }

        private static int StraightHigh(IEnumerable<int> descendingRanks)
        {
            List<int> unique = descendingRanks.Distinct().OrderByDescending(x => x).ToList();
            // Ace can also be used below a two in the wheel: A-2-3-4-5.
            if (unique.Contains(14)) unique.Add(1);

            int run = 1;
            for (int i = 1; i < unique.Count; i++)
            {
                if (unique[i - 1] - unique[i] == 1)
                {
                    run++;
                    if (run >= 5) return unique[i - 4];
                }
                else run = 1;
            }

            return 0;
        }

        private static IEnumerable<int[]> Combinations(int n, int k)
        {
            int[] indexes = Enumerable.Range(0, k).ToArray();
            while (true)
            {
                yield return (int[])indexes.Clone();
                int i = k - 1;
                while (i >= 0 && indexes[i] == n - k + i) i--;
                if (i < 0) yield break;
                indexes[i]++;
                for (int j = i + 1; j < k; j++) indexes[j] = indexes[j - 1] + 1;
            }
        }
    }
}
