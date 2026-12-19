using System;
using System.Collections.Generic;
using Arena.Core;

namespace Arena.Gameplay
{
    public enum K2PreviewKind : byte
    {
        None = 0,
        StartChain = 1,
        FuseCompatible = 2,
        ReplaceOpposing = 3
    }

    public sealed class CardOfferItem
    {
        public CardDefinition Card { get; }
        public K2PreviewKind K2Preview { get; }
        public bool AlreadyPicked { get; set; }

        public CardOfferItem(CardDefinition card, K2PreviewKind k2Preview)
        {
            Card = card ?? throw new ArgumentNullException(nameof(card));
            K2Preview = k2Preview;
        }
    }

    public sealed class CardOffer
    {
        public uint OfferId { get; }
        public IReadOnlyList<CardOfferItem> Items { get; }
        public int PicksRequired { get; }
        public int PicksMade { get; set; }
        public bool IsClosed { get; set; }

        public CardOffer(uint offerId, IReadOnlyList<CardOfferItem> items, int picksRequired)
        {
            OfferId = offerId;
            Items = items;
            PicksRequired = Math.Max(1, picksRequired);
        }
    }

    public readonly struct CardSelectionResult
    {
        public bool Accepted { get; }
        public CardDefinition SelectedCard { get; }
        public bool ReplacedK2Chain { get; }
        public bool OfferCompleted { get; }
        public string ErrorCode { get; }

        private CardSelectionResult(bool accepted, CardDefinition card, bool replaced, bool completed, string errorCode)
        {
            Accepted = accepted;
            SelectedCard = card;
            ReplacedK2Chain = replaced;
            OfferCompleted = completed;
            ErrorCode = errorCode ?? string.Empty;
        }

        public static CardSelectionResult Ok(CardDefinition card, bool replaced, bool completed) =>
            new CardSelectionResult(true, card, replaced, completed, string.Empty);

        public static CardSelectionResult Fail(GameplayErrorCode code) =>
            new CardSelectionResult(false, null, false, false, code.ToCodeString());
    }

    public sealed class CardDrawEngine
    {
        private readonly GameConfig _config;
        private readonly DeterministicRng _cardRng;
        private readonly K2ChainManager _k2Manager;
        private readonly IGameLogger _logger;
        private uint _nextOfferId = 1u;

        public K2ChainManager K2Manager => _k2Manager;

        public CardDrawEngine(GameConfig config, GameRandom random, IGameLogger logger)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            GameRandom rng = random ?? new GameRandom(1L);
            _cardRng = rng.GetStream(RandomStream.Cards);
            _k2Manager = new K2ChainManager(rng.GetStream(RandomStream.K2));
            _logger = logger;
        }

