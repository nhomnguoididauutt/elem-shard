using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Session;

namespace Arena.Gameplay
{
    public sealed class K2ChainEntry
    {
        public uint EntryId { get; }
        public CardDefinition Card { get; }
        public bool IsPlayerChosen { get; }

        public K2ChainEntry(uint entryId, CardDefinition card, bool isPlayerChosen = true)
        {
            EntryId = entryId;
            Card = card ?? throw new ArgumentNullException(nameof(card));
            IsPlayerChosen = isPlayerChosen;
        }
    }

    public sealed class K2ChainState
    {
        private readonly List<K2ChainEntry> _entries = new List<K2ChainEntry>();
        private uint _nextEntryId = 1u;

        public ElementType DominantElement => _entries.Count > 0 ? _entries[0].Card.Element : ElementType.None;
        public IReadOnlyList<K2ChainEntry> Entries => _entries;
        public float CooldownRemaining { get; set; }

        public void Append(CardDefinition card, bool isPlayerChosen = true)
        {
            _entries.Add(new K2ChainEntry(_nextEntryId++, card, isPlayerChosen));
        }

        public void ClearAndSet(CardDefinition primary, CardDefinition bonusCompatible = null)
        {
            _entries.Clear();
            if (primary != null)
            {
                Append(primary, isPlayerChosen: true);
            }

            if (bonusCompatible != null)
            {
                Append(bonusCompatible, isPlayerChosen: false);
            }
        }

        public void RemoveAt(int index)
        {
            if (index >= 0 && index < _entries.Count)
            {
                _entries.RemoveAt(index);
            }
        }

        public void ForceSeedChain(IReadOnlyList<CardDefinition> cards)
        {
            _entries.Clear();
            for (int i = 0; i < cards.Count; i++)
            {
                Append(cards[i]);
            }
        }

        public void ClearAll()
        {
            _entries.Clear();
            CooldownRemaining = 0f;
        }
    }

    public readonly struct K2CastResult
    {
        public bool Accepted { get; }
        public uint K2CommandSeq { get; }
        public IReadOnlyList<CardDefinition> CastSkills { get; }
        public CardDefinition ConsumedSkill { get; }
        public ElementType NewDominantElement { get; }
        public float AppliedCooldownSeconds { get; }
        public string ErrorCode { get; }

        private K2CastResult(
            bool accepted,
            uint k2CommandSeq,
            IReadOnlyList<CardDefinition> castSkills,
            CardDefinition consumedSkill,
            ElementType newDominantElement,
            float appliedCooldownSeconds,
            string errorCode)
        {
            Accepted = accepted;
            K2CommandSeq = k2CommandSeq;
            CastSkills = castSkills ?? Array.Empty<CardDefinition>();
            ConsumedSkill = consumedSkill;
            NewDominantElement = newDominantElement;
            AppliedCooldownSeconds = appliedCooldownSeconds;
            ErrorCode = errorCode ?? string.Empty;
        }

        public static K2CastResult Ok(
            uint seq,
            IReadOnlyList<CardDefinition> castSkills,
            CardDefinition consumedSkill,
            ElementType newDominant,
            float cd) =>
            new K2CastResult(true, seq, castSkills, consumedSkill, newDominant, cd, string.Empty);

        public static K2CastResult Reject(uint seq, GameplayErrorCode code) =>
            new K2CastResult(false, seq, Array.Empty<CardDefinition>(), null, ElementType.None, 0f, code.ToCodeString());
    }

    public sealed class K2ChainManager
    {
        private readonly DeterministicRng _rng;

        public K2ChainManager(DeterministicRng k2Rng)
        {
            _rng = k2Rng ?? new DeterministicRng(1L);
        }

        public bool AddSkill(K2ChainState chain, CardDefinition skill)
        {
            if (chain == null || skill == null || skill.Type != CardType.ActiveK2)
            {
                return false;
            }

            if (chain.Entries.Count == 0)
            {
                chain.Append(skill);
                return false;
            }

            if (!ElementMatrix.AreOpposing(chain.DominantElement, skill.Element))
            {
                chain.Append(skill);
                return false;
            }

            // Opposing element replaces entire chain and grants 1 compatible random K2 skill while preserving current cooldown.
            CardDefinition compatibleBonus = PickRandomCompatibleSkill(skill.Element);
            chain.ClearAndSet(skill, compatibleBonus);
            return true;
        }

