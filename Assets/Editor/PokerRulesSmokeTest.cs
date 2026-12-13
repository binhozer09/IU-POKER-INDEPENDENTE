using System;
using System.Collections.Generic;
using System.Linq;
using IUPoker.Core;
using UnityEditor;
using UnityEngine;

namespace IUPoker.Editor
{
    public static class PokerRulesSmokeTest
    {
        [MenuItem("IU POKER/Run Rules Smoke Test")]
        public static void Run()
        {
            var deck = new PokerDeck();
            var cards = new HashSet<PokerCard>();
            for (int i = 0; i < 52; i++)
                if (!cards.Add(deck.Draw()))
                    throw new InvalidOperationException("O baralho contém cartas duplicadas.");

            var players = new List<PokerPlayer>
            {
                new PokerPlayer("p1", "Teste 1", 5000),
                new PokerPlayer("p2", "Teste 2", 5000),
                new PokerPlayer("p3", "Teste 3", 5000)
            };
            var table = new PokerTable(players, 10, 20);
            table.StartHand(0);
            if (players.Any(p => p.HoleCards.Count != 2))
                throw new InvalidOperationException("Cada jogador deve receber duas cartas.");

            // Pre-flop: call, small blind call, big blind check.
            table.ApplyAction(0, PlayerActionType.Call);
            table.ApplyAction(1, PlayerActionType.Call);
            table.ApplyAction(2, PlayerActionType.Check);
            if (table.CommunityCards.Count != 3)
                throw new InvalidOperationException("O flop não foi distribuído.");

            // Check through flop, turn and river.
            while (!table.IsHandComplete)
            {
                if (table.Street == BettingStreet.Showdown)
                {
                    table.AwardPot();
                    break;
                }
                table.ApplyAction(table.CurrentPlayerIndex, PlayerActionType.Check);
            }

            if (!table.IsHandComplete || table.Pot != 0)
                throw new InvalidOperationException("A mão não foi encerrada ou o pote não foi distribuído.");
            if (players.Sum(p => p.Chips) != 15000)
                throw new InvalidOperationException("A quantidade total de fichas foi alterada.");

            Debug.Log("IU POKER: smoke test básico aprovado (baralho, distribuição, streets e pote).");

            // Six-seat full hand: every street must complete and conserve all chips.
            var sixPlayers = Enumerable.Range(0, 6)
                .Select(i => new PokerPlayer("six" + i, "Jogador " + i, 5000)).ToList();
            var sixTable = new PokerTable(sixPlayers, 10, 20);
            sixTable.StartHand(0);
            if (sixPlayers.Any(p => p.HoleCards.Count != 2))
                throw new InvalidOperationException("A mesa de seis lugares não distribuiu duas cartas por jogador.");
            int safety = 0;
            while (!sixTable.IsHandComplete && safety++ < 100)
            {
                int seat = sixTable.CurrentPlayerIndex;
                int call = sixTable.GetCallAmount(seat);
                sixTable.ApplyAction(seat, call == 0 ? PlayerActionType.Check : (sixPlayers[seat].Chips <= call ? PlayerActionType.AllIn : PlayerActionType.Call));
            }
            if (!sixTable.IsHandComplete || sixTable.Pot != 0 || sixPlayers.Sum(p => p.Chips) != 30000)
                throw new InvalidOperationException("A mão completa de seis jogadores falhou ou alterou o total de fichas.");

            // A short all-in increase must not reopen raising for a player who already acted.
            var reopenPlayers = new List<PokerPlayer>
            {
                new PokerPlayer("reopen0", "Caller", 500),
                new PokerPlayer("reopen1", "Short stack", 25),
                new PokerPlayer("reopen2", "Big blind", 500)
            };
            var reopenTable = new PokerTable(reopenPlayers, 10, 20);
            reopenTable.StartHand(0);
            reopenTable.ApplyAction(0, PlayerActionType.Call);
            reopenTable.ApplyAction(1, PlayerActionType.AllIn);
            reopenTable.ApplyAction(2, PlayerActionType.Call);
            bool shortRaiseRejected = false;
            try { reopenTable.ApplyAction(0, PlayerActionType.Raise, 45); }
            catch (InvalidOperationException) { shortRaiseRejected = true; }
            if (!shortRaiseRejected)
                throw new InvalidOperationException("Um all-in curto reabriu indevidamente o direito de aumentar.");
            reopenTable.ApplyAction(0, PlayerActionType.Call);

            // Side-pot test: 50 main contribution and 60 additional from two players.
            var shortPlayers = new List<PokerPlayer>
            {
                new PokerPlayer("short", "Short stack", 50),
                new PokerPlayer("mid", "Middle stack", 110),
                new PokerPlayer("deep", "Deep stack", 200)
            };
            var sidePotTable = new PokerTable(shortPlayers, 10, 20);
            sidePotTable.StartHand(0);
            sidePotTable.ApplyAction(0, PlayerActionType.AllIn);
            sidePotTable.ApplyAction(1, PlayerActionType.Call);
            sidePotTable.ApplyAction(2, PlayerActionType.Call);
            sidePotTable.ApplyAction(sidePotTable.CurrentPlayerIndex, PlayerActionType.AllIn);
            sidePotTable.ApplyAction(sidePotTable.CurrentPlayerIndex, PlayerActionType.Call);
            safety = 0;
            while (!sidePotTable.IsHandComplete && safety++ < 100)
                sidePotTable.ApplyAction(sidePotTable.CurrentPlayerIndex, PlayerActionType.Check);
            if (!sidePotTable.IsHandComplete || sidePotTable.Pot != 0 || shortPlayers.Sum(p => p.Chips) != 360)
                throw new InvalidOperationException("A distribuição de pote principal e pote paralelo falhou.");

            AssertCategory(new[] {
                new PokerCard(Suit.Spades, Rank.Ace), new PokerCard(Suit.Spades, Rank.King),
                new PokerCard(Suit.Spades, Rank.Queen), new PokerCard(Suit.Spades, Rank.Jack),
                new PokerCard(Suit.Spades, Rank.Ten)
            }, HandCategory.StraightFlush);
            AssertCategory(new[] {
                new PokerCard(Suit.Clubs, Rank.Ace), new PokerCard(Suit.Diamonds, Rank.Two),
                new PokerCard(Suit.Hearts, Rank.Three), new PokerCard(Suit.Spades, Rank.Four),
                new PokerCard(Suit.Clubs, Rank.Five)
            }, HandCategory.Straight);
            AssertCategory(new[] {
                new PokerCard(Suit.Clubs, Rank.Nine), new PokerCard(Suit.Diamonds, Rank.Nine),
                new PokerCard(Suit.Hearts, Rank.Nine), new PokerCard(Suit.Spades, Rank.Nine),
                new PokerCard(Suit.Clubs, Rank.Two)
            }, HandCategory.FourOfAKind);

            AssertCategory(new[] {
                new PokerCard(Suit.Clubs, Rank.Two), new PokerCard(Suit.Diamonds, Rank.Five),
                new PokerCard(Suit.Hearts, Rank.Seven), new PokerCard(Suit.Spades, Rank.Nine),
                new PokerCard(Suit.Clubs, Rank.King)
            }, HandCategory.HighCard);
            AssertCategory(new[] {
                new PokerCard(Suit.Clubs, Rank.Two), new PokerCard(Suit.Diamonds, Rank.Two),
                new PokerCard(Suit.Hearts, Rank.Seven), new PokerCard(Suit.Spades, Rank.Nine),
                new PokerCard(Suit.Clubs, Rank.King)
            }, HandCategory.OnePair);
            AssertCategory(new[] {
                new PokerCard(Suit.Clubs, Rank.Two), new PokerCard(Suit.Diamonds, Rank.Two),
                new PokerCard(Suit.Hearts, Rank.Seven), new PokerCard(Suit.Spades, Rank.Seven),
                new PokerCard(Suit.Clubs, Rank.King)
            }, HandCategory.TwoPair);
            AssertCategory(new[] {
                new PokerCard(Suit.Clubs, Rank.Two), new PokerCard(Suit.Diamonds, Rank.Two),
                new PokerCard(Suit.Hearts, Rank.Two), new PokerCard(Suit.Spades, Rank.Nine),
                new PokerCard(Suit.Clubs, Rank.King)
            }, HandCategory.ThreeOfAKind);
            AssertCategory(new[] {
                new PokerCard(Suit.Clubs, Rank.Two), new PokerCard(Suit.Clubs, Rank.Five),
                new PokerCard(Suit.Clubs, Rank.Seven), new PokerCard(Suit.Clubs, Rank.Nine),
                new PokerCard(Suit.Clubs, Rank.King)
            }, HandCategory.Flush);
            AssertCategory(new[] {
                new PokerCard(Suit.Clubs, Rank.Two), new PokerCard(Suit.Diamonds, Rank.Two),
                new PokerCard(Suit.Hearts, Rank.Two), new PokerCard(Suit.Spades, Rank.King),
                new PokerCard(Suit.Clubs, Rank.King)
            }, HandCategory.FullHouse);
            Debug.Log("IU POKER: testes de mesa de seis lugares, pote paralelo e nove categorias de mãos aprovados.");
        }

        private static void AssertCategory(IEnumerable<PokerCard> cards, HandCategory expected)
        {
            HandValue value = PokerHandEvaluator.EvaluateBest(cards);
            if (value.Category != expected)
                throw new InvalidOperationException("Categoria incorreta: esperado " + expected + ", recebido " + value.Category + ".");
        }
    }
}