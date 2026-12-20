using System;
using System.Collections.Generic;
using Arena.Core;

namespace Arena.Gameplay
{
    public sealed class BossSystem
    {
        private const string BossId = "BOSS_CORE_GUARDIAN";
        private const float BossCollisionRadius = 1.0f;
        private const float PathReplanIntervalSeconds = 0.45f;
        private const float TargetDriftReplanThresholdSq = 6.25f;
        private const float WaypointReachDistanceSq = 0.81f;

        private readonly GameConfig _config;
        private readonly ArenaMap _map;
        private readonly DeterministicRng _rng;
        private readonly ArenaGridPathfinder _pathfinder;
        private readonly List<(float x, float z)> _waypoints = new List<(float x, float z)>(32);
        private int _waypointIndex;
        private float _replanCooldown;
        private PlayerId _lastPathTargetId;
        private float _lastPathTargetX;
        private float _lastPathTargetZ;
        private float _scheduledSpawnSeconds;
        private float _matchElapsedSeconds;
        private bool _rewardGranted;
        private bool _hasSpawned;

        public CombatantState State { get; private set; }
        public bool HasSpawned => _hasSpawned;
        public bool IsAlive => _hasSpawned && State != null && State.IsAlive;
        public float ScheduledSpawnSeconds => _scheduledSpawnSeconds;
        public bool ExpRefilledByBoss { get; private set; }
        public int PathReplanCount { get; private set; }

        public BossSystem(GameConfig config, ArenaMap map, GameRandom random)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _rng = (random ?? new GameRandom(1L)).GetStream(RandomStream.Boss);
            _pathfinder = new ArenaGridPathfinder(_map, BossCollisionRadius + 0.05f);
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
            _waypoints.Clear();
            _waypointIndex = 0;
            _replanCooldown = 0f;
            _lastPathTargetId = PlayerId.Empty;
            PathReplanCount = 0;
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
                // UX-011: Boss spawns ONLY when remaining ground EXP <= 20% of initial ExpCap (no timer trigger).
                bool lowExpTriggered = expOrbs != null &&
                                       expOrbs.ExpCap > 0 &&
                                       (expOrbs.RemainingGroundExp / (float)expOrbs.ExpCap) <= (_config.BossEarlyExpRatio + 0.0001f);

                if (lowExpTriggered)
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

            if (dist > _config.BossAttackRange * 0.85f && !State.Status.IsMovementBlocked)
            {
                if (_replanCooldown > 0f)
                {
                    _replanCooldown = Math.Max(0f, _replanCooldown - dt);
                }

                float moveDirX = dx / dist;
                float moveDirZ = dz / dist;

                if (_pathfinder.HasDirectClearPath(State.PosX, State.PosZ, target.PosX, target.PosZ))
                {
                    _waypoints.Clear();
                    _waypointIndex = 0;
                }
                else
                {
                    float targetDriftX = target.PosX - _lastPathTargetX;
                    float targetDriftZ = target.PosZ - _lastPathTargetZ;
                    bool targetMovedSignificantly = ((targetDriftX * targetDriftX) + (targetDriftZ * targetDriftZ)) > TargetDriftReplanThresholdSq;
                    bool needsReplan = _waypointIndex >= _waypoints.Count ||
                                       target.PlayerId != _lastPathTargetId ||
                                       (_replanCooldown <= 0f && targetMovedSignificantly);

                    if (needsReplan && _replanCooldown <= 0f)
                    {
                        _replanCooldown = PathReplanIntervalSeconds;
                        _lastPathTargetId = target.PlayerId;
                        _lastPathTargetX = target.PosX;
                        _lastPathTargetZ = target.PosZ;
                        _waypointIndex = 0;
                        _pathfinder.TryFindPath(State.PosX, State.PosZ, target.PosX, target.PosZ, _waypoints);
                        PathReplanCount++;
                    }

                    while (_waypointIndex < _waypoints.Count)
                    {
                        (float wx, float wz) = _waypoints[_waypointIndex];
                        float wdx = wx - State.PosX;
                        float wdz = wz - State.PosZ;
                        if ((wdx * wdx) + (wdz * wdz) <= WaypointReachDistanceSq)
                        {
                            _waypointIndex++;
                        }
                        else
                        {
                            float wDist = MathF.Sqrt((wdx * wdx) + (wdz * wdz));
                            moveDirX = wdx / wDist;
                            moveDirZ = wdz / wDist;
                            break;
                        }
                    }
                }

                float step = _config.BossMoveSpeed * State.Status.MoveSpeedMultiplier * dt;
                (float px, float pz) = _map.MoveWithSweptCollision(State.PosX, State.PosZ, moveDirX * step, moveDirZ * step, BossCollisionRadius, ignoreWalls: false);
                State.SetPosition(px, pz);
            }
            else if (State.AttackCooldownRemaining <= 0f)
            {
                State.AttackCooldownRemaining = _config.BossAttackInterval;
                DamageResult res = DamageCalculator.ApplyDamage(State, target, _config.BossAttackDamage, _config, clock, _rng, forceCrit: false, isBasicAttack: true);
                onVisualEvent?.Invoke(new CombatVisualEvent(
                    CombatVisualEventKind.Explosion,
                    255,
                    State.PosX,
                    State.PosZ,
                    State.AimX,
                    State.AimZ,
                    _config.BossAttackRange,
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
                maxHp: _config.BossMaxHpBase + (_config.BossHpPerPlayer * scaledCount),
                armor: _config.BossArmor,
                hpRegen: 0f,
                lifeSteal: 0f,
                attackDamage: _config.BossAttackDamage,
                attackSpeed: 1f,
                critChance: 0f,
                critDamage: 1.5f,
                moveSpeed: _config.BossMoveSpeed,
                projectileSpeed: 1f,
                projectileCount: 1f,
                attackRange: _config.BossAttackRange,
                projectilePierce: 0f,
                skillDamage: _config.BossAttackDamage,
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
