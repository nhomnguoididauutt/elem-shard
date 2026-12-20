using System;
using System.Collections.Generic;
using Arena.Core;

namespace Arena.Gameplay
{
    public sealed class CombatantState
    {
        public EntityId EntityId { get; }
        public PlayerId PlayerId { get; }
        public int SlotIndex { get; }
        public string DisplayName { get; set; }
        public CharacterDefinition Definition { get; private set; }
        public string CharacterId => Definition.Id;
        public RuntimeStats Stats { get; private set; }
        public StatusEffectController Status { get; } = new StatusEffectController();
        public K2ChainState K2Chain { get; } = new K2ChainState();
        public bool IsBoss { get; }

        public LifeState LifeState { get; set; }
        public float PosX { get; private set; }
        public float PosZ { get; private set; }
        public float MoveX { get; set; }
        public float MoveZ { get; set; }
        public float AimX { get; private set; } = 1f;
        public float AimZ { get; private set; }
        public float CurrentHp { get; set; }
        public float MaxHp => Stats.Get(StatId.MaxHp);
        public double InvulnerableUntilSeconds { get; private set; }
        public float AttackCooldownRemaining { get; set; }
        public float K1CooldownRemaining { get; set; }
        public float HitFlashRemaining { get; set; }
        public int Kills { get; set; }
        public float TotalPlayerDamageDealt { get; set; }

        // Progression, cards & pity state (Module 4)
        public int Level { get; set; } = 1;
        public int CurrentExp { get; set; }
        public int PendingUpgradeCount { get; set; }
        public int RerollCharges { get; set; }
        public int DoublePickOffersRemaining { get; set; }
        public int DrawsWithoutK2 { get; set; }
        public int GuaranteedK2Remaining { get; set; }
        public int ReincarnationCount { get; set; }
        public CardOffer ActiveCardOffer { get; set; }
        public List<string> OwnedPassives { get; } = new List<string>();
        public List<string> OwnedLegendaries { get; } = new List<string>();

        // Revival, Boss & ranking state (Module 5)
        public int DeathCount { get; set; }
        public bool UsedHeartRevive { get; set; }
        public bool UsedAltarRevive { get; set; }
        public int HeartsCollected { get; set; }
        public float AltarProgressSeconds { get; set; }
        public int RevivedDeathCount { get; set; } = -1;
        public PlayerId LastHitByPlayerId { get; set; }
        public bool KilledBoss { get; set; }
        public int EliminatedOrder { get; set; }
        public bool DiedThisTick { get; set; }
        public bool DiedInFinalDuel { get; set; }
        public bool HasPendingDeathProcessing { get; set; }

        public bool IsAlive => LifeState == LifeState.Alive;

        public CombatantState(
            EntityId entityId,
            PlayerId playerId,
            int slotIndex,
            string displayName,
            CharacterDefinition definition,
            float startX,
            float startZ,
            bool isBoss = false)
        {
            EntityId = entityId;
            PlayerId = playerId;
            SlotIndex = slotIndex;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? $"P{slotIndex + 1}" : displayName.Trim();
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            IsBoss = isBoss;
            Stats = new RuntimeStats(definition.BaseStats);
            LifeState = LifeState.Alive;
            PosX = startX;
            PosZ = startZ;
            CurrentHp = MaxHp;
        }

        public void SetCharacter(CharacterDefinition definition)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            Stats = new RuntimeStats(definition.BaseStats);
            CurrentHp = MaxHp;
            AttackCooldownRemaining = 0f;
            K1CooldownRemaining = 0f;
            InvulnerableUntilSeconds = 0.0;
        }

        public void ResetForMatch(float startX, float startZ)
        {
            Stats = new RuntimeStats(Definition.BaseStats);
            Status.ClearAll();
            K2Chain.ClearAll();
            OwnedPassives.Clear();
            OwnedLegendaries.Clear();
            ActiveCardOffer = null;
            Level = 1;
            CurrentExp = 0;
            PendingUpgradeCount = 0;
            RerollCharges = 0;
            DoublePickOffersRemaining = 0;
            DrawsWithoutK2 = 0;
            GuaranteedK2Remaining = 0;
            ReincarnationCount = 0;
            LifeState = LifeState.Alive;
            PosX = startX;
            PosZ = startZ;
            MoveX = 0f;
            MoveZ = 0f;
            CurrentHp = MaxHp;
            AttackCooldownRemaining = 0f;
            K1CooldownRemaining = 0f;
            HitFlashRemaining = 0f;
            InvulnerableUntilSeconds = 0.0;
            Kills = 0;
            TotalPlayerDamageDealt = 0f;
            DeathCount = 0;
            UsedHeartRevive = false;
            UsedAltarRevive = false;
            HeartsCollected = 0;
            AltarProgressSeconds = 0f;
            RevivedDeathCount = -1;
            LastHitByPlayerId = PlayerId.Empty;
            KilledBoss = false;
            EliminatedOrder = 0;
            DiedThisTick = false;
            DiedInFinalDuel = false;
            HasPendingDeathProcessing = false;
        }

        public void AddPassive(string cardId)
        {
            if (!string.IsNullOrEmpty(cardId))
            {
                OwnedPassives.Add(cardId);
            }
        }

        public void AddLegendary(string cardId)
        {
            if (!string.IsNullOrEmpty(cardId) && !HasLegendary(cardId))
            {
                OwnedLegendaries.Add(cardId);
            }
        }

        public bool HasLegendary(string cardId)
        {
            for (int i = 0; i < OwnedLegendaries.Count; i++)
            {
                if (string.Equals(OwnedLegendaries[i], cardId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public int CountPassive(string cardId)
        {
            int count = 0;
            for (int i = 0; i < OwnedPassives.Count; i++)
            {
                if (string.Equals(OwnedPassives[i], cardId, StringComparison.OrdinalIgnoreCase))
                {
                    count += 1;
                }
            }

            return count;
        }

        public void SetPosition(float x, float z)
        {
            PosX = x;
            PosZ = z;
        }

        public void SetAim(float x, float z)
        {
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z))
            {
                return;
            }

            float magSq = (x * x) + (z * z);
            if (float.IsNaN(magSq) || float.IsInfinity(magSq) || magSq < 0.0001f)
            {
                return;
            }

            float inv = 1f / MathF.Sqrt(magSq);
            AimX = x * inv;
            AimZ = z * inv;
        }

        public void GrantInvulnerability(double untilSeconds)
        {
            InvulnerableUntilSeconds = Math.Max(InvulnerableUntilSeconds, untilSeconds);
        }

        public void RevokeInvulnerability()
        {
            InvulnerableUntilSeconds = 0.0;
        }

        public bool IsInvulnerable(double nowSeconds)
        {
            return nowSeconds < InvulnerableUntilSeconds;
        }

        public MeleeAttackParams GetEffectiveMeleeParams(GameConfig config)
        {
            return Stats.GetEffectiveMeleeParams(config);
        }
    }
}
