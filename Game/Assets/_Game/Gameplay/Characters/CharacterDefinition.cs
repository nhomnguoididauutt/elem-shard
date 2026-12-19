using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Arena.Core;

namespace Arena.Gameplay
{
    public enum AttackKind
    {
        MeleeArc = 0,
        RangedProjectile = 1,
        RangedExplosiveOrb = 2
    }

    public enum K1Kind
    {
        Shield = 0,
        Dash = 1,
        Teleport = 2,
        Stealth = 3
    }

    public sealed class CharacterDefinition
    {
        private readonly ReadOnlyCollection<float> _baseStats;

        public string Id { get; }
        public string DisplayName { get; }
        public AttackKind AttackKind { get; }
        public K1Kind K1Kind { get; }
        public string PrimaryColorHex { get; }
        public float ProjectileRadius { get; }
        public float SplashRadius { get; }
        public float K1CooldownSeconds { get; }
        public IReadOnlyList<float> BaseStats => _baseStats;

        public CharacterDefinition(
            string id,
            string displayName,
            AttackKind attackKind,
            K1Kind k1Kind,
            string primaryColorHex,
            float[] baseStats,
            float projectileRadius,
            float splashRadius,
            float k1CooldownSeconds)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, "CharacterDefinition.Id cannot be empty.");
            }

            if (baseStats == null || baseStats.Length != RuntimeStats.StatCount)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, $"CharacterDefinition '{id}' must specify {RuntimeStats.StatCount} base stats.");
            }

            Id = id.Trim();
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? Id : displayName.Trim();
            AttackKind = attackKind;
            K1Kind = k1Kind;
            PrimaryColorHex = string.IsNullOrWhiteSpace(primaryColorHex) ? "#FFFFFF" : primaryColorHex.Trim();
            ProjectileRadius = Math.Max(0.1f, projectileRadius);
            SplashRadius = Math.Max(0f, splashRadius);
            K1CooldownSeconds = Math.Max(0.5f, k1CooldownSeconds);

            float[] copy = new float[RuntimeStats.StatCount];
            Array.Copy(baseStats, copy, RuntimeStats.StatCount);
            _baseStats = new ReadOnlyCollection<float>(copy);
        }

        public static float[] CreateStatArray(
            float maxHp,
            float armor,
            float hpRegen,
            float lifeSteal,
            float attackDamage,
            float attackSpeed,
            float critChance,
            float critDamage,
            float moveSpeed,
            float projectileSpeed,
            float projectileCount,
            float attackRange,
            float projectilePierce,
            float skillDamage,
            float cooldownReduction,
            float areaSize,
            float expBonus,
            float expPickupRadius,
            float rarityLuck)
        {
            float[] stats = new float[RuntimeStats.StatCount];
            stats[(int)StatId.MaxHp] = maxHp;
            stats[(int)StatId.Armor] = armor;
            stats[(int)StatId.HpRegen] = hpRegen;
            stats[(int)StatId.LifeSteal] = lifeSteal;
            stats[(int)StatId.AttackDamage] = attackDamage;
            stats[(int)StatId.AttackSpeed] = attackSpeed;
            stats[(int)StatId.CritChance] = critChance;
            stats[(int)StatId.CritDamage] = critDamage;
            stats[(int)StatId.MoveSpeed] = moveSpeed;
            stats[(int)StatId.ProjectileSpeed] = projectileSpeed;
            stats[(int)StatId.ProjectileCount] = projectileCount;
            stats[(int)StatId.AttackRange] = attackRange;
            stats[(int)StatId.ProjectilePierce] = projectilePierce;
            stats[(int)StatId.SkillDamage] = skillDamage;
            stats[(int)StatId.CooldownReduction] = cooldownReduction;
            stats[(int)StatId.AreaSize] = areaSize;
            stats[(int)StatId.ExpBonus] = expBonus;
            stats[(int)StatId.ExpPickupRadius] = expPickupRadius;
            stats[(int)StatId.RarityLuck] = rarityLuck;
            return stats;
        }
    }

    public static class CharacterCatalog
    {
        public const string DefaultCharacterId = "NV01";

        private static readonly ReadOnlyCollection<CharacterDefinition> Definitions =
            new ReadOnlyCollection<CharacterDefinition>(new[]
            {
                new CharacterDefinition(
                    id: "NV01",
                    displayName: "Kiếm sĩ",
                    attackKind: AttackKind.MeleeArc,
                    k1Kind: K1Kind.Shield,
                    primaryColorHex: "#E04A3F",
                    baseStats: CharacterDefinition.CreateStatArray(
                        maxHp: 150f, armor: 10f, hpRegen: 0f, lifeSteal: 0f,
                        attackDamage: 20f, attackSpeed: 1.2f, critChance: 0.05f, critDamage: 1.5f,
                        moveSpeed: 5.0f, projectileSpeed: 10f, projectileCount: 1f, attackRange: 2.4f, projectilePierce: 0f,
                        skillDamage: 30f, cooldownReduction: 0f, areaSize: 1.0f,
                        expBonus: 0f, expPickupRadius: 2.0f, rarityLuck: 0f),
                    projectileRadius: 0.4f,
                    splashRadius: 0f,
                    k1CooldownSeconds: 8f),

                new CharacterDefinition(
                    id: "NV02",
                    displayName: "Xạ thủ",
                    attackKind: AttackKind.RangedProjectile,
                    k1Kind: K1Kind.Dash,
                    primaryColorHex: "#39B86B",
                    baseStats: CharacterDefinition.CreateStatArray(
                        maxHp: 100f, armor: 3f, hpRegen: 0f, lifeSteal: 0f,
                        attackDamage: 12f, attackSpeed: 1.8f, critChance: 0.10f, critDamage: 1.5f,
                        moveSpeed: 5.5f, projectileSpeed: 15f, projectileCount: 1f, attackRange: 10.0f, projectilePierce: 0f,
                        skillDamage: 28f, cooldownReduction: 0f, areaSize: 1.0f,
                        expBonus: 0f, expPickupRadius: 2.0f, rarityLuck: 0f),
                    projectileRadius: 0.25f,
                    splashRadius: 0f,
                    k1CooldownSeconds: 6f),

                new CharacterDefinition(
                    id: "NV03",
                    displayName: "Pháp sư",
                    attackKind: AttackKind.RangedExplosiveOrb,
                    k1Kind: K1Kind.Teleport,
                    primaryColorHex: "#8B5CF6",
                    baseStats: CharacterDefinition.CreateStatArray(
                        maxHp: 80f, armor: 2f, hpRegen: 0f, lifeSteal: 0f,
                        attackDamage: 25f, attackSpeed: 0.8f, critChance: 0.05f, critDamage: 1.5f,
                        moveSpeed: 4.5f, projectileSpeed: 11f, projectileCount: 1f, attackRange: 9.0f, projectilePierce: 0f,
                        skillDamage: 36f, cooldownReduction: 0f, areaSize: 1.0f,
                        expBonus: 0f, expPickupRadius: 2.0f, rarityLuck: 0f),
                    projectileRadius: 0.35f,
                    splashRadius: 2.2f,
                    k1CooldownSeconds: 9f),

                new CharacterDefinition(
                    id: "NV04",
                    displayName: "Sát thủ",
                    attackKind: AttackKind.MeleeArc,
                    k1Kind: K1Kind.Stealth,
                    primaryColorHex: "#2F2B47",
                    baseStats: CharacterDefinition.CreateStatArray(
                        maxHp: 90f, armor: 4f, hpRegen: 0f, lifeSteal: 0f,
                        attackDamage: 15f, attackSpeed: 2.0f, critChance: 0.15f, critDamage: 1.5f,
                        moveSpeed: 6.5f, projectileSpeed: 12f, projectileCount: 1f, attackRange: 2.0f, projectilePierce: 0f,
                        skillDamage: 30f, cooldownReduction: 0f, areaSize: 1.0f,
                        expBonus: 0f, expPickupRadius: 2.0f, rarityLuck: 0f),
                    projectileRadius: 0.35f,
                    splashRadius: 0f,
                    k1CooldownSeconds: 10f)
            });

        public static IReadOnlyList<CharacterDefinition> All => Definitions;

        public static CharacterDefinition GetOrDefault(string characterId, IGameLogger logger, out bool usedFallback)
        {
            if (!string.IsNullOrWhiteSpace(characterId))
            {
                string trimmed = characterId.Trim();
                for (int i = 0; i < Definitions.Count; i++)
                {
                    if (string.Equals(Definitions[i].Id, trimmed, StringComparison.OrdinalIgnoreCase))
                    {
                        usedFallback = false;
                        return Definitions[i];
                    }
                }
            }

            usedFallback = true;
            logger?.Log(
                LogLevel.Warning,
                GameplayErrorCode.InvalidCharacterId.ToCodeString(),
                $"Unknown character '{characterId}', falling back to '{DefaultCharacterId}'."
            );
            return Definitions[0];
        }
    }
}
