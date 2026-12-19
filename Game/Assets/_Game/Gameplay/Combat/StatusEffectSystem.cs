using System;
using System.Collections.Generic;
using Arena.Core;

namespace Arena.Gameplay
{
    public enum CcKind : byte
    {
        Slow = 0,
        Root = 1,
        Freeze = 2,
        Stun = 3
    }

    public struct DoTInstance
    {
        public PlayerId SourceId;
        public float RemainingTotalDamage;
        public float TotalDuration;
        public float RemainingDuration;
        public float TickInterval;
        public float TickAccumulator;

        public DoTInstance(PlayerId sourceId, float totalDamage, float duration, float tickInterval)
        {
            SourceId = sourceId;
            RemainingTotalDamage = Math.Max(0f, totalDamage);
            TotalDuration = Math.Max(0.01f, duration);
            RemainingDuration = TotalDuration;
            TickInterval = Math.Max(0.05f, tickInterval);
            TickAccumulator = 0f;
        }
    }

    public readonly struct ActiveDotTickDamage
    {
        public PlayerId SourceId { get; }
        public float Damage { get; }

        public ActiveDotTickDamage(PlayerId sourceId, float damage)
        {
            SourceId = sourceId;
            Damage = damage;
        }
    }

    public sealed class StatusEffectController
    {
        private readonly List<DoTInstance> _dots = new List<DoTInstance>();
        private readonly float _hardCcMaxContinuousSeconds;
        private readonly float _hardCcImmunitySeconds;

        public float ShieldAmount { get; private set; }
        public float ShieldRemainingSeconds { get; private set; }
        public float EmergencyShieldCooldownRemaining { get; set; }
        public bool EmergencyShieldTriggeredBelowThreshold { get; set; }

        public float StealthRemainingSeconds { get; private set; }
        public bool IsStealthed => StealthRemainingSeconds > 0f;

        public float SlowStrength { get; private set; }
        public float SlowRemainingSeconds { get; private set; }

        public float RootRemainingSeconds { get; private set; }

        public float HardCcRemainingSeconds { get; private set; }
        public float HardCcContinuousElapsed { get; private set; }
        public float HardCcImmunityRemaining { get; private set; }

        public float DamageReductionDebuffRatio { get; private set; }
        public float DamageReductionDebuffRemaining { get; private set; }

        public bool IsHardCcActive => HardCcRemainingSeconds > 0f;
        public bool IsHardCcImmune => HardCcImmunityRemaining > 0f;
        public bool IsMovementBlocked => HardCcRemainingSeconds > 0f || RootRemainingSeconds > 0f;
        public float MoveSpeedMultiplier => SlowRemainingSeconds > 0f ? Math.Clamp(1f - SlowStrength, 0.1f, 1f) : 1f;
        public float OutgoingDamageMultiplier => DamageReductionDebuffRemaining > 0f ? Math.Clamp(1f - DamageReductionDebuffRatio, 0.1f, 1f) : 1f;

        public StatusEffectController(float hardCcMaxContinuousSeconds = GameConfigDefaults.HardCcMaxContinuousSeconds, float hardCcImmunitySeconds = GameConfigDefaults.HardCcImmunitySeconds)
        {
            _hardCcMaxContinuousSeconds = Math.Max(0.1f, hardCcMaxContinuousSeconds);
            _hardCcImmunitySeconds = Math.Max(0f, hardCcImmunitySeconds);
        }

        public void GrantShield(float amount, float durationSeconds, bool stackAmount = false)
        {
            if (amount <= 0f || durationSeconds <= 0f)
            {
                return;
            }

            ShieldAmount = stackAmount ? (ShieldAmount + amount) : Math.Max(ShieldAmount, amount);
            ShieldRemainingSeconds = Math.Max(ShieldRemainingSeconds, durationSeconds);
        }