        // Prophet scales Epic/Legendary weights & normalizes first; Luck adds Legendary percentage points after.
        public static float[] ComputeFinalRarityWeights(GameConfig config, int prophetStacks, int luckStacks)
        {
            float[] weights = new float[GameConfig.RarityTierCount];
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] = Math.Max(0f, config.RarityWeights[i]);
            }

            if (prophetStacks > 0)
            {
                weights[(int)CardRarity.Epic] *= MathF.Pow(1.2f, prophetStacks);
                weights[(int)CardRarity.Legendary] *= MathF.Pow(1.1f, prophetStacks);
            }

            float sum = 0f;
            for (int i = 0; i < weights.Length; i++) sum += weights[i];
            if (sum <= 0f)
            {
                weights[(int)CardRarity.Common] = 100f;
                return weights;
            }

            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] = (weights[i] / sum) * 100f;
            }

            if (luckStacks > 0)
            {
                float currentLeg = weights[(int)CardRarity.Legendary];
                float bonus = config.LuckLegendaryBonusPerStack * luckStacks;
                float newLeg = Math.Clamp(currentLeg + bonus, 0f, 100f);
                float oldOtherSum = Math.Max(0f, 100f - currentLeg);
                float newOtherSum = Math.Max(0f, 100f - newLeg);

                for (int i = 0; i < weights.Length; i++)
                {
                    if (i == (int)CardRarity.Legendary)
                    {
                        weights[i] = newLeg;
                    }
                    else
                    {
                        weights[i] = oldOtherSum > 0.0001f ? (weights[i] / oldOtherSum) * newOtherSum : (newOtherSum / 4f);
                    }
                }
            }

            return weights;
        }

        public static void AdvancePityAfterOffer(CombatantState actor, bool offerHadK2, GameConfig config)
        {
            if (actor == null)
            {
                return;
            }

            if (actor.GuaranteedK2Remaining > 0)
            {
                actor.GuaranteedK2Remaining -= 1;
                actor.DrawsWithoutK2 = 0;
                return;
            }

            if (offerHadK2)
            {
                actor.DrawsWithoutK2 = 0;
                return;
            }

            actor.DrawsWithoutK2 += 1;
            if (actor.DrawsWithoutK2 >= config.K2PityTriggerDraws)
            {
                actor.DrawsWithoutK2 = 0;
                actor.GuaranteedK2Remaining = config.K2PityGuaranteedDraws;
            }
        }

        public bool TryCreateOffer(CombatantState actor, out CardOffer offer, out string errorCode)
        {
            offer = null;
            if (actor == null || !actor.IsAlive)
            {
                errorCode = GameplayErrorCode.ActionForbiddenInState.ToCodeString();
                return false;
            }

            if (actor.PendingUpgradeCount <= 0)
            {
                errorCode = GameplayErrorCode.NoPendingUpgrade.ToCodeString();
                return false;
            }

            if (actor.ActiveCardOffer != null && !actor.ActiveCardOffer.IsClosed)
            {
                offer = actor.ActiveCardOffer;
                errorCode = string.Empty;
                return true;
            }

            offer = DrawThreeCards(actor);
            actor.ActiveCardOffer = offer;
            errorCode = string.Empty;
            return true;
        }

        public bool TryRerollOffer(CombatantState actor, uint offerId, out CardOffer newOffer, out string errorCode)
        {
            newOffer = null;
            if (actor == null || actor.ActiveCardOffer == null || actor.ActiveCardOffer.IsClosed || actor.ActiveCardOffer.OfferId != offerId)
            {
                errorCode = GameplayErrorCode.InvalidCardSelection.ToCodeString();
                return false;
            }

            if (actor.RerollCharges <= 0)
            {
                errorCode = GameplayErrorCode.InvalidCardSelection.ToCodeString();
                return false;
            }

            actor.RerollCharges -= 1;
            actor.ActiveCardOffer.IsClosed = true;
            newOffer = DrawThreeCards(actor);
            actor.ActiveCardOffer = newOffer;
            errorCode = string.Empty;
            return true;
        }

        public CardSelectionResult TrySelectCard(CombatantState actor, uint offerId, int selectedIndex, out bool offerClosed)
        {
            offerClosed = false;
            if (actor == null || !actor.IsAlive)
            {
                return CardSelectionResult.Fail(GameplayErrorCode.ActionForbiddenInState);
            }

            CardOffer offer = actor.ActiveCardOffer;
            if (offer == null || offer.IsClosed || offer.OfferId != offerId)
            {
                return CardSelectionResult.Fail(GameplayErrorCode.InvalidCardSelection);
            }

            if (selectedIndex < 0 || selectedIndex >= offer.Items.Count)
            {
                return CardSelectionResult.Fail(GameplayErrorCode.InvalidCardSelection);
            }

            CardOfferItem item = offer.Items[selectedIndex];
            if (item.AlreadyPicked)
            {
                return CardSelectionResult.Fail(GameplayErrorCode.InvalidCardSelection);
            }

            item.AlreadyPicked = true;
            offer.PicksMade += 1;
            bool replaced = ApplyCardToCombatant(actor, item.Card);

            bool completed = offer.PicksMade >= offer.PicksRequired;
            if (completed)
            {
                offer.IsClosed = true;
                actor.ActiveCardOffer = null;
                actor.PendingUpgradeCount = Math.Max(0, actor.PendingUpgradeCount - 1);
                if (offer.PicksRequired >= 2 && actor.DoublePickOffersRemaining > 0)
                {
                    actor.DoublePickOffersRemaining -= 1;
                }

                offerClosed = true;
            }

            return CardSelectionResult.Ok(item.Card, replaced, completed);
        }

        public bool ApplyCardToCombatant(CombatantState actor, CardDefinition card)
        {
            if (actor == null || card == null)
            {
                return false;
            }

            if (card.Type == CardType.ActiveK2)
            {
                return _k2Manager.AddSkill(actor.K2Chain, card);
            }

            if (card.Type == CardType.LegendaryCore)
            {
                actor.AddLegendary(card.Id);
                if (card.Id == "L_DOUBLE_PICK")
                {
                    actor.DoublePickOffersRemaining += 2;
                }

                return false;
            }

            actor.AddPassive(card.Id);
            ApplyPassiveModifier(actor, card.Id);
            return false;
        }

        // Fixed revival order: Phase 1 (preservation cores) -> Phase 2 (buff cores).
        public void ApplyRevivalRules(CombatantState actor)
        {
            if (actor == null)
            {
                return;
            }

            bool keepPassives = actor.HasLegendary("L_REGRESSOR");
            bool hasReincarnator = actor.HasLegendary("L_REINCARNATOR");

            var preservedPassives = keepPassives ? new List<string>(actor.OwnedPassives) : new List<string>();
            var preservedLegendaries = new List<string>();
            if (keepPassives) preservedLegendaries.Add("L_REGRESSOR");
            if (hasReincarnator)
            {
                preservedLegendaries.Add("L_REINCARNATOR");
                actor.ReincarnationCount += 1;
            }

            // Preserve K2 pity counters across revival per BA 4.2.
            int pityMisses = actor.DrawsWithoutK2;
            int pityGuaranteed = actor.GuaranteedK2Remaining;

            actor.Level = 1;
            actor.CurrentExp = 0;
            actor.PendingUpgradeCount = 0;
            actor.ActiveCardOffer = null;
            actor.K2Chain.ClearAll();
            actor.Status.ClearAll();
            actor.OwnedPassives.Clear();
            actor.OwnedLegendaries.Clear();
            actor.Stats.ClearModifiers();

            // Phase 1: restore preserved passives & legendary markers.
            for (int i = 0; i < preservedPassives.Count; i++)
            {
                string pid = preservedPassives[i];
                actor.OwnedPassives.Add(pid);
                ApplyPassiveModifier(actor, pid);
            }

            for (int i = 0; i < preservedLegendaries.Count; i++)
            {
                actor.OwnedLegendaries.Add(preservedLegendaries[i]);
            }

            // Phase 2: apply reincarnation stat bonuses on top without overwriting Phase 1.
            if (hasReincarnator && actor.ReincarnationCount > 0)
            {
                int stacks = actor.ReincarnationCount;
                actor.Stats.AddModifier(new StatModifier("L_REINCARNATOR", StatId.MaxHp, StatModifierLayer.Percent, 0.30f * stacks));
                actor.Stats.AddModifier(new StatModifier("L_REINCARNATOR", StatId.AttackDamage, StatModifierLayer.Percent, 0.25f * stacks));
                actor.Stats.AddModifier(new StatModifier("L_REINCARNATOR", StatId.SkillDamage, StatModifierLayer.Percent, 0.25f * stacks));
                actor.Stats.AddModifier(new StatModifier("L_REINCARNATOR", StatId.MoveSpeed, StatModifierLayer.Percent, 0.10f * stacks));
            }

            actor.DrawsWithoutK2 = pityMisses;
            actor.GuaranteedK2Remaining = pityGuaranteed;
            actor.CurrentHp = actor.MaxHp;
        }

        private CardOffer DrawThreeCards(CombatantState actor)
        {
            int prophetStacks = actor.CountPassive("P_PROPHET");
            int luckStacks = actor.CountPassive("P_LUCK");
            int collectorStacks = actor.CountPassive("P_COLLECTOR");
            float[] rarityWeights = ComputeFinalRarityWeights(_config, prophetStacks, luckStacks);

            int guaranteedSlot = actor.GuaranteedK2Remaining > 0 ? _cardRng.NextInt(0, 3) : -1;
            var items = new List<CardOfferItem>(3);
            var excludedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool anyK2 = false;

            for (int slot = 0; slot < 3; slot++)
            {
                CardDefinition picked;
                if (slot == guaranteedSlot)
                {
                    picked = DrawK2Card(rarityWeights, excludedIds);
                }
                else
                {
                    var rarity = (CardRarity)_cardRng.NextWeightedIndex(rarityWeights);
                    picked = DrawCardOfRarity(actor, rarity, collectorStacks, excludedIds);
                }

                excludedIds.Add(picked.Id);
                if (picked.Type == CardType.ActiveK2) anyK2 = true;
                items.Add(new CardOfferItem(picked, PreviewK2(actor.K2Chain, picked)));
            }

            AdvancePityAfterOffer(actor, anyK2, _config);
            int picks = actor.DoublePickOffersRemaining > 0 ? 2 : 1;
            return new CardOffer(_nextOfferId++, items, picks);
        }

        private CardDefinition DrawK2Card(float[] rarityWeights, HashSet<string> excludedIds)
        {
            var rarity = (CardRarity)_cardRng.NextWeightedIndex(rarityWeights);
            var matching = new List<CardDefinition>();
            for (int i = 0; i < CardCatalog.K2Skills.Count; i++)
            {
                CardDefinition c = CardCatalog.K2Skills[i];
                if (c.Rarity == rarity && (excludedIds == null || !excludedIds.Contains(c.Id)))
                {
                    matching.Add(c);
                }
            }

            if (matching.Count > 0)
            {
                return matching[_cardRng.NextInt(0, matching.Count)];
            }

            var fallback = new List<CardDefinition>();
            for (int i = 0; i < CardCatalog.K2Skills.Count; i++)
            {
                CardDefinition c = CardCatalog.K2Skills[i];
                if (excludedIds == null || !excludedIds.Contains(c.Id))
                {
                    fallback.Add(c);
                }
            }

            if (fallback.Count > 0)
            {
                return fallback[_cardRng.NextInt(0, fallback.Count)];
            }

            return CardCatalog.K2Skills[_cardRng.NextInt(0, CardCatalog.K2Skills.Count)];
        }

        private CardDefinition DrawCardOfRarity(CombatantState actor, CardRarity rarity, int collectorStacks, HashSet<string> excludedIds)
        {
            if (rarity == CardRarity.Legendary)
            {
                var available = new List<CardDefinition>();
                for (int i = 0; i < CardCatalog.Legendaries.Count; i++)
                {
                    CardDefinition leg = CardCatalog.Legendaries[i];
                    if (!actor.HasLegendary(leg.Id) && (excludedIds == null || !excludedIds.Contains(leg.Id)))
                    {
                        available.Add(leg);
                    }
                }

                if (available.Count > 0)
                {
                    return available[_cardRng.NextInt(0, available.Count)];
                }

                rarity = CardRarity.Epic;
            }

            var pool = new List<CardDefinition>();
            var weights = new List<float>();
            float k2Weight = collectorStacks > 0 ? MathF.Pow(1.25f, collectorStacks) : 1.0f;

            for (int i = 0; i < CardCatalog.Passives.Count; i++)
            {
                CardDefinition c = CardCatalog.Passives[i];
                if (c.Rarity == rarity && (excludedIds == null || !excludedIds.Contains(c.Id)))
                {
                    pool.Add(c);
                    weights.Add(1f);
                }
            }

            for (int i = 0; i < CardCatalog.K2Skills.Count; i++)
            {
                CardDefinition c = CardCatalog.K2Skills[i];
                if (c.Rarity == rarity && (excludedIds == null || !excludedIds.Contains(c.Id)))
                {
                    pool.Add(c);
                    weights.Add(k2Weight);
                }
            }

            if (pool.Count == 0)
            {
                for (int i = 0; i < CardCatalog.All.Count; i++)
                {
                    CardDefinition c = CardCatalog.All[i];
                    if (excludedIds == null || !excludedIds.Contains(c.Id))
                    {
                        return c;
                    }
                }

                return CardCatalog.Passives[0];
            }

            return pool[_cardRng.NextWeightedIndex(weights)];
        }

        private static K2PreviewKind PreviewK2(K2ChainState chain, CardDefinition card)
        {
            if (card.Type != CardType.ActiveK2)
            {
                return K2PreviewKind.None;
            }

            if (chain.Entries.Count == 0)
            {
                return K2PreviewKind.StartChain;
            }

            return ElementMatrix.AreOpposing(chain.DominantElement, card.Element)
                ? K2PreviewKind.ReplaceOpposing
                : K2PreviewKind.FuseCompatible;
        }

        private static void ApplyPassiveModifier(CombatantState actor, string cardId)
        {
            switch (cardId)
            {
                case "P_STRENGTH":
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.AttackDamage, StatModifierLayer.Percent, 0.10f));
                    break;
                case "P_SWIFT_HANDS":
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.AttackSpeed, StatModifierLayer.Percent, 0.08f));
                    break;
                case "P_VITALITY":
                    float prevMax = actor.MaxHp;
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.MaxHp, StatModifierLayer.Percent, 0.12f));
                    float gained = Math.Max(0f, actor.MaxHp - prevMax);
                    actor.CurrentHp = Math.Min(actor.MaxHp, actor.CurrentHp + gained);
                    break;
                case "P_LIGHT_FOOT":
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.MoveSpeed, StatModifierLayer.Percent, 0.05f));
                    break;
                case "P_MAGNET":
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.ExpPickupRadius, StatModifierLayer.Percent, 0.20f));
                    break;
                case "P_REGEN":
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.HpRegen, StatModifierLayer.Special, actor.MaxHp * 0.003f));
                    break;
                case "P_LIGHT_ARMOR":
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.Armor, StatModifierLayer.Flat, 5f));
                    break;
                case "P_SHARP":
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.CritChance, StatModifierLayer.Flat, 0.05f));
                    break;
                case "P_DEADLY":
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.CritDamage, StatModifierLayer.Flat, 0.20f));
                    break;
                case "P_SPELL_POWER":
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.SkillDamage, StatModifierLayer.Percent, 0.12f));
                    break;
                case "P_FOCUS":
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.CooldownReduction, StatModifierLayer.Flat, 0.08f));
                    break;
                case "P_SCHOLAR":
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.ExpBonus, StatModifierLayer.Flat, 0.10f));
                    break;
                case "P_LIFESTEAL":
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.LifeSteal, StatModifierLayer.Flat, 0.03f));
                    break;
                case "P_MULTISHOT":
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.ProjectileCount, StatModifierLayer.Flat, 1f));
                    break;
                case "P_PIERCE":
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.ProjectilePierce, StatModifierLayer.Flat, 1f));
                    break;
                case "P_WIDE_AREA":
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.AreaSize, StatModifierLayer.Percent, 0.12f));
                    break;
                case "P_LUCK":
                    actor.Stats.AddModifier(new StatModifier(cardId, StatId.RarityLuck, StatModifierLayer.Flat, 0.5f));
                    break;
                case "P_GAMBLER":
                    actor.RerollCharges += 2;
                    break;
                default:
                    // Conditional passives (Berserk, Hunter, Emergency Shield, Aftershock, Collector, Prophet) are read dynamically.
                    break;
            }
        }
    }
}
