using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Session;

namespace Arena.Gameplay
{
    public enum CombatVisualEventKind : byte
    {
        MeleeSlash = 0,
        Explosion = 1,
        DamageHit = 2
    }

    public readonly struct CombatVisualEvent
    {
        public CombatVisualEventKind Kind { get; }
        public int ActorSlot { get; }
        public float X { get; }
        public float Z { get; }
        public float DirX { get; }
        public float DirZ { get; }
        public float Radius { get; }
        public float AngleDeg { get; }
        public int Value { get; }

        public CombatVisualEvent(
            CombatVisualEventKind kind,
            int actorSlot,
            float x,
            float z,
            float dirX,
            float dirZ,
            float radius,
            float angleDeg,
            int value)
        {
            Kind = kind;
            ActorSlot = actorSlot;
            X = x;
            Z = z;
            DirX = dirX;
            DirZ = dirZ;
            Radius = radius;
            AngleDeg = angleDeg;
            Value = value;
        }
    }

    public readonly struct CombatCommandResult
    {
        public bool Accepted { get; }
        public bool TriggeredAttack { get; }
        public string ErrorCode { get; }

        private CombatCommandResult(bool accepted, bool triggeredAttack, string errorCode)
        {
            Accepted = accepted;
            TriggeredAttack = triggeredAttack;
            ErrorCode = errorCode ?? string.Empty;
        }

        public static CombatCommandResult Ok(bool triggeredAttack = false) => new CombatCommandResult(true, triggeredAttack, string.Empty);
        public static CombatCommandResult Reject(GameplayErrorCode code) => new CombatCommandResult(false, false, code.ToCodeString());
    }

    public sealed class ActiveProjectile
    {
        public uint Id;
        public PlayerId OwnerId;
        public int OwnerSlot;
        public AttackKind Kind;
        public float X;
        public float Z;
        public float DirX;
        public float DirZ;
        public float Speed;
        public float Radius;
        public float SplashRadius;
        public float Damage;
        public float RemainingDistance;
        public int RemainingPierce;
        public readonly HashSet<PlayerId> HitTargets = new HashSet<PlayerId>();
    }

    public sealed class CombatSystem
    {
        private readonly GameConfig _config;
        private readonly ArenaMap _map;
        private readonly GameClock _clock;
        private readonly DeterministicRng _combatRng;
        private readonly IGameLogger _logger;
        private readonly Dictionary<PlayerId, CombatantState> _combatants = new Dictionary<PlayerId, CombatantState>();
        private readonly List<PlayerId> _combatantKeys = new List<PlayerId>();
        private readonly List<ActiveProjectile> _projectiles = new List<ActiveProjectile>();
        private readonly Stack<ActiveProjectile> _projectilePool = new Stack<ActiveProjectile>();
        private readonly List<CombatVisualEvent> _pendingVisualEvents = new List<CombatVisualEvent>();

        private uint _nextEntityId = 1u;
        private uint _nextProjectileId = 1u;

        public ArenaMap Map => _map;
        public int CombatantCount => _combatants.Count;
        public int ActiveProjectileCount => _projectiles.Count;
        public IReadOnlyList<ActiveProjectile> ActiveProjectiles => _projectiles;
        public IReadOnlyList<PlayerId> CombatantKeys => _combatantKeys;

        public CombatSystem(GameConfig config, ArenaMap map, GameClock clock, GameRandom random, IGameLogger logger)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _combatRng = (random ?? new GameRandom(1L)).GetStream(RandomStream.Boss);
            _logger = logger;
        }

        public CombatantState AddOrUpdateCombatant(PlayerId playerId, int slotIndex, string displayName, string characterId, RoomState roomState)
        {
            CharacterDefinition def = CharacterCatalog.GetOrDefault(characterId, _logger, out _);
            if (_combatants.TryGetValue(playerId, out CombatantState existing))
            {
                existing.DisplayName = string.IsNullOrWhiteSpace(displayName) ? existing.DisplayName : displayName.Trim();
                if (roomState == RoomState.Lobby && !string.Equals(existing.CharacterId, def.Id, StringComparison.OrdinalIgnoreCase))
                {
                    existing.SetCharacter(def);
                }

                return existing;
            }

            (float sx, float sz) = _map.GetSpawnPoint(slotIndex, _config.MaxRoomPlayers);
            var created = new CombatantState(new EntityId(_nextEntityId++), playerId, slotIndex, displayName, def, sx, sz);
            _combatants[playerId] = created;
            _combatantKeys.Add(playerId);
            return created;
        }