        public float AbsorbDamageWithShield(float incomingDamage)
        {
            if (incomingDamage <= 0f || ShieldAmount <= 0f)
            {
                return incomingDamage;
            }

            float absorbed = Math.Min(ShieldAmount, incomingDamage);
            ShieldAmount -= absorbed;
            if (ShieldAmount <= 0.001f)
            {
                ShieldAmount = 0f;
                ShieldRemainingSeconds = 0f;
            }

            return incomingDamage - absorbed;
        }

        public void GrantStealth(float durationSeconds)
        {
            StealthRemainingSeconds = Math.Max(StealthRemainingSeconds, durationSeconds);
        }

        public void BreakStealth()
        {
            StealthRemainingSeconds = 0f;
        }

        public void ApplyOutgoingDamageDebuff(float reductionRatio, float durationSeconds)
        {
            if (reductionRatio <= 0f || durationSeconds <= 0f)
            {
                return;
            }

            if (reductionRatio >= DamageReductionDebuffRatio || DamageReductionDebuffRemaining <= 0f)
            {
                DamageReductionDebuffRatio = Math.Clamp(reductionRatio, 0f, 0.9f);
                DamageReductionDebuffRemaining = Math.Max(DamageReductionDebuffRemaining, durationSeconds);
            }
        }

        public void ApplyCc(CcKind kind, float durationSeconds, float strength = 1f)
        {
            if (durationSeconds <= 0f)
            {
                return;
            }

            switch (kind)
            {
                case CcKind.Slow:
                    float clamped = Math.Clamp(strength, 0f, 0.9f);
                    if (SlowRemainingSeconds <= 0f || clamped >= SlowStrength)
                    {
                        SlowStrength = clamped;
                        SlowRemainingSeconds = Math.Max(SlowRemainingSeconds, durationSeconds);
                    }
                    break;

                case CcKind.Root:
                    RootRemainingSeconds = Math.Max(RootRemainingSeconds, durationSeconds);
                    break;

                case CcKind.Freeze:
                case CcKind.Stun:
                    if (HardCcImmunityRemaining > 0f)
                    {
                        return;
                    }

                    float remainingCap = Math.Max(0f, _hardCcMaxContinuousSeconds - HardCcContinuousElapsed);
                    if (remainingCap <= 0f)
                    {
                        TriggerHardCcImmunity();
                        return;
                    }

                    float allowed = Math.Min(durationSeconds, remainingCap);
                    HardCcRemainingSeconds = Math.Max(HardCcRemainingSeconds, allowed);
                    break;
            }
        }

        public void AddDoT(DoTInstance dot)
        {
            if (dot.RemainingTotalDamage > 0f)
            {
                _dots.Add(dot);
            }
        }

        public void StepCc(float dt)
        {
            if (dt <= 0f)
            {
                return;
            }

            if (SlowRemainingSeconds > 0f)
            {
                SlowRemainingSeconds = Math.Max(0f, SlowRemainingSeconds - dt);
                if (SlowRemainingSeconds == 0f) SlowStrength = 0f;
            }

            if (RootRemainingSeconds > 0f)
            {
                RootRemainingSeconds = Math.Max(0f, RootRemainingSeconds - dt);
            }

            if (HardCcImmunityRemaining > 0f)
            {
                HardCcImmunityRemaining = Math.Max(0f, HardCcImmunityRemaining - dt);
            }

            if (HardCcRemainingSeconds > 0f)
            {
                float consumed = Math.Min(dt, HardCcRemainingSeconds);
                HardCcRemainingSeconds = Math.Max(0f, HardCcRemainingSeconds - dt);
                HardCcContinuousElapsed += consumed;

                if (HardCcContinuousElapsed >= _hardCcMaxContinuousSeconds)
                {
                    HardCcRemainingSeconds = 0f;
                    TriggerHardCcImmunity();
                }
                else if (HardCcRemainingSeconds == 0f)
                {
                    HardCcContinuousElapsed = 0f;
                }
            }
            else
            {
                HardCcContinuousElapsed = 0f;
            }
        }

