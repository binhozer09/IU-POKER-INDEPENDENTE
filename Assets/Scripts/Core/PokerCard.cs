using System;

namespace IUPoker.Core
{
    public enum Suit
    {
        Clubs,
        Diamonds,
        Hearts,
        Spades
    }

    public enum Rank
    {
        Two = 2, Three, Four, Five, Six, Seven, Eight, Nine, Ten,
        Jack, Queen, King, Ace
    }

    [Serializable]
    public struct PokerCard : IEquatable<PokerCard>
    {
        public Suit Suit { get; private set; }
        public Rank Rank { get; private set; }

        public PokerCard(Suit suit, Rank rank)
        {
            Suit = suit;
            Rank = rank;
        }

        public bool Equals(PokerCard other) => Suit == other.Suit && Rank == other.Rank;
        public override bool Equals(object obj) => obj is PokerCard other && Equals(other);
        public override int GetHashCode() => ((int)Suit * 31) ^ (int)Rank;

        public override string ToString()
        {
            string rank = Rank switch
            {
                Rank.Jack => "J",
                Rank.Queen => "Q",
                Rank.King => "K",
                Rank.Ace => "A",
                Rank.Ten => "10",
                _ => ((int)Rank).ToString()
            };

            string suit = Suit switch
            {
                Suit.Clubs => "♣",
                Suit.Diamonds => "♦",
                Suit.Hearts => "♥",
                Suit.Spades => "♠",
                _ => "?"
            };

            return rank + suit;
        }
    }
}
