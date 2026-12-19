using System;
using Arena.Core;

namespace Arena.Gameplay
{
    public readonly struct DamageResult
    {
        public bool Applied { get; }
        public int FinalDamage { get; }
        public bool IsCrit { get; }
        public bool TargetKilled { get; }
        public float LifeStealHealed { get; }
        public string ErrorCode { get; }

        private DamageResult(bool applied, int finalDamage, bool isCrit, bool targetKilled, float lifeStealHealed, string errorCode)
        {
            Applied = applied;
            FinalDamage = finalDamage;
            IsCrit = isCrit;
            TargetKilled = targetKilled;
            LifeStealHealed = lifeStealHealed;
            ErrorCode = errorCode ?? string.Empty;
        }

        public static DamageResult Hit(int finalDamage, bool isCrit, bool targetKilled, float lifeStealHealed) =>
            new DamageResult(true, finalDamage, isCrit, targetKilled, lifeStealHealed, string.Empty);

        public static DamageResult Ignored(string errorCode = "") =>
            new DamageResult(false, 0, false, false, 0f, errorCode);
    }

    public static class DamageCalculator
    {
        public static DamageResult ApplyDamage(
            CombatantState attacker,
            CombatantState target,
            float rawDamage,
            GameConfig config,
            GameClock clock,
            DeterministicRng rng,
            bool? forceCrit = null,
            bool isBasicAttack = true,
            float extraLifeStealRatio = 0f)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (target == null)
            {
                return DamageResult.Ignored();
            }

            if (float.IsNaN(rawDamage) || float.IsInfinity(rawDamage) || rawDamage < 0f)
            {
                return DamageResult.Ignored(GameplayErrorCode.DamageNegative.ToCodeString());
            }

            double now = clock != null ? clock.ElapsedSeconds : 0.0;
            if (!target.IsAlive || target.IsInvulnerable(now))
            {
                return DamageResult.Ignored();
            }

            float adjustedRaw = rawDamage;
            if (attacker != null)
            {
                adjustedRaw *= attacker.Status.OutgoingDamageMultiplier;
                int hunterStacks = attacker.CountPassive("P_HUNTER");
                if (hunterStacks > 0 && !target.IsBoss && (target.CurrentHp / Math.Max(1f, target.MaxHp)) < 0.30f)
                {
                    adjustedRaw *= 1f + (0.20f * hunterStacks);
                }
            }

            bool isCrit = false;
            if (forceCrit.HasValue)
            {
                isCrit = forceCrit.Value;
            }
            else if (attacker != null && rng != null && isBasicAttack)
            {
                float critChance = attacker.Stats.Get(StatId.CritChance);
                if (critChance > 0f)
                {
                    isCrit = rng.NextFloat01() < critChance;
                }
            }

            float critMultiplier = isCrit && attacker != null ? attacker.Stats.Get(StatId.CritDamage) : 1f;
            float preArmorDamage = adjustedRaw * critMultiplier;
            float armorReduction = Math.Clamp(target.Stats.Get(StatId.Armor) / 100f, 0f, config.MaxArmorCap);
            int finalDamage = Math.Max(1, (int)MathF.Round(preArmorDamage * (1f - armorReduction)));

            float hpDamage = target.Status.AbsorbDamageWithShield(finalDamage);
            float previousHp = target.CurrentHp;
            target.CurrentHp = Math.Max(0f, target.CurrentHp - hpDamage);
            target.HitFlashRemaining = 0.14f;

            // Emergency shield passive triggers once per 25s when HP crosses below 30% while alive.
            int emergencyStacks = target.CountPassive("P_EMERGENCY_SHIELD");
            if (emergencyStacks > 0 && target.CurrentHp > 0f && target.Status.EmergencyShieldCooldownRemaining <= 0f)
            {
                float hpRatio = target.CurrentHp / Math.Max(1f, target.MaxHp);
                if (hpRatio < 0.30f && !target.Status.EmergencyShieldTriggeredBelowThreshold)
                {
                    target.Status.EmergencyShieldTriggeredBelowThreshold = true;
                    target.Status.EmergencyShieldCooldownRemaining = 25f;
                    target.Status.GrantShield(target.MaxHp * (0.15f * emergencyStacks), 3f, stackAmount: true);
                }
                else if (hpRatio >= 0.30f)
                {
                    target.Status.EmergencyShieldTriggeredBelowThreshold = false;
                }
            }

            bool targetKilled = previousHp > 0f && target.CurrentHp <= 0f;
            if (targetKilled)
            {
                target.LastHitByPlayerId = (attacker != null && attacker.PlayerId != target.PlayerId)
                    ? attacker.PlayerId
                    : PlayerId.Empty;
                target.LifeState = LifeState.Eliminated;
                if (!target.IsBoss)
                {
                    target.DiedThisTick = true;
                    target.HasPendingDeathProcessing = true;
                    if (attacker != null && attacker.PlayerId != target.PlayerId)
                    {
                        attacker.Kills += 1;
                    }
                }
            }

            float healed = 0f;
            if (attacker != null && attacker.PlayerId != target.PlayerId)
            {
                if (!target.IsBoss)
                {
                    attacker.TotalPlayerDamageDealt += finalDamage;
                }

                float actualDealt = Math.Min(previousHp, hpDamage);
                float lifeStealRatio = extraLifeStealRatio > 0f
                    ? extraLifeStealRatio
                    : (isBasicAttack ? attacker.Stats.Get(StatId.LifeSteal) : 0f);
                if (lifeStealRatio > 0f && actualDealt > 0f && attacker.IsAlive)
                {
                    healed = actualDealt * lifeStealRatio;
                    attacker.CurrentHp = Math.Min(attacker.MaxHp, attacker.CurrentHp + healed);
                }
            }

            return DamageResult.Hit(finalDamage, isCrit, targetKilled, healed);
        }
    }
}