        public void StepTimers(float dt)
        {
            if (dt <= 0f)
            {
                return;
            }

            if (ShieldRemainingSeconds > 0f)
            {
                ShieldRemainingSeconds = Math.Max(0f, ShieldRemainingSeconds - dt);
                if (ShieldRemainingSeconds == 0f) ShieldAmount = 0f;
            }

            if (EmergencyShieldCooldownRemaining > 0f)
            {
                EmergencyShieldCooldownRemaining = Math.Max(0f, EmergencyShieldCooldownRemaining - dt);
            }

            if (StealthRemainingSeconds > 0f)
            {
                StealthRemainingSeconds = Math.Max(0f, StealthRemainingSeconds - dt);
            }

            if (DamageReductionDebuffRemaining > 0f)
            {
                DamageReductionDebuffRemaining = Math.Max(0f, DamageReductionDebuffRemaining - dt);
                if (DamageReductionDebuffRemaining == 0f) DamageReductionDebuffRatio = 0f;
            }

            StepCc(dt);
        }

        public float StepDoTs(float dt, GameConfig config, List<ActiveDotTickDamage> tickOutputs = null)
        {
            if (dt <= 0f || _dots.Count == 0)
            {
                return 0f;
            }

            float totalEmitted = 0f;
            for (int i = _dots.Count - 1; i >= 0; i--)
            {
                DoTInstance dot = _dots[i];
                float interval = dot.TickInterval > 0f ? dot.TickInterval : (config?.DotTickIntervalSeconds ?? 0.5f);
                dot.TickAccumulator += dt;
                dot.RemainingDuration -= dt;

                while (dot.TickAccumulator >= interval && dot.RemainingTotalDamage > 0.001f && dot.RemainingDuration > -interval)
                {
                    dot.TickAccumulator -= interval;
                    float tickDamage = Math.Min(dot.RemainingTotalDamage, (dot.RemainingTotalDamage * interval) / Math.Max(interval, dot.RemainingDuration + interval));
                    if (dot.RemainingDuration <= 0.001f)
                    {
                        tickDamage = dot.RemainingTotalDamage;
                    }

                    dot.RemainingTotalDamage -= tickDamage;
                    totalEmitted += tickDamage;
                    tickOutputs?.Add(new ActiveDotTickDamage(dot.SourceId, tickDamage));
                }

                if (dot.RemainingDuration <= 0f)
                {
                    // Emit any fractional remainder so total DoT damage matches specification exactly.
                    if (dot.RemainingTotalDamage > 0.0001f)
                    {
                        totalEmitted += dot.RemainingTotalDamage;
                        tickOutputs?.Add(new ActiveDotTickDamage(dot.SourceId, dot.RemainingTotalDamage));
                        dot.RemainingTotalDamage = 0f;
                    }

                    _dots.RemoveAt(i);
                }
                else
                {
                    _dots[i] = dot;
                }
            }

            return totalEmitted;
        }

        public void ClearAll()
        {
            _dots.Clear();
            ShieldAmount = 0f;
            ShieldRemainingSeconds = 0f;
            EmergencyShieldCooldownRemaining = 0f;
            EmergencyShieldTriggeredBelowThreshold = false;
            StealthRemainingSeconds = 0f;
            SlowStrength = 0f;
            SlowRemainingSeconds = 0f;
            RootRemainingSeconds = 0f;
            HardCcRemainingSeconds = 0f;
            HardCcContinuousElapsed = 0f;
            HardCcImmunityRemaining = 0f;
            DamageReductionDebuffRatio = 0f;
            DamageReductionDebuffRemaining = 0f;
        }

        private void TriggerHardCcImmunity()
        {
            HardCcContinuousElapsed = 0f;
            HardCcImmunityRemaining = _hardCcImmunitySeconds;
        }
    }
}
