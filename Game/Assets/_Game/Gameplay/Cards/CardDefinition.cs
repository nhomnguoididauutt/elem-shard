using Arena.Core;

namespace Arena.Gameplay
{
    public enum CardType : byte
    {
        Passive = 0,
        ActiveK2 = 1,
        LegendaryCore = 2
    }

    public enum K2DeliveryKind : byte
    {
        None = 0,
        ProjectileExplosive = 1,
        GroundLineDot = 2,
        ProjectileSlow = 3,
        SelfAuraFreeze = 4,
        LineInstant = 5,
        ChainLightning = 6,
        ProjectileKnockback = 7,
        ConeSlow = 8,
        ProjectilePierce = 9,
        GroundVortex = 10,
        ProjectilePoison = 11,
        DelayedRootArea = 12,
        SelfShield = 13,
        ProjectileLifeSteal = 14,
        GroundDarkDebuff = 15
    }

    public sealed class CardDefinition
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public CardType Type { get; }
        public CardRarity Rarity { get; }
        public ElementType Element { get; }
        public float BaseCooldown { get; }
        public float PowerRatio { get; }
        public float Range { get; }
        public float Radius { get; }
        public float Duration { get; }
        public K2DeliveryKind DeliveryKind { get; }
        public float SecondaryValue { get; }
        public bool IsSpecialRule { get; }

        public CardDefinition(
            string id,
            string displayName,
            string description,
            CardType type,
            CardRarity rarity,
            ElementType element = ElementType.None,
            float baseCooldown = 0f,
            float powerRatio = 0f,
            float range = 0f,
            float radius = 0f,
            float duration = 0f,
            K2DeliveryKind deliveryKind = K2DeliveryKind.None,
            float secondaryValue = 0f,
            bool isSpecialRule = false)
        {
            Id = id;
            DisplayName = displayName;
            Description = description;
            Type = type;
            Rarity = rarity;
            Element = element;
            BaseCooldown = baseCooldown;
            PowerRatio = powerRatio;
            Range = range;
            Radius = radius;
            Duration = duration;
            DeliveryKind = deliveryKind;
            SecondaryValue = secondaryValue;
            IsSpecialRule = isSpecialRule;
        }
    }
}
