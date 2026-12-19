using System;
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

    // Shared UX-004 preview model: selects the last-added K2 skill, computes its own range, and pauses basic auto-fire while aiming.
    public static class K2AimPreviewModel
    {
        public static bool TrySelectPreviewSkill(K2ChainState chain, out CardDefinition selectedSkill)
        {
            selectedSkill = default;
            if (chain == null || chain.Entries.Count == 0)
            {
                return false;
            }

            K2ChainEntry lastEntry = chain.Entries[chain.Entries.Count - 1];
            selectedSkill = lastEntry.Card;
            return selectedSkill != null && !string.IsNullOrEmpty(selectedSkill.Id);
        }

        public static K2AimPreviewSpec BuildPreview(CardDefinition skill)
        {
            float range = skill.Range > 0.1f ? skill.Range : 6.0f;
            float radius = skill.Radius > 0.1f ? skill.Radius : 1.0f;
            float coneDeg = skill.DeliveryKind == K2DeliveryKind.ConeSlow ? 70f : 0f;
            return new K2AimPreviewSpec(skill.Id, skill.DeliveryKind, skill.Element, range, radius, coneDeg);
        }

        public static bool ShouldSuppressBasicAttack(bool isK2Aiming) => isK2Aiming;
    }
}
