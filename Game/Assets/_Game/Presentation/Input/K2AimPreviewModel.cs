using Arena.Gameplay;

namespace Arena.Presentation
{
    public readonly struct K2AimPreviewSpec
    {
        public string SkillId { get; }
        public K2DeliveryKind DeliveryKind { get; }
        public ElementType Element { get; }
        public float Range { get; }
        public float Radius { get; }
        public float ConeAngleDeg { get; }

        public K2AimPreviewSpec(string skillId, K2DeliveryKind deliveryKind, ElementType element, float range, float radius, float coneAngleDeg)
        {
            SkillId = skillId ?? string.Empty;
            DeliveryKind = deliveryKind;
            Element = element;
            Range = range;
            Radius = radius;
            ConeAngleDeg = coneAngleDeg;
        }
    }

    // Shared UX-004 preview model: selects the player's most recently chosen K2 skill still in the chain
    // (ignoring random counter-bonus cards while a player-chosen card exists), keeps DominantElement separate,
    // computes skill-specific range, and pauses basic auto-fire while aiming.
    public static class K2AimPreviewModel
    {
        public static bool TrySelectPreviewSkill(K2ChainState chain, out CardDefinition selectedSkill)
            => TrySelectPreviewSkill(chain, out selectedSkill, out _);

        public static bool TrySelectPreviewSkill(K2ChainState chain, out CardDefinition selectedSkill, out uint selectedEntryId)
        {
            selectedSkill = null;
            selectedEntryId = 0u;
            if (chain == null || chain.Entries.Count == 0)
            {
                return false;
            }

            for (int i = chain.Entries.Count - 1; i >= 0; i--)
            {
                K2ChainEntry entry = chain.Entries[i];
                if (entry.IsPlayerChosen && entry.Card != null && !string.IsNullOrEmpty(entry.Card.Id))
                {
                    selectedSkill = entry.Card;
                    selectedEntryId = entry.EntryId;
                    return true;
                }
            }

            K2ChainEntry fallback = chain.Entries[chain.Entries.Count - 1];
            if (fallback.Card != null && !string.IsNullOrEmpty(fallback.Card.Id))
            {
                selectedSkill = fallback.Card;
                selectedEntryId = fallback.EntryId;
                return true;
            }

            return false;
        }

        public static bool TrySelectPreviewSkillAfterReconnect(
            K2ChainState syncedChain,
            uint preferredEntryId,
            out CardDefinition selectedSkill,
            out uint selectedEntryId)
        {
            selectedSkill = null;
            selectedEntryId = 0u;
            if (syncedChain == null || syncedChain.Entries.Count == 0)
            {
                return false;
            }

            if (preferredEntryId != 0u)
            {
                for (int i = syncedChain.Entries.Count - 1; i >= 0; i--)
                {
                    K2ChainEntry entry = syncedChain.Entries[i];
                    if (entry.EntryId == preferredEntryId && entry.Card != null && !string.IsNullOrEmpty(entry.Card.Id))
                    {
                        selectedSkill = entry.Card;
                        selectedEntryId = entry.EntryId;
                        return true;
                    }
                }
            }

            return TrySelectPreviewSkill(syncedChain, out selectedSkill, out selectedEntryId);
        }

        public static K2AimPreviewSpec BuildPreview(CardDefinition skill, float areaSize = 1f)
        {
            float range = skill.Range > 0.1f ? skill.Range : 6.0f;
            float safeArea = (areaSize > 0f && !float.IsNaN(areaSize) && !float.IsInfinity(areaSize)) ? areaSize : 1f;
            float radius;
            if (IsGroundAreaDelivery(skill.DeliveryKind) && !IsSelfCenteredDelivery(skill.DeliveryKind))
            {
                radius = CombatSystem.ResolveGroundZoneRadius(skill, safeArea);
            }
            else if (skill.DeliveryKind == K2DeliveryKind.SelfAuraFreeze)
            {
                radius = skill.Radius > 0.1f ? skill.Radius * safeArea : 1.0f;
            }
            else
            {
                radius = skill.Radius > 0.1f ? skill.Radius : 1.0f;
            }
            float coneDeg = skill.DeliveryKind == K2DeliveryKind.ConeSlow ? 70f : 0f;
            return new K2AimPreviewSpec(skill.Id, skill.DeliveryKind, skill.Element, range, radius, coneDeg);
        }

        public static bool IsSelfCenteredDelivery(K2DeliveryKind kind) =>
            kind == K2DeliveryKind.SelfAuraFreeze || kind == K2DeliveryKind.SelfShield;

        public static bool IsGroundAreaDelivery(K2DeliveryKind kind) =>
            kind == K2DeliveryKind.GroundVortex ||
            kind == K2DeliveryKind.DelayedRootArea ||
            kind == K2DeliveryKind.GroundLineDot ||
            kind == K2DeliveryKind.GroundDarkDebuff ||
            IsSelfCenteredDelivery(kind);

        public static bool ShouldSuppressBasicAttack(bool isK2Aiming) => isK2Aiming;
    }
}