        public static float ComputeCastCooldown(IReadOnlyList<float> baseCooldowns, float cdr)
        {
            if (baseCooldowns == null || baseCooldowns.Count == 0)
            {
                return 0f;
            }

            if (baseCooldowns.Count == 1)
            {
                float single = Math.Max(0f, baseCooldowns[0]);
                return cdr < 1.0f ? single * 2.0f : single * 2.0f * Math.Abs(cdr);
            }

            float sum = 0f;
            for (int i = 0; i < baseCooldowns.Count; i++)
            {
                sum += Math.Max(0f, baseCooldowns[i]);
            }

            float avg = sum / baseCooldowns.Count;
            return Math.Max(0f, avg * (1.0f - cdr));
        }

        public K2CastResult TryTriggerCast(
            PlayerSlot slot,
            CombatantState actor,
            uint k2CommandSeq,
            int? forcedConsumeIndex = null,
            bool? skipConsumeOverride = null)
        {
            if (actor == null || !actor.IsAlive)
            {
                return K2CastResult.Reject(k2CommandSeq, GameplayErrorCode.ActionForbiddenInState);
            }

            // Idempotency guard executes before cooldown/empty checks, even when cooldown == 0 or right after reconnect.
            if (slot != null)
            {
                if (k2CommandSeq == 0 || k2CommandSeq <= slot.LastProcessedK2Seq)
                {
                    return K2CastResult.Reject(k2CommandSeq, GameplayErrorCode.K2DuplicateCast);
                }
            }

            if (actor.K2Chain.Entries.Count == 0)
            {
                return K2CastResult.Reject(k2CommandSeq, GameplayErrorCode.K2ChainEmpty);
            }

            if (actor.K2Chain.CooldownRemaining > 0.0001f)
            {
                return K2CastResult.Reject(k2CommandSeq, GameplayErrorCode.K2OnCooldown);
            }

            if (slot != null)
            {
                slot.LastProcessedK2Seq = k2CommandSeq;
            }

            int count = actor.K2Chain.Entries.Count;
            var castSnapshot = new List<CardDefinition>(count);
            var cooldowns = new float[count];
            for (int i = 0; i < count; i++)
            {
                CardDefinition card = actor.K2Chain.Entries[i].Card;
                castSnapshot.Add(card);
                cooldowns[i] = card.BaseCooldown;
            }

            float appliedCd = ComputeCastCooldown(cooldowns, actor.Stats.Get(StatId.CooldownReduction));
            actor.K2Chain.CooldownRemaining = appliedCd;

            CardDefinition consumed = null;
            if (count >= 2)
            {
                bool skipConsume = skipConsumeOverride.HasValue
                    ? skipConsumeOverride.Value
                    : (actor.HasLegendary("L_RESERVE") && _rng.NextFloat01() < 0.25f);

                if (!skipConsume)
                {
                    int removeIdx = forcedConsumeIndex.HasValue
                        ? Math.Clamp(forcedConsumeIndex.Value, 0, count - 1)
                        : _rng.NextInt(0, count);
                    consumed = actor.K2Chain.Entries[removeIdx].Card;
                    actor.K2Chain.RemoveAt(removeIdx);
                }
            }

            return K2CastResult.Ok(
                k2CommandSeq,
                castSnapshot,
                consumed,
                actor.K2Chain.DominantElement,
                appliedCd
            );
        }

        private CardDefinition PickRandomCompatibleSkill(ElementType dominant)
        {
            var compatible = new List<CardDefinition>();
            for (int i = 0; i < CardCatalog.K2Skills.Count; i++)
            {
                CardDefinition candidate = CardCatalog.K2Skills[i];
                if (!ElementMatrix.AreOpposing(dominant, candidate.Element))
                {
                    compatible.Add(candidate);
                }
            }

            if (compatible.Count == 0)
            {
                return null;
            }

            return compatible[_rng.NextInt(0, compatible.Count)];
        }
    }
}
