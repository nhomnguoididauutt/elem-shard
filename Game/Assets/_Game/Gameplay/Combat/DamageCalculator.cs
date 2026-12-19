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
            bool? forceCrit = null)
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

            bool isCrit = false;
            if (forceCrit.HasValue)
            {
                isCrit = forceCrit.Value;
            }
            else if (attacker != null && rng != null)
            {
                float critChance = attacker.Stats.Get(StatId.CritChance);
                if (critChance > 0f)
                {
                    isCrit = rng.NextFloat01() < critChance;
                }
            }

            float critMultiplier = isCrit && attacker != null ? attacker.Stats.Get(StatId.CritDamage) : 1f;
            float preArmorDamage = rawDamage * critMultiplier;
            float armorReduction = Math.Clamp(target.Stats.Get(StatId.Armor) / 100f, 0f, config.MaxArmorCap);
            int finalDamage = Math.Max(1, (int)MathF.Round(preArmorDamage * (1f - armorReduction)));

            float previousHp = target.CurrentHp;
            target.CurrentHp = Math.Max(0f, target.CurrentHp - finalDamage);
            target.HitFlashRemaining = 0.14f;

            bool targetKilled = previousHp > 0f && target.CurrentHp <= 0f;
            if (targetKilled)
            {
                target.LifeState = LifeState.Eliminated;
                if (attacker != null && attacker.PlayerId != target.PlayerId && !target.IsBoss)
                {
                    attacker.Kills += 1;
                }
            }

            float healed = 0f;
            if (attacker != null && attacker.PlayerId != target.PlayerId)
            {
                if (!target.IsBoss)
                {
                    attacker.TotalPlayerDamageDealt += finalDamage;
                }

                float actualDealt = Math.Min(previousHp, finalDamage);
                float lifeStealRatio = attacker.Stats.Get(StatId.LifeSteal);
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
