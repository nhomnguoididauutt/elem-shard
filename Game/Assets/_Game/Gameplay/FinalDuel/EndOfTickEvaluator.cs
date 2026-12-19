using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Session;

namespace Arena.Gameplay
{
    public readonly struct MatchRankingEntry
    {
        public int Rank { get; }
        public bool IsSharedRank { get; }
        public PlayerId PlayerId { get; }
        public string DisplayName { get; }
        public int SlotIndex { get; }
        public int Kills { get; }
        public int Level { get; }
        public float TotalPlayerDamageDealt { get; }
        public bool KilledBoss { get; }
        public bool IsSurvivor { get; }

        public MatchRankingEntry(
            int rank,
            bool isSharedRank,
            PlayerId playerId,
            string displayName,
            int slotIndex,
            int kills,
            int level,
            float totalPlayerDamageDealt,
            bool killedBoss,
            bool isSurvivor)
        {
            Rank = rank;
            IsSharedRank = isSharedRank;
            PlayerId = playerId;
            DisplayName = displayName ?? string.Empty;
            SlotIndex = slotIndex;
            Kills = kills;
            Level = level;
            TotalPlayerDamageDealt = totalPlayerDamageDealt;
            KilledBoss = killedBoss;
            IsSurvivor = isSurvivor;
        }
    }

    public readonly struct EndOfTickOutcome
    {
        public RoomState NextRoomState { get; }
        public bool EnteredFinalDuel { get; }
        public bool MatchEnded { get; }
        public IReadOnlyList<MatchRankingEntry> Rankings { get; }

        public EndOfTickOutcome(
            RoomState nextRoomState,
            bool enteredFinalDuel,
            bool matchEnded,
            IReadOnlyList<MatchRankingEntry> rankings)
        {
            NextRoomState = nextRoomState;
            EnteredFinalDuel = enteredFinalDuel;
            MatchEnded = matchEnded;
            Rankings = rankings ?? Array.Empty<MatchRankingEntry>();
        }
    }

    public static class EndOfTickEvaluator
    {
        public static EndOfTickOutcome Evaluate(
            RoomState currentRoomState,
            IReadOnlyList<CombatantState> combatants,
            RevivalSystem revival)
        {
            if (currentRoomState != RoomState.Playing && currentRoomState != RoomState.FinalDuel)
            {
                return new EndOfTickOutcome(currentRoomState, false, false, Array.Empty<MatchRankingEntry>());
            }

            var players = new List<CombatantState>();
            var diedThisTick = new List<CombatantState>();
            bool inFinalDuel = currentRoomState == RoomState.FinalDuel;

            if (combatants != null)
            {
                for (int i = 0; i < combatants.Count; i++)
                {
                    CombatantState c = combatants[i];
                    if (c == null || c.IsBoss)
                    {
                        continue;
                    }

                    players.Add(c);
                    if (c.HasPendingDeathProcessing)
                    {
                        revival?.ProcessPendingDeath(c, inFinalDuel);
                    }

                    if (c.DiedThisTick)
                    {
                        diedThisTick.Add(c);
                    }
                }
            }

            int aliveCount = 0;
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].IsAlive)
                {
                    aliveCount += 1;
                }
            }

            EndOfTickOutcome outcome;
            if (aliveCount >= 3)
            {
                outcome = new EndOfTickOutcome(currentRoomState, false, false, Array.Empty<MatchRankingEntry>());
            }
            else if (aliveCount == 2)
            {
                bool enteringDuel = currentRoomState != RoomState.FinalDuel;
                revival?.LockForFinalDuel(players);
                outcome = new EndOfTickOutcome(RoomState.FinalDuel, enteringDuel, false, Array.Empty<MatchRankingEntry>());
            }
            else
            {
                // aliveCount is 1 or 0 -> Match ends immediately (4 -> 1 skips FinalDuel per BA 5.2).
                IReadOnlyList<MatchRankingEntry> rankings = BuildRankings(players, diedThisTick);
                outcome = new EndOfTickOutcome(RoomState.Results, false, true, rankings);
            }

            for (int i = 0; i < players.Count; i++)
            {
                players[i].DiedThisTick = false;
            }

            return outcome;
        }

        private static IReadOnlyList<MatchRankingEntry> BuildRankings(List<CombatantState> players, List<CombatantState> diedThisTick)
        {
            var finalGroup = new HashSet<PlayerId>();
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].IsAlive)
                {
                    finalGroup.Add(players[i].PlayerId);
                }
            }

            // If 0 alive, the players who died together on the final tick compete for Rank 1 by tie-break metrics.
            if (finalGroup.Count == 0)
            {
                for (int i = 0; i < diedThisTick.Count; i++)
                {
                    finalGroup.Add(diedThisTick[i].PlayerId);
                }
            }

            players.Sort((a, b) =>
            {
                int aTier = GetTier(a, finalGroup);
                int bTier = GetTier(b, finalGroup);
                if (aTier != bTier)
                {
                    return bTier.CompareTo(aTier);
                }

                // Exact BA 5.2 tie-break order: Kills -> Level -> TotalPlayerDamageDealt (never EntityId).
                int killsCmp = b.Kills.CompareTo(a.Kills);
                if (killsCmp != 0)
                {
                    return killsCmp;
                }

                int levelCmp = b.Level.CompareTo(a.Level);
                if (levelCmp != 0)
                {
                    return levelCmp;
                }

                int dmgCmp = CompareDamage(b.TotalPlayerDamageDealt, a.TotalPlayerDamageDealt);
                if (dmgCmp != 0)
                {
                    return dmgCmp;
                }

                // Eliminated later ranks higher among non-finalists.
                return b.EliminatedOrder.CompareTo(a.EliminatedOrder);
            });

            var result = new List<MatchRankingEntry>(players.Count);
            int[] ranks = new int[players.Count];
            for (int i = 0; i < players.Count; i++)
            {
                if (i > 0 && IsExactTie(players[i - 1], players[i], finalGroup))
                {
                    ranks[i] = ranks[i - 1];
                }
                else
                {
                    ranks[i] = i + 1;
                }
            }

            for (int i = 0; i < players.Count; i++)
            {
                bool shared = (i > 0 && ranks[i] == ranks[i - 1]) || (i + 1 < players.Count && ranks[i] == ranks[i + 1]);
                CombatantState p = players[i];
                result.Add(new MatchRankingEntry(
                    ranks[i],
                    shared,
                    p.PlayerId,
                    p.DisplayName,
                    p.SlotIndex,
                    p.Kills,
                    p.Level,
                    p.TotalPlayerDamageDealt,
                    p.KilledBoss,
                    p.IsAlive
                ));
            }

            return result;
        }

        private static int GetTier(CombatantState p, HashSet<PlayerId> finalGroup)
        {
            if (p.IsAlive) return 3;
            if (finalGroup.Contains(p.PlayerId)) return 2;
            if (p.DiedInFinalDuel) return 1;
            return 0;
        }

        private static bool IsExactTie(CombatantState a, CombatantState b, HashSet<PlayerId> finalGroup)
        {
            return GetTier(a, finalGroup) == GetTier(b, finalGroup) &&
                   a.Kills == b.Kills &&
                   a.Level == b.Level &&
                   CompareDamage(a.TotalPlayerDamageDealt, b.TotalPlayerDamageDealt) == 0 &&
                   (GetTier(a, finalGroup) >= 2 || a.EliminatedOrder == b.EliminatedOrder);
        }

        private static int CompareDamage(float a, float b)
        {
            if (MathF.Abs(a - b) <= 0.01f)
            {
                return 0;
            }

            return a.CompareTo(b);
        }
    }
}
