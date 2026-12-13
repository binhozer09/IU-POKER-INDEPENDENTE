using System;
using System.Collections.Generic;
using System.Linq;

namespace IUPoker.Core
{
    public enum PlayerActionType { Fold, Check, Call, Bet, Raise, AllIn }
    public enum BettingStreet { PreFlop, Flop, Turn, River, Showdown, Complete }

    [Serializable]
    public sealed class PokerPlayer
    {
        public string Id { get; }
        public string DisplayName { get; }
        public int Chips { get; internal set; }
        public int CurrentBet { get; internal set; }
        public int TotalContribution { get; internal set; }
        public bool Folded { get; internal set; }
        public bool AllIn { get; internal set; }
        public List<PokerCard> HoleCards { get; } = new List<PokerCard>(2);

        public PokerPlayer(string id, string displayName, int startingChips)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("ID obrigatório.");
            if (startingChips < 0) throw new ArgumentOutOfRangeException(nameof(startingChips));
            Id = id;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? "Jogador" : displayName;
            Chips = startingChips;
        }
    }

    public sealed class PokerTable
    {
        private readonly List<PokerPlayer> players;
        private readonly bool[] actedThisStreet;
        private readonly List<PokerCard> communityCards = new List<PokerCard>(5);
        private PokerDeck deck;
        private int currentBet;
        private int lastFullRaise;
        private int dealerIndex;

        public IReadOnlyList<PokerPlayer> Players => players;
        public IReadOnlyList<PokerCard> CommunityCards => communityCards;
        public BettingStreet Street { get; private set; }
        public int Pot { get; private set; }
        public int SmallBlind { get; }
        public int BigBlind { get; }
        public int CurrentBet => currentBet;
        public int CurrentPlayerIndex { get; private set; }
        public int GetCallAmount(int playerIndex) => Math.Max(0, currentBet - players[playerIndex].CurrentBet);
        public int GetMinimumRaiseTo() => currentBet + lastFullRaise;
        public bool CanRaise(int playerIndex) => !players[playerIndex].Folded && !players[playerIndex].AllIn && !actedThisStreet[playerIndex] && players[playerIndex].Chips > GetCallAmount(playerIndex) && players[playerIndex].CurrentBet + players[playerIndex].Chips > currentBet && players.Where((p, i) => i != playerIndex && !p.Folded && !p.AllIn).Any();
        public bool IsHandComplete => Street == BettingStreet.Complete;

        public PokerTable(IEnumerable<PokerPlayer> seatedPlayers, int smallBlind, int bigBlind)
        {
            players = seatedPlayers?.ToList() ?? throw new ArgumentNullException(nameof(seatedPlayers));
            if (players.Count < 3 || players.Count > 6)
                throw new ArgumentException("A mesa aceita de 3 a 6 jogadores.");
            if (players.Select(p => p.Id).Distinct().Count() != players.Count)
                throw new ArgumentException("IDs de jogadores devem ser únicos.");
            if (smallBlind <= 0 || bigBlind < smallBlind)
                throw new ArgumentException("Blinds inválidos.");

            SmallBlind = smallBlind;
            BigBlind = bigBlind;
            actedThisStreet = new bool[players.Count];
        }

        public void StartHand(int dealerSeat)
        {
            if (dealerSeat < 0 || dealerSeat >= players.Count) throw new ArgumentOutOfRangeException(nameof(dealerSeat));
            if (players.Count(p => p.Chips > 0) < 2)
                throw new InvalidOperationException("Não há jogadores suficientes com fichas.");

            dealerIndex = dealerSeat;
            deck = new PokerDeck();
            communityCards.Clear();
            Pot = 0;
            currentBet = 0;
            lastFullRaise = BigBlind;
            Array.Clear(actedThisStreet, 0, actedThisStreet.Length);

            foreach (PokerPlayer player in players)
            {
                player.HoleCards.Clear();
                player.CurrentBet = 0;
                player.TotalContribution = 0;
                player.Folded = player.Chips == 0;
                player.AllIn = false;
            }

            for (int round = 0; round < 2; round++)
                foreach (int index in ActiveSeatOrder(dealerIndex))
                    if (!players[index].Folded) players[index].HoleCards.Add(deck.Draw());

            int smallIndex = NextEligible(dealerIndex);
            int bigIndex = NextEligible(smallIndex);
            PostBlind(smallIndex, SmallBlind);
            PostBlind(bigIndex, BigBlind);
            currentBet = players.Max(p => p.CurrentBet);
            Street = BettingStreet.PreFlop;
            CurrentPlayerIndex = NextActionable(bigIndex);
            if (ActionableCount() == 0) RunOutAndShowdown();
        }

        public void ApplyAction(int playerIndex, PlayerActionType action, int raiseToTotal = 0)
        {
            if (Street == BettingStreet.Showdown || Street == BettingStreet.Complete)
                throw new InvalidOperationException("A rodada de apostas terminou.");
            if (playerIndex != CurrentPlayerIndex)
                throw new InvalidOperationException("Não é a vez deste jogador.");

            PokerPlayer player = players[playerIndex];
            if (player.Folded || player.AllIn) throw new InvalidOperationException("Jogador não pode agir.");
            int toCall = Math.Max(0, currentBet - player.CurrentBet);
            int previousBet = currentBet;
            if ((action == PlayerActionType.Bet || action == PlayerActionType.Raise) && actedThisStreet[playerIndex])
                throw new InvalidOperationException("Um all-in curto não reabre o direito de aumentar para quem já agiu.");

            switch (action)
            {
                case PlayerActionType.Fold:
                    player.Folded = true;
                    break;
                case PlayerActionType.Check:
                    if (toCall != 0) throw new InvalidOperationException("Não é possível passar: existe aposta a pagar.");
                    break;
                case PlayerActionType.Call:
                    if (toCall == 0) throw new InvalidOperationException("Não há aposta para pagar; use passar.");
                    Commit(player, toCall);
                    break;
                case PlayerActionType.Bet:
                case PlayerActionType.Raise:
                    if (raiseToTotal <= currentBet || raiseToTotal <= player.CurrentBet)
                        throw new InvalidOperationException("O valor deve superar a aposta atual.");
                    if (raiseToTotal - currentBet < lastFullRaise)
                        throw new InvalidOperationException("Aumento mínimo não atingido.");
                    if (raiseToTotal - player.CurrentBet > player.Chips)
                        throw new InvalidOperationException("Aposta maior que suas fichas. Use all-in.");
                    Commit(player, raiseToTotal - player.CurrentBet);
                    currentBet = player.CurrentBet;
                    lastFullRaise = currentBet - previousBet;
                    Array.Clear(actedThisStreet, 0, actedThisStreet.Length);
                    break;
                case PlayerActionType.AllIn:
                    if (player.Chips <= 0) throw new InvalidOperationException("Sem fichas.");
                    Commit(player, player.Chips);
                    if (player.CurrentBet > currentBet)
                    {
                        int raiseSize = player.CurrentBet - currentBet;
                        currentBet = player.CurrentBet;
                        if (raiseSize >= lastFullRaise)
                        {
                            lastFullRaise = raiseSize;
                            Array.Clear(actedThisStreet, 0, actedThisStreet.Length);
                        }
                    }
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(action));
            }

            actedThisStreet[playerIndex] = true;

            if (players.Count(p => !p.Folded) == 1)
            {
                AwardPot();
                return;
            }

            if (IsBettingRoundComplete())
            {
                if (Street == BettingStreet.River)
                {
                    Street = BettingStreet.Showdown;
                    AwardPot();
                    return;
                }
                AdvanceStreet();
                if (ActionableCount() == 0) RunOutAndShowdown();
                return;
            }

            CurrentPlayerIndex = NextActionable(playerIndex);
        }

        public void DealFlop()
        {
            RequireStreet(BettingStreet.PreFlop);
            deck.Draw();
            communityCards.Add(deck.Draw());
            communityCards.Add(deck.Draw());
            communityCards.Add(deck.Draw());
            ResetStreetBets(BettingStreet.Flop);
        }

        public void DealTurn()
        {
            RequireStreet(BettingStreet.Flop);
            deck.Draw();
            communityCards.Add(deck.Draw());
            ResetStreetBets(BettingStreet.Turn);
        }

        public void DealRiver()
        {
            RequireStreet(BettingStreet.Turn);
            deck.Draw();
            communityCards.Add(deck.Draw());
            ResetStreetBets(BettingStreet.River);
        }

        public IReadOnlyList<PokerPlayer> GetWinners()
        {
            PokerPlayer[] contenders = players.Where(p => !p.Folded).ToArray();
            if (contenders.Length == 1) return contenders;
            if (communityCards.Count != 5)
                throw new InvalidOperationException("O showdown exige cinco cartas comunitárias.");

            HandValue best = null;
            List<PokerPlayer> winners = new List<PokerPlayer>();
            foreach (PokerPlayer player in contenders)
            {
                HandValue value = PokerHandEvaluator.EvaluateBest(player.HoleCards.Concat(communityCards));
                int comparison = best == null ? 1 : value.CompareTo(best);
                if (comparison > 0) { best = value; winners.Clear(); winners.Add(player); }
                else if (comparison == 0) winners.Add(player);
            }
            return winners;
        }

        // Distributes main and side pots, including ties and folded contributions.
        public IReadOnlyDictionary<string, int> AwardPot()
        {
            var payouts = players.ToDictionary(p => p.Id, p => 0);
            PokerPlayer[] contenders = players.Where(p => !p.Folded).ToArray();
            if (contenders.Length == 0) throw new InvalidOperationException("Não há jogador elegível para receber o pote.");

            if (contenders.Length == 1)
            {
                contenders[0].Chips += Pot;
                payouts[contenders[0].Id] = Pot;
                Pot = 0;
                Street = BettingStreet.Complete;
                return payouts;
            }

            if (communityCards.Count != 5)
                throw new InvalidOperationException("Não é possível distribuir o pote antes do river.");

            // Return an unmatched top contribution before building side pots.
            // If only one player reached the highest contribution level, that excess was never called.
            int[] contributionLevels = players.Select(p => p.TotalContribution).Where(v => v > 0).Distinct().OrderBy(v => v).ToArray();
            if (contributionLevels.Length > 0)
            {
                int top = contributionLevels[contributionLevels.Length - 1];
                int topPrevious = contributionLevels.Length > 1 ? contributionLevels[contributionLevels.Length - 2] : 0;
                PokerPlayer[] topContributors = players.Where(p => p.TotalContribution >= top).ToArray();
                if (topContributors.Length == 1)
                {
                    PokerPlayer unmatched = topContributors[0];
                    int refund = top - topPrevious;
                    unmatched.TotalContribution -= refund;
                    unmatched.Chips += refund;
                    Pot -= refund;
                }
            }

            int previousLevel = 0;
            int[] levels = players.Select(p => p.TotalContribution).Where(v => v > 0).Distinct().OrderBy(v => v).ToArray();
            foreach (int level in levels)
            {
                int contributors = players.Count(p => p.TotalContribution >= level);
                int layer = (level - previousLevel) * contributors;
                PokerPlayer[] eligible = players.Where(p => !p.Folded && p.TotalContribution >= level).ToArray();
                previousLevel = level;
                if (layer <= 0 || eligible.Length == 0) continue;

                HandValue best = null;
                var winners = new List<PokerPlayer>();
                foreach (PokerPlayer player in eligible)
                {
                    HandValue value = PokerHandEvaluator.EvaluateBest(player.HoleCards.Concat(communityCards));
                    int comparison = best == null ? 1 : value.CompareTo(best);
                    if (comparison > 0) { best = value; winners.Clear(); winners.Add(player); }
                    else if (comparison == 0) winners.Add(player);
                }

                // Odd chips go to tied winners in clockwise order, starting left of the dealer.
                winners = winners.OrderBy(w => (players.IndexOf(w) - dealerIndex - 1 + players.Count) % players.Count).ToList();
                int share = layer / winners.Count;
                int remainder = layer % winners.Count;
                foreach (PokerPlayer winner in winners)
                {
                    int amount = share + (remainder > 0 ? 1 : 0);
                    winner.Chips += amount;
                    payouts[winner.Id] += amount;
                    if (remainder > 0) remainder--;
                }
            }

            Pot = 0;
            Street = BettingStreet.Complete;
            return payouts;
        }

        private bool IsBettingRoundComplete()
        {
            for (int i = 0; i < players.Count; i++)
            {
                PokerPlayer p = players[i];
                if (p.Folded || p.AllIn) continue;
                if (!actedThisStreet[i] || p.CurrentBet != currentBet) return false;
            }
            return true;
        }

        private void AdvanceStreet()
        {
            if (Street == BettingStreet.PreFlop) DealFlop();
            else if (Street == BettingStreet.Flop) DealTurn();
            else if (Street == BettingStreet.Turn) DealRiver();
        }

        private void RunOutAndShowdown()
        {
            while (communityCards.Count < 5)
            {
                deck.Draw();
                if (communityCards.Count == 0)
                {
                    communityCards.Add(deck.Draw());
                    communityCards.Add(deck.Draw());
                    communityCards.Add(deck.Draw());
                }
                else communityCards.Add(deck.Draw());
            }
            Street = BettingStreet.Showdown;
            AwardPot();
        }

        private int ActionableCount() => players.Count(p => !p.Folded && !p.AllIn);

        private void PostBlind(int seat, int amount) => Commit(players[seat], amount);

        private void Commit(PokerPlayer player, int amount)
        {
            int paid = Math.Min(amount, player.Chips);
            player.Chips -= paid;
            player.CurrentBet += paid;
            player.TotalContribution += paid;
            Pot += paid;
            if (player.Chips == 0) player.AllIn = true;
        }

        private void ResetStreetBets(BettingStreet nextStreet)
        {
            foreach (PokerPlayer player in players) player.CurrentBet = 0;
            currentBet = 0;
            lastFullRaise = BigBlind;
            Array.Clear(actedThisStreet, 0, actedThisStreet.Length);
            Street = nextStreet;
            CurrentPlayerIndex = NextActionable(dealerIndex);
        }

        private void RequireStreet(BettingStreet expected)
        {
            if (Street != expected) throw new InvalidOperationException("Etapa incorreta da mão.");
        }

        private IEnumerable<int> ActiveSeatOrder(int dealer)
        {
            for (int offset = 1; offset <= players.Count; offset++)
                yield return (dealer + offset) % players.Count;
        }

        private int NextEligible(int from)
        {
            for (int offset = 1; offset <= players.Count; offset++)
            {
                int index = (from + offset) % players.Count;
                if (players[index].Chips > 0) return index;
            }
            throw new InvalidOperationException("Nenhum jogador elegível.");
        }

        private int NextActionable(int from)
        {
            for (int offset = 1; offset <= players.Count; offset++)
            {
                int index = (from + offset) % players.Count;
                PokerPlayer p = players[index];
                if (!p.Folded && !p.AllIn && (!actedThisStreet[index] || p.CurrentBet < currentBet))
                    return index;
            }
            return from;
        }
    }
}