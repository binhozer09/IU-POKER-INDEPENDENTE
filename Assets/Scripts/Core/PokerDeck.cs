using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace IUPoker.Core
{
    public sealed class PokerDeck
    {
        private readonly List<PokerCard> cards = new List<PokerCard>(52);
        private int nextCard;

        public int Remaining => cards.Count - nextCard;

        public PokerDeck()
        {
            ResetAndShuffle();
        }

        public void ResetAndShuffle()
        {
            cards.Clear();
            nextCard = 0;

            foreach (Suit suit in Enum.GetValues(typeof(Suit)))
            {
                for (int rank = (int)Rank.Two; rank <= (int)Rank.Ace; rank++)
                    cards.Add(new PokerCard(suit, (Rank)rank));
            }

            // Fisher-Yates shuffle using a cryptographic random source.
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                for (int i = cards.Count - 1; i > 0; i--)
                {
                    int j = GetRandomInt(rng, i + 1);
                    PokerCard temp = cards[i];
                    cards[i] = cards[j];
                    cards[j] = temp;
                }
            }
        }

        public PokerCard Draw()
        {
            if (nextCard >= cards.Count)
                throw new InvalidOperationException("O baralho acabou.");

            return cards[nextCard++];
        }

        private static int GetRandomInt(RandomNumberGenerator rng, int maxExclusive)
        {
            if (maxExclusive <= 0) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            byte[] bytes = new byte[4];
            uint limit = uint.MaxValue - (uint.MaxValue % (uint)maxExclusive);
            uint value;
            do
            {
                rng.GetBytes(bytes);
                value = BitConverter.ToUInt32(bytes, 0);
            } while (value >= limit);

            return (int)(value % (uint)maxExclusive);
        }
    }
}
