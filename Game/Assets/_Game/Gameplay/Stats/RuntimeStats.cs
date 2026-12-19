using System;
using System.Collections.Generic;
using Arena.Core;

namespace Arena.Gameplay
{
    public readonly struct MeleeAttackParams
    {
        public int SlashCount { get; }
        public float SlashRadius { get; }
        public float SweepAngleDeg { get; }

        public MeleeAttackParams(int slashCount, float slashRadius, float sweepAngleDeg)
        {
            SlashCount = slashCount;
            SlashRadius = slashRadius;
            SweepAngleDeg = sweepAngleDeg;
        }
    }

    public sealed class RuntimeStats
    {
        public const int StatCount = 19;

        private readonly float[] _baseValues = new float[StatCount];
        private readonly float[] _cachedValues = new float[StatCount];
        private readonly List<StatModifier> _modifiers = new List<StatModifier>();
        private bool _isDirty = true;

        public int RecalculationCount { get; private set; }
        public IReadOnlyList<StatModifier> Modifiers => _modifiers;

        public RuntimeStats(IReadOnlyList<float> baseValues)
        {
            if (baseValues == null || baseValues.Count != StatCount)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, $"RuntimeStats requires exactly {StatCount} base values.");
            }

            for (int i = 0; i < StatCount; i++)
            {
                _baseValues[i] = baseValues[i];
                _cachedValues[i] = baseValues[i];
            }

            RecalculateIfDirty();
        }

        public float Get(StatId statId)
        {
            RecalculateIfDirty();
            return _cachedValues[(int)statId];
        }

        public float GetBase(StatId statId)
        {
            return _baseValues[(int)statId];
        }

        public void AddModifier(StatModifier modifier)
        {
            _modifiers.Add(modifier);
            _isDirty = true;
        }

        public int RemoveModifiersBySource(string sourceId)
        {
            int removed = _modifiers.RemoveAll(m => string.Equals(m.SourceId, sourceId, StringComparison.Ordinal));
            if (removed > 0)
            {
                _isDirty = true;
            }

            return removed;
        }

        public void ClearModifiers()
        {
            if (_modifiers.Count > 0)
            {
                _modifiers.Clear();
                _isDirty = true;
            }
        }

        public void RecalculateIfDirty()
        {
            if (!_isDirty)
            {
                return;
            }

            // Pipeline: Base -> +Flat -> *(1 + PercentSum) -> SpecialRules(+value) -> LegendaryRules(*value)
            for (int i = 0; i < StatCount; i++)
            {
                float flat = 0f;
                float percentSum = 0f;
                float specialAdd = 0f;
                float legendaryMult = 1f;

                for (int m = 0; m < _modifiers.Count; m++)
                {
                    StatModifier mod = _modifiers[m];
                    if ((int)mod.StatId != i)
                    {
                        continue;
                    }

                    switch (mod.Layer)
                    {
                        case StatModifierLayer.Flat:
                            flat += mod.Value;
                            break;
                        case StatModifierLayer.Percent:
                            percentSum += mod.Value;
                            break;
                        case StatModifierLayer.Special:
                            specialAdd += mod.Value;
                            break;
                        case StatModifierLayer.Legendary:
                            legendaryMult *= mod.Value;
                            break;
                    }
                }

                float value = (_baseValues[i] + flat) * (1f + percentSum);
                value += specialAdd;
                value *= legendaryMult;
                _cachedValues[i] = ClampStat((StatId)i, value);
            }

            _isDirty = false;
            RecalculationCount += 1;
        }

        public MeleeAttackParams GetEffectiveMeleeParams(GameConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            int slashCount = Math.Max(1, (int)MathF.Round(Get(StatId.ProjectileCount)));
            float slashRadius = Math.Max(0.5f, Get(StatId.AttackRange));
            float bonusPierce = Math.Max(0f, Get(StatId.ProjectilePierce));
            float sweepAngle = Math.Clamp(
                config.MeleeBaseSweepAngleDeg + (bonusPierce * config.MeleePierceAngleBonusDeg),
                10f,
                360f
            );

            return new MeleeAttackParams(slashCount, slashRadius, sweepAngle);
        }

        private static float ClampStat(StatId id, float value)
        {
            return id switch
            {
                StatId.MaxHp => Math.Max(1f, value),
                StatId.Armor => Math.Max(0f, value),
                StatId.HpRegen => Math.Max(0f, value),
                StatId.LifeSteal => Math.Clamp(value, 0f, 1f),
                StatId.AttackDamage => Math.Max(1f, value),
                StatId.AttackSpeed => Math.Max(0.1f, value),
                StatId.CritChance => Math.Clamp(value, 0f, 1f),
                StatId.CritDamage => Math.Max(1f, value),
                StatId.MoveSpeed => Math.Max(0.5f, value),
                StatId.ProjectileSpeed => Math.Max(1f, value),
                StatId.ProjectileCount => Math.Max(1f, value),
                StatId.AttackRange => Math.Max(0.5f, value),
                StatId.ProjectilePierce => Math.Max(0f, value),
                StatId.SkillDamage => Math.Max(0f, value),
                StatId.AreaSize => Math.Max(0.25f, value),
                StatId.ExpBonus => Math.Max(-0.9f, value),
                StatId.ExpPickupRadius => Math.Max(0.25f, value),
                StatId.RarityLuck => Math.Max(0f, value),
                _ => value
            };
        }
    }
}