        public bool SetCharacterInLobby(PlayerId playerId, string characterId, RoomState roomState)
        {
            if (roomState != RoomState.Lobby || !_combatants.TryGetValue(playerId, out CombatantState combatant))
            {
                return false;
            }

            CharacterDefinition def = CharacterCatalog.GetOrDefault(characterId, _logger, out _);
            combatant.SetCharacter(def);
            return true;
        }

        public bool TryGetCombatant(PlayerId playerId, out CombatantState combatant)
        {
            return _combatants.TryGetValue(playerId, out combatant);
        }

        public void RemoveCombatant(PlayerId playerId)
        {
            if (_combatants.Remove(playerId))
            {
                _combatantKeys.Remove(playerId);
            }
        }

        public void ResetAllForNewMatch()
        {
            ClearProjectiles();
            _pendingVisualEvents.Clear();
            for (int i = 0; i < _combatantKeys.Count; i++)
            {
                CombatantState c = _combatants[_combatantKeys[i]];
                (float sx, float sz) = _map.GetSpawnPoint(c.SlotIndex, _config.MaxRoomPlayers);
                c.ResetForMatch(sx, sz);
            }
        }

        public void Clear()
        {
            _combatants.Clear();
            _combatantKeys.Clear();
            ClearProjectiles();
            _pendingVisualEvents.Clear();
        }

        public int DrainVisualEvents(List<CombatVisualEvent> target)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            target.Clear();
            int count = _pendingVisualEvents.Count;
            if (count == 0)
            {
                return 0;
            }

            for (int i = 0; i < count; i++)
            {
                target.Add(_pendingVisualEvents[i]);
            }

