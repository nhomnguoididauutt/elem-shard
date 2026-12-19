using System;
using System.Collections.Generic;
using Arena.Core;

namespace Arena.Gameplay
{
    public sealed class BossSystem
    {
        private const string BossId = "BOSS_CORE_GUARDIAN";
        private const float BossMaxHpBase = 550f;
        private const float BossHpPerPlayer = 120f;
        private const float BossAttackDamage = 28f;
        private const float BossMoveSpeed = 4.2f;
        private const float BossAttackRange = 2.8f;
        private const float BossAttackInterval = 1.15f;

        private readonly GameConfig _config;
        private readonly ArenaMap _map;
        private readonly DeterministicRng _rng;
        private float _scheduledSpawnSeconds;
        private float _matchElapsedSeconds;
        private bool _rewardGranted;
        private bool _hasSpawned;

        public CombatantState State { get; private set; }
        public bool HasSpawned => _hasSpawned;
        public bool IsAlive => _hasSpawned && State != null && State.IsAlive;
        public float ScheduledSpawnSeconds => _scheduledSpawnSeconds;
        public bool ExpRefilledByBoss { get; private set; }

        public BossSystem(GameConfig config, ArenaMap map, GameRandom random)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _rng = (random ?? new GameRandom(1L)).GetStream(RandomStream.Boss);
        }

        public void InitializeForMatch()
        {
            Clear();
            float range = Math.Max(0f, _config.BossMaxSpawnSeconds - _config.BossMinSpawnSeconds);
            _scheduledSpawnSeconds = _config.BossMinSpawnSeconds + (range * _rng.NextFloat01());
        }

        public void Clear()
        {
            State = null;
            _hasSpawned = false;
            _rewardGranted = false;
            _matchElapsedSeconds = 0f;
            ExpRefilledByBoss = false;
        }

        public bool Step(
            float dt,
            ExpOrbTable expOrbs,
            IReadOnlyList<CombatantState> players,
            GameClock clock,
            Action<CombatVisualEvent> onVisualEvent,
            int participantCount)
        {
            if (dt <= 0f)
            {
                return false;
            }

            bool spawnedThisTick = false;
            _matchElapsedSeconds += dt;

            if (!_hasSpawned)
            {
                bool timeTriggered = _matchElapsedSeconds >= _scheduledSpawnSeconds;
                bool lowExpTriggered = expOrbs != null &&
                                       expOrbs.ExpCap > 0 &&
                                       (expOrbs.RemainingGroundExp / (float)expOrbs.ExpCap) < _config.BossEarlyExpRatio;

                if (timeTriggered || lowExpTriggered)
                {
                    SpawnInternal(expOrbs, participantCount);
                    spawnedThisTick = true;
                }
            }

            if (!_hasSpawned || State == null)
            {
                return spawnedThisTick;
            }

            if (!State.IsAlive)
            {
                if (!_rewardGranted)
                {
                    _rewardGranted = true;
                    GrantKillReward(players);
                }

                return spawnedThisTick;
            }

            if (State.AttackCooldownRemaining > 0f)
            {
                State.AttackCooldownRemaining = Math.Max(0f, State.AttackCooldownRemaining - dt);
            }

            if (State.HitFlashRemaining > 0f)
            {
                State.HitFlashRemaining = Math.Max(0f, State.HitFlashRemaining - dt);
            }

            State.Status.StepTimers(dt);
            CombatantState target = FindNearestLivingPlayer(players);
            if (target == null)
            {
                return spawnedThisTick;
            }

            float dx = target.PosX - State.PosX;
            float dz = target.PosZ - State.PosZ;
            float distSq = (dx * dx) + (dz * dz);
            float dist = MathF.Sqrt(Math.Max(0.0001f, distSq));
            State.SetAim(dx, dz);

            if (dist > BossAttackRange * 0.85f && !State.Status.IsMovementBlocked)
            {
                float nx = dx / dist;
                float nz = dz / dist;
                float step = BossMoveSpeed * State.Status.MoveSpeedMultiplier * dt;
                (float px, float pz) = _map.MoveWithSweptCollision(State.PosX, State.PosZ, nx * step, nz * step, 1.0f, ignoreWalls: false);
                State.SetPosition(px, pz);
            }
            else if (State.AttackCooldownRemaining <= 0f)
            {
                State.AttackCooldownRemaining = BossAttackInterval;
                DamageResult res = DamageCalculator.ApplyDamage(State, target, BossAttackDamage, _config, clock, _rng, forceCrit: false, isBasicAttack: true);
                onVisualEvent?.Invoke(new CombatVisualEvent(
                    CombatVisualEventKind.Explosion,
                    255,
                    State.PosX,
                    State.PosZ,
                    State.AimX,
                    State.AimZ,
                    BossAttackRange,
                    360f,
                    res.Applied ? res.FinalDamage : 0
                ));
            }

            return spawnedThisTick;
        }

