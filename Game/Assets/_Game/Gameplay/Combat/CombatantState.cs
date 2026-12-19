using System;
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
        public float HitFlashRemaining { get; set; }
        public int Kills { get; set; }
        public float TotalPlayerDamageDealt { get; set; }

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
            InvulnerableUntilSeconds = 0.0;
        }

        public void ResetForMatch(float startX, float startZ)
        {
            Stats = new RuntimeStats(Definition.BaseStats);
            LifeState = LifeState.Alive;
            PosX = startX;
            PosZ = startZ;
            MoveX = 0f;
            MoveZ = 0f;
            CurrentHp = MaxHp;
            AttackCooldownRemaining = 0f;
            HitFlashRemaining = 0f;
            InvulnerableUntilSeconds = 0.0;
            Kills = 0;
            TotalPlayerDamageDealt = 0f;
        }

        public void SetPosition(float x, float z)
        {
            PosX = x;
            PosZ = z;
        }

        public void SetAim(float x, float z)
        {
            float magSq = (x * x) + (z * z);
            if (magSq < 0.0001f)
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