            _pendingVisualEvents.Clear();
            return count;
        }

        public List<CombatVisualEvent> DrainVisualEvents()
        {
            var copy = new List<CombatVisualEvent>(_pendingVisualEvents.Count);
            DrainVisualEvents(copy);
            return copy;
        }

        public CombatCommandResult ApplyCommand(
            PlayerId playerId,
            float moveX,
            float moveY,
            float aimX,
            float aimY,
            bool aimTap,
            RoomState roomState)
        {
            if (!_combatants.TryGetValue(playerId, out CombatantState actor))
            {
                return CombatCommandResult.Reject(GameplayErrorCode.ActionForbiddenInState);
            }

            if (roomState == RoomState.Loading || roomState == RoomState.Offline || roomState == RoomState.Results)
            {
                actor.MoveX = 0f;
                actor.MoveZ = 0f;
                return CombatCommandResult.Reject(GameplayErrorCode.ActionForbiddenInState);
            }

            if (actor.LifeState == LifeState.Eliminated)
            {
                actor.MoveX = 0f;
                actor.MoveZ = 0f;
                return aimTap || HasAimIntent(aimX, aimY)
                    ? CombatCommandResult.Reject(GameplayErrorCode.ActionForbiddenInState)
                    : CombatCommandResult.Ok();
            }

            (float nx, float nz) = ArenaMap.NormalizeMoveVector(moveX, moveY);
            actor.MoveX = nx;
            actor.MoveZ = nz;

            bool wantsAttack = aimTap || HasAimIntent(aimX, aimY);
            if (!wantsAttack)
            {
                return CombatCommandResult.Ok();
            }

            if (!actor.IsAlive)
            {
                return CombatCommandResult.Reject(GameplayErrorCode.ActionForbiddenInState);
            }

            // Allow free movement in Lobby to preserve LAN connectivity tests, while restricting attacks to active matches.
            if (roomState != RoomState.Playing && roomState != RoomState.FinalDuel)
            {
                if (HasAimIntent(aimX, aimY))
                {
                    actor.SetAim(aimX, aimY);
                }

                return CombatCommandResult.Ok();
            }

            if (aimTap)
            {
                CombatantState nearest = FindNearestLivingEnemy(actor, actor.Stats.Get(StatId.AttackRange));
                if (nearest != null)
                {
                    actor.SetAim(nearest.PosX - actor.PosX, nearest.PosZ - actor.PosZ);
                }
                else if (HasAimIntent(aimX, aimY))
                {
                    actor.SetAim(aimX, aimY);
                }
            }
            else
            {
                actor.SetAim(aimX, aimY);
            }

            if (actor.AttackCooldownRemaining > 0f)
            {
                return CombatCommandResult.Ok();
            }

            TriggerBasicAttack(actor);
            return CombatCommandResult.Ok(triggeredAttack: true);
        }

        public void Step(float deltaSeconds)
        {
            if (deltaSeconds <= 0f)
            {
                return;
            }

            float radius = _config.DefaultCharacterRadius;
            for (int i = 0; i < _combatantKeys.Count; i++)
            {
                CombatantState actor = _combatants[_combatantKeys[i]];
                if (actor.AttackCooldownRemaining > 0f)
                {
                    actor.AttackCooldownRemaining = Math.Max(0f, actor.AttackCooldownRemaining - deltaSeconds);
                }

                if (actor.HitFlashRemaining > 0f)
                {
                    actor.HitFlashRemaining = Math.Max(0f, actor.HitFlashRemaining - deltaSeconds);
                }

                if (actor.LifeState == LifeState.Eliminated)
                {
                    continue;
                }

                float speed = actor.Stats.Get(StatId.MoveSpeed);
                (float nextX, float nextZ) = _map.MoveWithSweptCollision(
                    actor.PosX,
                    actor.PosZ,
                    actor.MoveX * speed * deltaSeconds,
                    actor.MoveZ * speed * deltaSeconds,
                    radius,
                    ignoreWalls: actor.LifeState == LifeState.Ghost
                );
                actor.SetPosition(nextX, nextZ);

                if (actor.IsAlive)
                {
                    float regen = actor.Stats.Get(StatId.HpRegen);
                    if (regen > 0f && actor.CurrentHp < actor.MaxHp)
                    {
                        actor.CurrentHp = Math.Min(actor.MaxHp, actor.CurrentHp + (regen * deltaSeconds));
                    }
                }
            }

            StepProjectiles(deltaSeconds);
        }

        private void TriggerBasicAttack(CombatantState actor)
        {
            actor.RevokeInvulnerability();
            float attackSpeed = Math.Max(0.1f, actor.Stats.Get(StatId.AttackSpeed));
            actor.AttackCooldownRemaining = 1f / attackSpeed;

            if (actor.Definition.AttackKind == AttackKind.MeleeArc)
            {
                ExecuteMeleeArc(actor);
                return;
            }

            SpawnProjectiles(actor);
        }

        private void ExecuteMeleeArc(CombatantState actor)
        {
            MeleeAttackParams melee = actor.GetEffectiveMeleeParams(_config);
            float baseDamage = actor.Stats.Get(StatId.AttackDamage);
            float baseAngleRad = MathF.Atan2(actor.AimZ, actor.AimX);
            float spreadRad = _config.MeleeExtraProjectileAngleDeg * (MathF.PI / 180f);

            for (int slashIndex = 0; slashIndex < melee.SlashCount; slashIndex++)
            {
                float offsetFactor = melee.SlashCount == 1 ? 0f : (slashIndex - ((melee.SlashCount - 1) * 0.5f));
                float slashAngle = baseAngleRad + (offsetFactor * spreadRad);
                float dirX = MathF.Cos(slashAngle);
                float dirZ = MathF.Sin(slashAngle);
                float dmg = slashIndex == 0 ? baseDamage : baseDamage * _config.SecondarySlashDamageRatio;

                _pendingVisualEvents.Add(new CombatVisualEvent(
                    CombatVisualEventKind.MeleeSlash,
                    actor.SlotIndex,
                    actor.PosX,
                    actor.PosZ,
                    dirX,
                    dirZ,
                    melee.SlashRadius,
                    melee.SweepAngleDeg,
                    (int)MathF.Round(dmg)
                ));

                float halfConeCos = MathF.Cos((melee.SweepAngleDeg * 0.5f) * (MathF.PI / 180f));
                float maxDist = melee.SlashRadius + _config.DefaultCharacterRadius;

                for (int i = 0; i < _combatantKeys.Count; i++)
                {
                    CombatantState target = _combatants[_combatantKeys[i]];
                    if (target.PlayerId == actor.PlayerId || !target.IsAlive)
                    {
                        continue;
                    }

                    float toX = target.PosX - actor.PosX;
                    float toZ = target.PosZ - actor.PosZ;
                    float distSq = (toX * toX) + (toZ * toZ);
                    if (distSq > maxDist * maxDist)
                    {
                        continue;
                    }

                    float dist = MathF.Sqrt(distSq);
                    float dot = dist > 0.001f ? ((toX / dist) * dirX) + ((toZ / dist) * dirZ) : 1f;
                    if (dot < halfConeCos)
                    {
                        continue;
                    }

                    if (_map.SegmentHitsWall(actor.PosX, actor.PosZ, target.PosX, target.PosZ, out _, out _))
                    {
                        continue;
                    }

                    DamageResult result = DamageCalculator.ApplyDamage(actor, target, dmg, _config, _clock, _combatRng);
                    if (result.Applied)
                    {
                        _pendingVisualEvents.Add(new CombatVisualEvent(
                            CombatVisualEventKind.DamageHit,
                            target.SlotIndex,
                            target.PosX,
                            target.PosZ,
                            0f,
                            0f,
                            0.5f,
                            0f,
                            result.FinalDamage
                        ));
                    }
                }
            }
        }

        private void SpawnProjectiles(CombatantState actor)
        {
            int count = Math.Max(1, (int)MathF.Round(actor.Stats.Get(StatId.ProjectileCount)));
            float baseDamage = actor.Stats.Get(StatId.AttackDamage);
            float baseAngleRad = MathF.Atan2(actor.AimZ, actor.AimX);
            const float spreadRad = 0.16f;
            float speed = actor.Stats.Get(StatId.ProjectileSpeed);
            float range = actor.Stats.Get(StatId.AttackRange);
            int pierce = Math.Max(0, (int)MathF.Round(actor.Stats.Get(StatId.ProjectilePierce)));
            float splash = actor.Definition.SplashRadius * actor.Stats.Get(StatId.AreaSize);

            for (int i = 0; i < count; i++)
            {
                float offsetFactor = count == 1 ? 0f : (i - ((count - 1) * 0.5f));
                float angle = baseAngleRad + (offsetFactor * spreadRad);
                float dx = MathF.Cos(angle);
                float dz = MathF.Sin(angle);

                ActiveProjectile proj = AcquireProjectile();
                proj.Id = _nextProjectileId++;
                proj.OwnerId = actor.PlayerId;
                proj.OwnerSlot = actor.SlotIndex;
                proj.Kind = actor.Definition.AttackKind;
                proj.X = actor.PosX + (dx * (_config.DefaultCharacterRadius + 0.15f));
                proj.Z = actor.PosZ + (dz * (_config.DefaultCharacterRadius + 0.15f));
                proj.DirX = dx;
                proj.DirZ = dz;
                proj.Speed = speed;
                proj.Radius = actor.Definition.ProjectileRadius;
                proj.SplashRadius = splash;
                proj.Damage = i == 0 ? baseDamage : baseDamage * _config.SecondarySlashDamageRatio;
                proj.RemainingDistance = range;
                proj.RemainingPierce = pierce;
                proj.HitTargets.Clear();
                _projectiles.Add(proj);
            }
        }

        private void StepProjectiles(float dt)
        {
            float targetRadius = _config.DefaultCharacterRadius;
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                ActiveProjectile proj = _projectiles[i];
                float travel = Math.Min(proj.Speed * dt, proj.RemainingDistance);
                float nextX = proj.X + (proj.DirX * travel);
                float nextZ = proj.Z + (proj.DirZ * travel);

                bool remove = false;
                bool hitWall = _map.SegmentHitsWall(proj.X, proj.Z, nextX, nextZ, out float wallX, out float wallZ);
                if (hitWall)
                {
                    proj.X = wallX;
                    proj.Z = wallZ;
                    remove = true;
                }
                else
                {
                    proj.X = nextX;
                    proj.Z = nextZ;
                    proj.RemainingDistance -= travel;
                }

                if (proj.Kind == AttackKind.RangedExplosiveOrb)
                {
                    bool hitEnemy = TryFindFirstHitEnemy(proj, targetRadius) != null;
                    if (hitEnemy || hitWall || proj.RemainingDistance <= 0.001f)
                    {
                        DetonateOrb(proj, targetRadius);
                        remove = true;
                    }
                }
                else
                {
                    CombatantState hit = TryFindFirstHitEnemy(proj, targetRadius);
                    if (hit != null)
                    {
                        proj.HitTargets.Add(hit.PlayerId);
                        _combatants.TryGetValue(proj.OwnerId, out CombatantState attacker);
                        DamageResult res = DamageCalculator.ApplyDamage(attacker, hit, proj.Damage, _config, _clock, _combatRng);
                        if (res.Applied)
                        {
                            _pendingVisualEvents.Add(new CombatVisualEvent(
                                CombatVisualEventKind.DamageHit,
                                hit.SlotIndex,
                                hit.PosX,
                                hit.PosZ,
                                0f,
                                0f,
                                0.5f,
                                0f,
                                res.FinalDamage
                            ));
                        }

                        if (proj.RemainingPierce > 0)
                        {
                            proj.RemainingPierce -= 1;
                        }
                        else
                        {
                            remove = true;
                        }
                    }

                    if (proj.RemainingDistance <= 0.001f || MathF.Abs(proj.X) >= _map.HalfWidth || MathF.Abs(proj.Z) >= _map.HalfHeight)
                    {
                        remove = true;
                    }
                }

                if (remove)
                {
                    ReleaseProjectile(proj);
                    _projectiles.RemoveAt(i);
                }
            }
        }

        private void DetonateOrb(ActiveProjectile proj, float targetRadius)
        {
            _combatants.TryGetValue(proj.OwnerId, out CombatantState attacker);
            _pendingVisualEvents.Add(new CombatVisualEvent(
                CombatVisualEventKind.Explosion,
                proj.OwnerSlot,
                proj.X,
                proj.Z,
                0f,
                0f,
                proj.SplashRadius,
                360f,
                (int)MathF.Round(proj.Damage)
            ));

            float maxDist = proj.SplashRadius + targetRadius;
            float maxDistSq = maxDist * maxDist;
            for (int i = 0; i < _combatantKeys.Count; i++)
            {
                CombatantState target = _combatants[_combatantKeys[i]];
                if (target.PlayerId == proj.OwnerId || !target.IsAlive)
                {
                    continue;
                }

                float dx = target.PosX - proj.X;
                float dz = target.PosZ - proj.Z;
                if ((dx * dx) + (dz * dz) > maxDistSq)
                {
                    continue;
                }

                DamageResult res = DamageCalculator.ApplyDamage(attacker, target, proj.Damage, _config, _clock, _combatRng);
                if (res.Applied)
                {
                    _pendingVisualEvents.Add(new CombatVisualEvent(
                        CombatVisualEventKind.DamageHit,
                        target.SlotIndex,
                        target.PosX,
                        target.PosZ,
                        0f,
                        0f,
                        0.5f,
                        0f,
                        res.FinalDamage
                    ));
                }
            }
        }

        private CombatantState TryFindFirstHitEnemy(ActiveProjectile proj, float targetRadius)
        {
            float hitRadius = proj.Radius + targetRadius;
            float hitRadiusSq = hitRadius * hitRadius;
            for (int i = 0; i < _combatantKeys.Count; i++)
            {
                CombatantState target = _combatants[_combatantKeys[i]];
                if (target.PlayerId == proj.OwnerId || !target.IsAlive || proj.HitTargets.Contains(target.PlayerId))
                {
                    continue;
                }

                float dx = target.PosX - proj.X;
                float dz = target.PosZ - proj.Z;
                if ((dx * dx) + (dz * dz) <= hitRadiusSq)
                {
                    return target;
                }
            }

            return null;
        }

        private CombatantState FindNearestLivingEnemy(CombatantState actor, float maxRange)
        {
            float maxRangeSq = maxRange * maxRange;
            float bestDistSq = maxRangeSq;
            CombatantState best = null;

            for (int i = 0; i < _combatantKeys.Count; i++)
            {
                CombatantState candidate = _combatants[_combatantKeys[i]];
                if (candidate.PlayerId == actor.PlayerId || !candidate.IsAlive)
                {
                    continue;
                }

                float dx = candidate.PosX - actor.PosX;
                float dz = candidate.PosZ - actor.PosZ;
                float distSq = (dx * dx) + (dz * dz);
                if (distSq <= bestDistSq)
                {
                    bestDistSq = distSq;
                    best = candidate;
                }
            }

            return best;
        }

        private bool HasAimIntent(float aimX, float aimY)
        {
            float deadzone = _config.AimDeadzone;
            return ((aimX * aimX) + (aimY * aimY)) >= (deadzone * deadzone);
        }

        private ActiveProjectile AcquireProjectile()
        {
            return _projectilePool.Count > 0 ? _projectilePool.Pop() : new ActiveProjectile();
        }

        private void ReleaseProjectile(ActiveProjectile proj)
        {
            proj.HitTargets.Clear();
            _projectilePool.Push(proj);
        }

        private void ClearProjectiles()
        {
            for (int i = 0; i < _projectiles.Count; i++)
            {
                ReleaseProjectile(_projectiles[i]);
            }

            _projectiles.Clear();
        }
    }
}