        public string TryForceSpawn(ExpOrbTable expOrbs, int participantCount = 2)
        {
            if (_hasSpawned)
            {
                return GameplayErrorCode.BossAlreadySpawned.ToCodeString();
            }

            SpawnInternal(expOrbs, participantCount);
            return string.Empty;
        }

        private void SpawnInternal(ExpOrbTable expOrbs, int participantCount)
        {
            _hasSpawned = true;
            _rewardGranted = false;

            int scaledCount = Math.Clamp(participantCount, _config.MinRoomPlayers, _config.MaxRoomPlayers);
            float[] bossStats = CharacterDefinition.CreateStatArray(
                maxHp: BossMaxHpBase + (BossHpPerPlayer * scaledCount),
                armor: 20f,
                hpRegen: 0f,
                lifeSteal: 0f,
                attackDamage: BossAttackDamage,
                attackSpeed: 1f,
                critChance: 0f,
                critDamage: 1.5f,
                moveSpeed: BossMoveSpeed,
                projectileSpeed: 1f,
                projectileCount: 1f,
                attackRange: BossAttackRange,
                projectilePierce: 0f,
                skillDamage: BossAttackDamage,
                cooldownReduction: 0f,
                areaSize: 1f,
                expBonus: 0f,
                expPickupRadius: 0f,
                rarityLuck: 0f
            );

            var bossDef = new CharacterDefinition(
                id: BossId,
                displayName: "Tinh Thach Vuong",
                attackKind: AttackKind.MeleeArc,
                k1Kind: K1Kind.Shield,
                primaryColorHex: "#DB243D",
                baseStats: bossStats,
                projectileRadius: 0.5f,
                splashRadius: 0f,
                k1CooldownSeconds: 999f
            );

            State = new CombatantState(new EntityId(9000u), PlayerId.NewId(), 255, "BOSS", bossDef, 0f, 0f, isBoss: true);
            State.CurrentHp = State.MaxHp;

            if (expOrbs != null)
            {
                int refilled = expOrbs.RefillToCapOnce();
                ExpRefilledByBoss = refilled > 0 || expOrbs.HasRefilledOnce;
            }
        }

        private void GrantKillReward(IReadOnlyList<CombatantState> players)
        {
            if (State == null || State.LastHitByPlayerId == PlayerId.Empty || players == null)
            {
                return;
            }

            for (int i = 0; i < players.Count; i++)
            {
                CombatantState c = players[i];
                if (c != null && !c.IsBoss && c.PlayerId == State.LastHitByPlayerId)
                {
                    c.KilledBoss = true;
                    ExpOrbTable.GrantDirectLevelKeepPercent(c, _config);
                    return;
                }
            }
        }

        private CombatantState FindNearestLivingPlayer(IReadOnlyList<CombatantState> players)
        {
            if (players == null || State == null)
            {
                return null;
            }

            CombatantState best = null;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < players.Count; i++)
            {
                CombatantState p = players[i];
                if (p == null || p.IsBoss || !p.IsAlive || p.Status.IsStealthed)
                {
                    continue;
                }

                float dx = p.PosX - State.PosX;
                float dz = p.PosZ - State.PosZ;
                float distSq = (dx * dx) + (dz * dz);
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    best = p;
                }
            }

            return best;
        }
    }
}
