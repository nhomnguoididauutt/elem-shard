namespace Arena.Gameplay
{
    public enum StatId
    {
        // Survival (4)
        MaxHp = 0,
        Armor = 1,
        HpRegen = 2,
        LifeSteal = 3,

        // Offense (4)
        AttackDamage = 4,
        AttackSpeed = 5,
        CritChance = 6,
        CritDamage = 7,

        // Mobility (1)
        MoveSpeed = 8,

        // Projectile (4)
        ProjectileSpeed = 9,
        ProjectileCount = 10,
        AttackRange = 11,
        ProjectilePierce = 12,

        // Skill (3)
        SkillDamage = 13,
        CooldownReduction = 14,
        AreaSize = 15,

        // Resource (2)
        ExpBonus = 16,
        ExpPickupRadius = 17,

        // Luck (1)
        RarityLuck = 18
    }

    public enum StatModifierLayer
    {
        Flat = 0,
        Percent = 1,
        Special = 2,
        Legendary = 3
    }

    public readonly struct StatModifier
    {
        public string SourceId { get; }
        public StatId StatId { get; }
        public StatModifierLayer Layer { get; }
        public float Value { get; }

        public StatModifier(string sourceId, StatId statId, StatModifierLayer layer, float value)
        {
            SourceId = sourceId ?? string.Empty;
            StatId = statId;
            Layer = layer;
            Value = value;
        }
    }
}
