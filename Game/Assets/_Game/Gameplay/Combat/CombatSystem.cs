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
        DamageHit = 2,
        SkillCast = 3,
        LightningBeam = 4,
        GroundZone = 5,
        RangedShot = 6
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
        public bool TriggeredK1 { get; }
        public string ErrorCode { get; }

        private CombatCommandResult(bool accepted, bool triggeredAttack, bool triggeredK1, string errorCode)
        {
            Accepted = accepted;
            TriggeredAttack = triggeredAttack;
            TriggeredK1 = triggeredK1;
            ErrorCode = errorCode ?? string.Empty;
        }

        public static CombatCommandResult Ok(bool triggeredAttack = false, bool triggeredK1 = false) =>
            new CombatCommandResult(true, triggeredAttack, triggeredK1, string.Empty);

        public static CombatCommandResult Reject(GameplayErrorCode code) =>
            new CombatCommandResult(false, false, false, code.ToCodeString());
    }

    public sealed class ActiveProjectile
    {
        public uint Id;
        public PlayerId OwnerId;
        public int OwnerSlot;
        public AttackKind Kind;
        public K2DeliveryKind K2Kind;
        public ElementType Element;
        public bool IsBasicAttack;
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
        public float EffectDuration;
        public float EffectValue;
        public readonly HashSet<PlayerId> HitTargets = new HashSet<PlayerId>();
    }

    public sealed class ActiveGroundZone
    {
        public PlayerId OwnerId;
        public int OwnerSlot;
        public K2DeliveryKind Kind;
        public float X;
        public float Z;
        public float Radius;
        public float DamagePerSecond;
        public float RemainingSeconds;
        public float DelayRemaining;
        public float SecondaryValue;
        public float EffectDuration;
        public float TickAccumulator;
        public bool Detonated;
    }

    public sealed class CombatSystem
    {
        private readonly GameConfig _config;
        private readonly ArenaMap _map;
        private readonly GameClock _clock;
        private readonly DeterministicRng _combatRng;
        private readonly IGameLogger _logger;
        private readonly ExpOrbTable _expOrbs;
        private readonly CardDrawEngine _cards;
        private readonly RevivalSystem _revival;
        private readonly BossSystem _boss;
        private readonly BotBrain _bots;
        private readonly Dictionary<PlayerId, CombatantState> _combatants = new Dictionary<PlayerId, CombatantState>();
        private readonly List<PlayerId> _combatantKeys = new List<PlayerId>();
        private readonly List<CombatantState> _combatantListBuffer = new List<CombatantState>(8);
        private readonly List<ActiveProjectile> _projectiles = new List<ActiveProjectile>();
        private readonly Stack<ActiveProjectile> _projectilePool = new Stack<ActiveProjectile>();
        private readonly List<ActiveGroundZone> _zones = new List<ActiveGroundZone>();
        private readonly List<CombatVisualEvent> _pendingVisualEvents = new List<CombatVisualEvent>();
        private readonly List<ActiveDotTickDamage> _dotTickBuffer = new List<ActiveDotTickDamage>(8);
        private readonly List<MatchRankingEntry> _lastRankings = new List<MatchRankingEntry>();

        private uint _nextEntityId = 1u;
        private uint _nextProjectileId = 1u;
        private int _matchParticipantCount = 2;

        public ArenaMap Map => _map;
        public ExpOrbTable ExpOrbs => _expOrbs;
        public CardDrawEngine Cards => _cards;
        public RevivalSystem Revival => _revival;
        public BossSystem Boss => _boss;
        public BotBrain Bots => _bots;
        public K2ChainManager K2Manager => _cards.K2Manager;
        public int CombatantCount => _combatants.Count;
        public int ActiveProjectileCount => _projectiles.Count;
        public IReadOnlyList<ActiveProjectile> ActiveProjectiles => _projectiles;
        public IReadOnlyList<PlayerId> CombatantKeys => _combatantKeys;
        public IReadOnlyList<MatchRankingEntry> LastRankings => _lastRankings;
        public bool ExpCollectionEnabled { get; set; }
        public float DevCooldownScale { get; set; } = 1f;
        public bool ExpOrbsDirty { get; set; }
        public bool WorldPropsDirty { get; set; }
        public int BossHitsAccepted { get; private set; }
        public float BossTotalDamageAccepted { get; private set; }
        public bool IsMatchLocked { get; private set; }

        public CombatSystem(GameConfig config, ArenaMap map, GameClock clock, GameRandom random, IGameLogger logger)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            GameRandom rng = random ?? new GameRandom(1L);
            _combatRng = rng.GetStream(RandomStream.Boss);
            _logger = logger;
            _expOrbs = new ExpOrbTable(_config, _map, rng);
            _cards = new CardDrawEngine(_config, rng, _logger);
            _revival = new RevivalSystem(_config, _map, rng);
            _boss = new BossSystem(_config, _map, rng);
            _bots = new BotBrain(rng, _config);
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

        public void ResetAllForNewMatch(bool spawnExpOrbs = false, int participantCount = 0)
        {
            ClearProjectiles();
            _zones.Clear();
            _pendingVisualEvents.Clear();
            _expOrbs.Clear();
            _revival.Clear();
            _boss.Clear();
            _bots.Clear();
            _lastRankings.Clear();
            DevCooldownScale = 1f;
            BossHitsAccepted = 0;
            BossTotalDamageAccepted = 0f;
            IsMatchLocked = false;

            for (int i = 0; i < _combatantKeys.Count; i++)
            {
                CombatantState c = _combatants[_combatantKeys[i]];
                (float sx, float sz) = _map.GetSpawnPoint(c.SlotIndex, _config.MaxRoomPlayers);
                c.ResetForMatch(sx, sz);
            }

            if (spawnExpOrbs)
            {
                int n = Math.Clamp(participantCount > 0 ? participantCount : _combatantKeys.Count, _config.MinRoomPlayers, _config.MaxRoomPlayers);
                _matchParticipantCount = n;
                _expOrbs.InitializeForMatch(n);
                _revival.InitializeForMatch();
                _boss.InitializeForMatch();
                ExpCollectionEnabled = true;
                ExpOrbsDirty = true;
                WorldPropsDirty = true;
            }
            else
            {
                _matchParticipantCount = Math.Max(_config.MinRoomPlayers, _combatantKeys.Count);
                ExpCollectionEnabled = false;
                ExpOrbsDirty = false;
                WorldPropsDirty = true;
            }
        }

        public void Clear()
        {
            _combatants.Clear();
            _combatantKeys.Clear();
            ClearProjectiles();
            _zones.Clear();
            _expOrbs.Clear();
            _revival.Clear();
            _boss.Clear();
            _bots.Clear();
            _lastRankings.Clear();
            _pendingVisualEvents.Clear();
            DevCooldownScale = 1f;
            BossHitsAccepted = 0;
            BossTotalDamageAccepted = 0f;
            IsMatchLocked = false;
            ExpCollectionEnabled = false;
            ExpOrbsDirty = false;
            WorldPropsDirty = false;
        }

        public bool ForceEliminateDisconnectedPlayer(PlayerId playerId)
        {
            if (!_combatants.TryGetValue(playerId, out CombatantState actor) || actor.LifeState == LifeState.Eliminated)
            {
                return false;
            }

            _revival.ForceEliminate(actor);
            WorldPropsDirty = true;
            return true;
        }

        public void KillForTest(PlayerId victimId, PlayerId killerId)
        {
            if (!_combatants.TryGetValue(victimId, out CombatantState victim) || !victim.IsAlive)
            {
                return;
            }

            _combatants.TryGetValue(killerId, out CombatantState killer);
            victim.RevokeInvulnerability();
            victim.Status.ClearAll();
            DamageCalculator.ApplyDamage(killer, victim, victim.MaxHp * 100f, _config, _clock, _combatRng, forceCrit: false, isBasicAttack: false);
        }

        public void ForceReviveForDev(PlayerId playerId)
        {
            if (_combatants.TryGetValue(playerId, out CombatantState actor))
            {
                _revival.ForceReviveForDev(actor, _clock.ElapsedSeconds);
                WorldPropsDirty = true;
            }
        }

        public uint AddTestProjectile(CombatantState owner, float x, float z, float dirX, float dirZ, float radius)
        {
            ActiveProjectile proj = AcquireProjectile();
            proj.Id = _nextProjectileId++;
            proj.OwnerId = owner != null ? owner.PlayerId : PlayerId.Empty;
            proj.OwnerSlot = owner != null ? owner.SlotIndex : 0;
            proj.Kind = AttackKind.RangedProjectile;
            proj.K2Kind = K2DeliveryKind.None;
            proj.IsBasicAttack = true;
            proj.X = x;
            proj.Z = z;
            proj.DirX = dirX;
            proj.DirZ = dirZ;
            proj.Speed = 0f;
            proj.Radius = radius;
            proj.SplashRadius = 0f;
            proj.Damage = 10f;
            proj.RemainingDistance = 100f;
            proj.RemainingPierce = 0;
            proj.HitTargets.Clear();
            _projectiles.Add(proj);
            return proj.Id;
        }

        public void TickBots(IReadOnlyList<PlayerSlot> slots, RoomState roomState, float dt)
        {
            _bots.TickAll(slots, this, roomState, dt);
        }

        public EndOfTickOutcome EvaluateEndOfTick(RoomState currentRoomState)
        {
            FillCombatantBuffer();
            EndOfTickOutcome outcome = EndOfTickEvaluator.Evaluate(currentRoomState, _combatantListBuffer, _revival);
            if (outcome.EnteredFinalDuel)
            {
                WorldPropsDirty = true;
            }

            if (outcome.MatchEnded)
            {
                IsMatchLocked = true;
                _lastRankings.Clear();
                for (int i = 0; i < outcome.Rankings.Count; i++)
                {
                    _lastRankings.Add(outcome.Rankings[i]);
                }

                WorldPropsDirty = true;
            }

            return outcome;
        }

        private void FillCombatantBuffer()
        {
            _combatantListBuffer.Clear();
            for (int i = 0; i < _combatantKeys.Count; i++)
            {
                _combatantListBuffer.Add(_combatants[_combatantKeys[i]]);
            }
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
            RoomState roomState,
            bool pressK1 = false)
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
                return (aimTap || pressK1 || HasAimIntent(aimX, aimY))
                    ? CombatCommandResult.Reject(GameplayErrorCode.ActionForbiddenInState)
                    : CombatCommandResult.Ok();
            }

            (float nx, float nz) = ArenaMap.NormalizeMoveVector(moveX, moveY);
            actor.MoveX = nx;
            actor.MoveZ = nz;

            bool wantsAttack = aimTap || HasAimIntent(aimX, aimY);
            if (!wantsAttack && !pressK1)
            {
                return CombatCommandResult.Ok();
            }

            if (!actor.IsAlive)
            {
                return CombatCommandResult.Reject(GameplayErrorCode.ActionForbiddenInState);
            }

            if (roomState != RoomState.Playing && roomState != RoomState.FinalDuel)
            {
                if (HasAimIntent(aimX, aimY)) actor.SetAim(aimX, aimY);
                return CombatCommandResult.Ok();
            }

            if (actor.Status.IsHardCcActive)
            {
                return CombatCommandResult.Reject(GameplayErrorCode.ActionForbiddenInState);
            }

            if (HasAimIntent(aimX, aimY))
            {
                actor.SetAim(aimX, aimY);
            }

            bool triggeredK1 = false;
            if (pressK1)
            {
                triggeredK1 = TryTriggerK1(actor);
            }

            bool triggeredAttack = false;
            if (wantsAttack && !(triggeredK1 && actor.Definition.K1Kind == K1Kind.Stealth))
            {
                if (aimTap)
                {
                    CombatantState nearest = FindNearestLivingEnemy(actor, actor.Stats.Get(StatId.AttackRange), requireSight: true);
                    if (nearest != null)
                    {
                        actor.SetAim(nearest.PosX - actor.PosX, nearest.PosZ - actor.PosZ);
                    }
                }

                if (actor.AttackCooldownRemaining <= 0f)
                {
                    TriggerBasicAttack(actor);
                    triggeredAttack = true;
                }
            }

            return CombatCommandResult.Ok(triggeredAttack, triggeredK1);
        }

        public K2CastResult TriggerK2(PlayerSlot slot, PlayerId playerId, uint k2CommandSeq, float aimX, float aimY, RoomState roomState, float targetDistanceRatio = -1f)
        {
            if (float.IsNaN(aimX) || float.IsInfinity(aimX) || float.IsNaN(aimY) || float.IsInfinity(aimY))
            {
                return K2CastResult.Reject(k2CommandSeq, GameplayErrorCode.ActionForbiddenInState);
            }

            if (roomState != RoomState.Playing && roomState != RoomState.FinalDuel)
            {
                return K2CastResult.Reject(k2CommandSeq, GameplayErrorCode.ActionForbiddenInState);
            }

            if (!_combatants.TryGetValue(playerId, out CombatantState actor) || !actor.IsAlive || actor.Status.IsHardCcActive)
            {
                return K2CastResult.Reject(k2CommandSeq, GameplayErrorCode.ActionForbiddenInState);
            }

            if (((aimX * aimX) + (aimY * aimY)) > 0.01f)
            {
                actor.SetAim(aimX, aimY);
            }

            int primarySkillIndex = actor.K2Chain.Entries.Count - 1;
            for (int i = actor.K2Chain.Entries.Count - 1; i >= 0; i--)
            {
                if (actor.K2Chain.Entries[i].IsPlayerChosen)
                {
                    primarySkillIndex = i;
                    break;
                }
            }

            K2CastResult result = _cards.K2Manager.TryTriggerCast(slot, actor, k2CommandSeq);
            if (!result.Accepted)
            {
                return result;
            }

            actor.K2Chain.CooldownRemaining *= Math.Max(0f, DevCooldownScale);
            actor.RevokeInvulnerability();
            actor.Status.BreakStealth();

            float skillPower = actor.Stats.Get(StatId.SkillDamage);
            for (int i = 0; i < result.CastSkills.Count; i++)
            {
                ExecuteK2Skill(actor, result.CastSkills[i], skillPower, targetDistanceRatio, isPrimarySkill: i == primarySkillIndex);
            }

            int aftershockStacks = actor.CountPassive("P_AFTERSHOCK");
            if (aftershockStacks > 0)
            {
                float dmg = actor.Stats.Get(StatId.AttackDamage) * 0.40f * aftershockStacks;
                float radius = 2.5f * actor.Stats.Get(StatId.AreaSize);
                DealRadialDamage(actor, actor.PosX, actor.PosZ, radius, dmg, isBasicAttack: false);
                _pendingVisualEvents.Add(new CombatVisualEvent(CombatVisualEventKind.Explosion, actor.SlotIndex, actor.PosX, actor.PosZ, 0f, 0f, radius, 360f, (int)MathF.Round(dmg)));
            }

            return result;
        }

        public void Step(float deltaSeconds)
        {
            if (deltaSeconds <= 0f || IsMatchLocked)
            {
                return;
            }

            float radius = _config.DefaultCharacterRadius;
            _combatantListBuffer.Clear();

            for (int i = 0; i < _combatantKeys.Count; i++)
            {
                CombatantState actor = _combatants[_combatantKeys[i]];
                _combatantListBuffer.Add(actor);

                if (actor.AttackCooldownRemaining > 0f) actor.AttackCooldownRemaining = Math.Max(0f, actor.AttackCooldownRemaining - deltaSeconds);
                if (actor.K1CooldownRemaining > 0f) actor.K1CooldownRemaining = Math.Max(0f, actor.K1CooldownRemaining - deltaSeconds);
                if (actor.K2Chain.CooldownRemaining > 0f) actor.K2Chain.CooldownRemaining = Math.Max(0f, actor.K2Chain.CooldownRemaining - deltaSeconds);
                if (actor.HitFlashRemaining > 0f) actor.HitFlashRemaining = Math.Max(0f, actor.HitFlashRemaining - deltaSeconds);

                actor.Status.StepTimers(deltaSeconds);

                if (actor.LifeState == LifeState.Eliminated)
                {
                    continue;
                }

                // Process exact-total DoT damage ticks.
                _dotTickBuffer.Clear();
                actor.Status.StepDoTs(deltaSeconds, _config, _dotTickBuffer);
                for (int d = 0; d < _dotTickBuffer.Count; d++)
                {
                    _combatants.TryGetValue(_dotTickBuffer[d].SourceId, out CombatantState src);
                    DamageCalculator.ApplyDamage(src, actor, _dotTickBuffer[d].Damage, _config, _clock, _combatRng, forceCrit: false, isBasicAttack: false);
                }

                if (actor.LifeState == LifeState.Eliminated)
                {
                    continue;
                }

                if (!actor.Status.IsMovementBlocked)
                {
                    float speed = actor.Stats.Get(StatId.MoveSpeed) * actor.Status.MoveSpeedMultiplier;
                    int berserkStacks = actor.CountPassive("P_BERSERK");
                    if (berserkStacks > 0 && (actor.CurrentHp / Math.Max(1f, actor.MaxHp)) < 0.35f)
                    {
                        speed *= 1f + (0.10f * berserkStacks);
                    }

                    (float nextX, float nextZ) = _map.MoveWithSweptCollision(
                        actor.PosX,
                        actor.PosZ,
                        actor.MoveX * speed * deltaSeconds,
                        actor.MoveZ * speed * deltaSeconds,
                        radius,
                        ignoreWalls: actor.LifeState == LifeState.Ghost
                    );
                    actor.SetPosition(nextX, nextZ);
                }

                if (actor.IsAlive)
                {
                    float regen = actor.Stats.Get(StatId.HpRegen);
                    if (regen > 0f && actor.CurrentHp < actor.MaxHp)
                    {
                        actor.CurrentHp = Math.Min(actor.MaxHp, actor.CurrentHp + (regen * deltaSeconds));
                    }
                }
            }

            if (ExpCollectionEnabled)
            {
                List<ExpPickupResult> pickups = _expOrbs.CollectInTick(_combatantListBuffer);
                if (pickups.Count > 0)
                {
                    ExpOrbsDirty = true;
                }
            }

            StepProjectiles(deltaSeconds);
            StepGroundZones(deltaSeconds);

            if (ExpCollectionEnabled)
            {
                bool bossSpawned = _boss.Step(
                    deltaSeconds,
                    _expOrbs,
                    _combatantListBuffer,
                    _clock,
                    ev => _pendingVisualEvents.Add(ev),
                    _matchParticipantCount
                );
                if (bossSpawned)
                {
                    ExpOrbsDirty = true;
                    WorldPropsDirty = true;
                }

                if (_boss.HasSpawned)
                {
                    WorldPropsDirty = true;
                }

                for (int i = 0; i < _combatantListBuffer.Count; i++)
                {
                    CombatantState c = _combatantListBuffer[i];
                    if (c.HasPendingDeathProcessing)
                    {
                        _revival.ProcessPendingDeath(c, _revival.RevivesLocked);
                        WorldPropsDirty = true;
                    }
                }

                if (_revival.StepGhostProgression(_combatantListBuffer, deltaSeconds, _clock.ElapsedSeconds, _cards))
                {
                    WorldPropsDirty = true;
                }
            }
        }

        private bool TryTriggerK1(CombatantState actor)
        {
            if (actor.K1CooldownRemaining > 0f)
            {
                return false;
            }

            actor.RevokeInvulnerability();
            actor.K1CooldownRemaining = actor.Definition.K1CooldownSeconds * Math.Max(0f, DevCooldownScale);

            switch (actor.Definition.K1Kind)
            {
                case K1Kind.Shield:
                    actor.Status.GrantShield(actor.MaxHp * 0.30f, 3.0f);
                    break;

                case K1Kind.Dash:
                    (float dx, float dz) = _map.MoveWithSweptCollision(
                        actor.PosX, actor.PosZ,
                        actor.AimX * 4.5f, actor.AimZ * 4.5f,
                        _config.DefaultCharacterRadius,
                        ignoreWalls: false
                    );
                    actor.SetPosition(dx, dz);
                    break;

                case K1Kind.Teleport:
                    (float tx, float tz) = _map.MoveWithSweptCollision(
                        actor.PosX, actor.PosZ,
                        actor.AimX * 5.0f, actor.AimZ * 5.0f,
                        _config.DefaultCharacterRadius,
                        ignoreWalls: false
                    );
                    actor.SetPosition(tx, tz);
                    break;

                case K1Kind.Stealth:
                    actor.Status.GrantStealth(3.0f);
                    break;
            }

            _pendingVisualEvents.Add(new CombatVisualEvent(
                CombatVisualEventKind.SkillCast,
                actor.SlotIndex,
                actor.PosX,
                actor.PosZ,
                actor.AimX,
                actor.AimZ,
                1.4f,
                360f,
                (int)actor.Definition.K1Kind
            ));
            return true;
        }

        private void ExecuteK2Skill(CombatantState actor, CardDefinition skill, float skillPower, float targetDistanceRatio, bool isPrimarySkill)
        {
            float baseDmg = skillPower * skill.PowerRatio;
            float areaScale = actor.Stats.Get(StatId.AreaSize);
            float scaledRadius = skill.Radius * areaScale;

            switch (skill.DeliveryKind)
            {
                case K2DeliveryKind.ProjectileExplosive:
                case K2DeliveryKind.ProjectileSlow:
                case K2DeliveryKind.ProjectileKnockback:
                case K2DeliveryKind.ProjectilePierce:
                case K2DeliveryKind.ProjectilePoison:
                case K2DeliveryKind.ProjectileLifeSteal:
                    SpawnK2Projectile(actor, skill, baseDmg, scaledRadius);
                    break;

                case K2DeliveryKind.SelfAuraFreeze:
                    DealRadialDamage(actor, actor.PosX, actor.PosZ, scaledRadius, baseDmg, isBasicAttack: false, CcKind.Freeze, skill.Duration, 1f);
                    _pendingVisualEvents.Add(new CombatVisualEvent(CombatVisualEventKind.Explosion, actor.SlotIndex, actor.PosX, actor.PosZ, 0f, 0f, scaledRadius, 360f, (int)skill.Element));
                    break;

                case K2DeliveryKind.SelfShield:
                    actor.Status.GrantShield(baseDmg, skill.Duration, stackAmount: true);
                    _pendingVisualEvents.Add(new CombatVisualEvent(CombatVisualEventKind.SkillCast, actor.SlotIndex, actor.PosX, actor.PosZ, 0f, 0f, 1.5f, 360f, (int)MathF.Round(baseDmg)));
                    break;

                case K2DeliveryKind.LineInstant:
                    ExecuteLineInstant(actor, baseDmg, skill.Range);
                    break;

                case K2DeliveryKind.ChainLightning:
                    ExecuteChainLightning(actor, skillPower, skill.Range, scaledRadius);
                    break;

                case K2DeliveryKind.ConeSlow:
                    ExecuteConeSlow(actor, baseDmg, skill.Range, skill.Duration, skill.SecondaryValue);
                    break;

                case K2DeliveryKind.GroundLineDot:
                case K2DeliveryKind.GroundVortex:
                case K2DeliveryKind.GroundDarkDebuff:
                case K2DeliveryKind.DelayedRootArea:
                    SpawnGroundZone(actor, skill, baseDmg, scaledRadius, targetDistanceRatio, isPrimarySkill);
                    break;
            }
        }

        public static byte EncodeProjectileVisualKind(ActiveProjectile p) =>
            p.IsBasicAttack ? (byte)p.Kind : (byte)(10 + (byte)p.K2Kind);

        private void SpawnK2Projectile(CombatantState actor, CardDefinition skill, float dmg, float scaledRadius)
        {
            ActiveProjectile proj = AcquireProjectile();
            proj.Id = _nextProjectileId++;
            proj.OwnerId = actor.PlayerId;
            proj.OwnerSlot = actor.SlotIndex;
            proj.Kind = skill.DeliveryKind == K2DeliveryKind.ProjectileExplosive ? AttackKind.RangedExplosiveOrb : AttackKind.RangedProjectile;
            proj.K2Kind = skill.DeliveryKind;
            proj.Element = skill.Element;
            proj.IsBasicAttack = false;
            proj.X = actor.PosX + (actor.AimX * (_config.DefaultCharacterRadius + 0.15f));
            proj.Z = actor.PosZ + (actor.AimZ * (_config.DefaultCharacterRadius + 0.15f));
            proj.DirX = actor.AimX;
            proj.DirZ = actor.AimZ;
            proj.Speed = skill.DeliveryKind == K2DeliveryKind.ProjectileKnockback ? 9f : 14f;
            proj.Radius = skill.DeliveryKind == K2DeliveryKind.ProjectileExplosive ? 0.38f : Math.Max(0.25f, skill.Radius);
            proj.SplashRadius = skill.DeliveryKind == K2DeliveryKind.ProjectileExplosive ? scaledRadius : 0f;
            proj.Damage = dmg;
            proj.RemainingDistance = skill.Range > 0f ? skill.Range : 9f;
            proj.RemainingPierce = skill.DeliveryKind == K2DeliveryKind.ProjectilePierce ? (int)skill.SecondaryValue : 0;
            proj.EffectDuration = skill.Duration;
            proj.EffectValue = skill.SecondaryValue;
            proj.HitTargets.Clear();
            _projectiles.Add(proj);
        }

        public static float ResolveGroundZoneDistance(CardDefinition skill, float targetDistanceRatio, bool isPrimarySkill)
        {
            float range = skill != null && skill.Range > 0.1f ? skill.Range : 6.0f;
            if (targetDistanceRatio >= 0f && !float.IsNaN(targetDistanceRatio) && !float.IsInfinity(targetDistanceRatio))
            {
                return isPrimarySkill ? Math.Clamp(targetDistanceRatio, 0f, 1f) * range : range;
            }

            return skill != null && skill.DeliveryKind == K2DeliveryKind.GroundLineDot ? range * 0.5f : Math.Min(range, 5.5f);
        }

        public static float ResolveGroundZoneRadius(CardDefinition skill, float areaSize)
        {
            float baseRadius = skill != null ? skill.Radius : 0f;
            float safeArea = (areaSize > 0f && !float.IsNaN(areaSize) && !float.IsInfinity(areaSize)) ? areaSize : 1f;
            return Math.Max(0.8f, baseRadius * safeArea);
        }

        public static void ResolveGroundZoneCenter(
            float originX,
            float originZ,
            float aimX,
            float aimZ,
            float distance,
            float arenaHalfWidth,
            float arenaHalfHeight,
            out float centerX,
            out float centerZ)
        {
            float maxHalfW = Math.Max(0f, arenaHalfWidth - 0.5f);
            float maxHalfH = Math.Max(0f, arenaHalfHeight - 0.5f);
            centerX = Math.Clamp(originX + (aimX * distance), -maxHalfW, maxHalfW);
            centerZ = Math.Clamp(originZ + (aimZ * distance), -maxHalfH, maxHalfH);
        }

        private void SpawnGroundZone(CombatantState actor, CardDefinition skill, float totalDmg, float scaledRadius, float targetDistanceRatio, bool isPrimarySkill)
        {
            float dist = ResolveGroundZoneDistance(skill, targetDistanceRatio, isPrimarySkill);
            ResolveGroundZoneCenter(actor.PosX, actor.PosZ, actor.AimX, actor.AimZ, dist, _map.HalfWidth, _map.HalfHeight, out float cx, out float cz);

            var zone = new ActiveGroundZone
            {
                OwnerId = actor.PlayerId,
                OwnerSlot = actor.SlotIndex,
                Kind = skill.DeliveryKind,
                X = cx,
                Z = cz,
                Radius = ResolveGroundZoneRadius(skill, actor.Stats.Get(StatId.AreaSize)),
                DamagePerSecond = skill.Duration > 0f ? totalDmg / skill.Duration : totalDmg,
                RemainingSeconds = skill.DeliveryKind == K2DeliveryKind.DelayedRootArea ? 0.1f : skill.Duration,
                DelayRemaining = skill.DeliveryKind == K2DeliveryKind.DelayedRootArea ? skill.SecondaryValue : 0f,
                SecondaryValue = skill.SecondaryValue,
                EffectDuration = skill.Duration
            };
            _zones.Add(zone);
            float visualDuration = Math.Clamp(zone.DelayRemaining + zone.RemainingSeconds, 0.25f, 15f);
            _pendingVisualEvents.Add(new CombatVisualEvent(
                CombatVisualEventKind.GroundZone,
                actor.SlotIndex,
                cx,
                cz,
                actor.AimX,
                actor.AimZ,
                zone.Radius,
                visualDuration,
                (int)skill.Element));
        }

        private void ExecuteLineInstant(CombatantState actor, float dmg, float range)
        {
            float endX = actor.PosX + (actor.AimX * range);
            float endZ = actor.PosZ + (actor.AimZ * range);
            if (_map.SegmentHitsWall(actor.PosX, actor.PosZ, endX, endZ, out float wx, out float wz))
            {
                endX = wx;
                endZ = wz;
            }

            CombatantState firstHit = null;
            float bestDistSq = float.MaxValue;
            float maxSegLenSq = ((endX - actor.PosX) * (endX - actor.PosX)) + ((endZ - actor.PosZ) * (endZ - actor.PosZ));
            float segLen = MathF.Sqrt(Math.Max(0.0001f, maxSegLenSq));

            for (int i = 0; i < _combatantKeys.Count; i++)
            {
                CombatantState target = _combatants[_combatantKeys[i]];
                if (target.PlayerId == actor.PlayerId || !target.IsAlive) continue;

                float tx = target.PosX - actor.PosX;
                float tz = target.PosZ - actor.PosZ;
                float proj = (tx * actor.AimX) + (tz * actor.AimZ);
                if (proj < 0f || proj > segLen) continue;

                float perpSq = (tx * tx) + (tz * tz) - (proj * proj);
                if (perpSq <= (_config.DefaultCharacterRadius + 0.4f) * (_config.DefaultCharacterRadius + 0.4f) && proj * proj < bestDistSq)
                {
                    bestDistSq = proj * proj;
                    firstHit = target;
                }
            }

            if (IsLivingBoss(actor))
            {
                CombatantState boss = _boss.State;
                float tx = boss.PosX - actor.PosX;
                float tz = boss.PosZ - actor.PosZ;
                float proj = (tx * actor.AimX) + (tz * actor.AimZ);
                if (proj >= 0f && proj <= segLen)
                {
                    float perpSq = (tx * tx) + (tz * tz) - (proj * proj);
                    float bossHitR = BossHitRadius + 0.4f;
                    if (perpSq <= bossHitR * bossHitR && proj * proj < bestDistSq)
                    {
                        firstHit = boss;
                    }
                }
            }

            if (firstHit != null)
            {
                ApplyDamageWithDiagnostics(actor, firstHit, dmg, isBasicAttack: false);
            }

            _pendingVisualEvents.Add(new CombatVisualEvent(CombatVisualEventKind.LightningBeam, actor.SlotIndex, actor.PosX, actor.PosZ, actor.AimX, actor.AimZ, segLen, 0f, (int)ElementType.Lightning));
        }

        private void ExecuteChainLightning(CombatantState actor, float skillPower, float range, float jumpRadius)
        {
            float[] mults = { 1.0f, 0.75f, 0.55f, 0.40f };
            var hitIds = new HashSet<PlayerId>();
            CombatantState current = FindNearestLivingEnemy(actor, range);
            float originX = actor.PosX;
            float originZ = actor.PosZ;

            for (int hop = 0; hop < mults.Length && current != null; hop++)
            {
                float dxHop = current.PosX - originX;
                float dzHop = current.PosZ - originZ;
                float distHop = MathF.Sqrt((dxHop * dxHop) + (dzHop * dzHop));
                float dirHopX = distHop > 0.001f ? dxHop / distHop : 1f;
                float dirHopZ = distHop > 0.001f ? dzHop / distHop : 0f;
                _pendingVisualEvents.Add(new CombatVisualEvent(CombatVisualEventKind.LightningBeam, actor.SlotIndex, originX, originZ, dirHopX, dirHopZ, Math.Max(0.5f, distHop), 0f, (int)ElementType.Lightning));

                hitIds.Add(current.PlayerId);
                ApplyDamageWithDiagnostics(actor, current, skillPower * mults[hop], isBasicAttack: false);
                originX = current.PosX;
                originZ = current.PosZ;

                CombatantState next = null;
                float bestSq = jumpRadius * jumpRadius;
                for (int i = 0; i < _combatantKeys.Count; i++)
                {
                    CombatantState c = _combatants[_combatantKeys[i]];
                    if (c.PlayerId == actor.PlayerId || !c.IsAlive || hitIds.Contains(c.PlayerId)) continue;
                    float dx = c.PosX - originX;
                    float dz = c.PosZ - originZ;
                    float dSq = (dx * dx) + (dz * dz);
                    if (dSq <= bestSq)
                    {
                        bestSq = dSq;
                        next = c;
                    }
                }

                if (IsLivingBoss(actor) && !hitIds.Contains(_boss.State.PlayerId))
                {
                    float dx = _boss.State.PosX - originX;
                    float dz = _boss.State.PosZ - originZ;
                    float dSq = (dx * dx) + (dz * dz);
                    if (dSq <= bestSq)
                    {
                        next = _boss.State;
                    }
                }

                current = next;
            }
        }

        private void ExecuteConeSlow(CombatantState actor, float dmg, float range, float slowDuration, float slowStrength)
        {
            float halfConeCos = MathF.Cos(35f * (MathF.PI / 180f));
            for (int i = 0; i < _combatantKeys.Count; i++)
            {
                CombatantState target = _combatants[_combatantKeys[i]];
                if (target.PlayerId == actor.PlayerId || !target.IsAlive) continue;

                float dx = target.PosX - actor.PosX;
                float dz = target.PosZ - actor.PosZ;
                float dSq = (dx * dx) + (dz * dz);
                if (dSq > range * range) continue;

                float dist = MathF.Sqrt(Math.Max(0.0001f, dSq));
                float dot = ((dx / dist) * actor.AimX) + ((dz / dist) * actor.AimZ);
                if (dot >= halfConeCos)
                {
                    ApplyDamageWithDiagnostics(actor, target, dmg, isBasicAttack: false);
                    target.Status.ApplyCc(CcKind.Slow, slowDuration, slowStrength);
                }
            }

            if (IsLivingBoss(actor))
            {
                CombatantState boss = _boss.State;
                float dx = boss.PosX - actor.PosX;
                float dz = boss.PosZ - actor.PosZ;
                float dSq = (dx * dx) + (dz * dz);
                float maxRange = range + BossHitRadius;
                if (dSq <= maxRange * maxRange)
                {
                    float dist = MathF.Sqrt(Math.Max(0.0001f, dSq));
                    float dot = ((dx / dist) * actor.AimX) + ((dz / dist) * actor.AimZ);
                    if (dot >= halfConeCos)
                    {
                        ApplyDamageWithDiagnostics(actor, boss, dmg, isBasicAttack: false);
                        boss.Status.ApplyCc(CcKind.Slow, slowDuration, slowStrength);
                    }
                }
            }

            _pendingVisualEvents.Add(new CombatVisualEvent(CombatVisualEventKind.MeleeSlash, actor.SlotIndex, actor.PosX, actor.PosZ, actor.AimX, actor.AimZ, range, 70f, (int)MathF.Round(dmg)));
        }

        private void StepGroundZones(float dt)
        {
            for (int i = _zones.Count - 1; i >= 0; i--)
            {
                ActiveGroundZone zone = _zones[i];
                _combatants.TryGetValue(zone.OwnerId, out CombatantState owner);

                if (zone.DelayRemaining > 0f)
                {
                    zone.DelayRemaining -= dt;
                    continue;
                }

                if (zone.Kind == K2DeliveryKind.DelayedRootArea)
                {
                    if (!zone.Detonated)
                    {
                        zone.Detonated = true;
                        DealRadialDamage(owner, zone.X, zone.Z, zone.Radius, zone.DamagePerSecond, isBasicAttack: false, CcKind.Root, zone.EffectDuration, 1f);
                    }

                    _zones.RemoveAt(i);
                    continue;
                }

                zone.RemainingSeconds -= dt;
                zone.TickAccumulator += dt;

                if (zone.Kind == K2DeliveryKind.GroundVortex)
                {
                    float rSq = (zone.Radius + _config.DefaultCharacterRadius) * (zone.Radius + _config.DefaultCharacterRadius);
                    for (int k = 0; k < _combatantKeys.Count; k++)
                    {
                        CombatantState t = _combatants[_combatantKeys[k]];
                        if (t.PlayerId == zone.OwnerId || !t.IsAlive) continue;
                        float dx = zone.X - t.PosX;
                        float dz = zone.Z - t.PosZ;
                        float dSq = (dx * dx) + (dz * dz);
                        if (dSq > 0.01f && dSq <= rSq)
                        {
                            float d = MathF.Sqrt(dSq);
                            (float nx, float nz) = _map.MoveWithSweptCollision(t.PosX, t.PosZ, (dx / d) * zone.SecondaryValue * dt, (dz / d) * zone.SecondaryValue * dt, _config.DefaultCharacterRadius, false);
                            t.SetPosition(nx, nz);
                        }
                    }

                    if (IsLivingBoss(owner))
                    {
                        CombatantState boss = _boss.State;
                        float bossRSq = (zone.Radius + BossHitRadius) * (zone.Radius + BossHitRadius);
                        float dx = zone.X - boss.PosX;
                        float dz = zone.Z - boss.PosZ;
                        float dSq = (dx * dx) + (dz * dz);
                        if (dSq > 0.01f && dSq <= bossRSq)
                        {
                            float d = MathF.Sqrt(dSq);
                            (float nx, float nz) = _map.MoveWithSweptCollision(boss.PosX, boss.PosZ, (dx / d) * zone.SecondaryValue * dt * 0.5f, (dz / d) * zone.SecondaryValue * dt * 0.5f, BossHitRadius, false);
                            boss.SetPosition(nx, nz);
                        }
                    }
                }

                if (zone.TickAccumulator >= _config.DotTickIntervalSeconds)
                {
                    zone.TickAccumulator -= _config.DotTickIntervalSeconds;
                    float tickDmg = zone.DamagePerSecond * _config.DotTickIntervalSeconds;
                    float rSq = (zone.Radius + _config.DefaultCharacterRadius) * (zone.Radius + _config.DefaultCharacterRadius);
                    for (int k = 0; k < _combatantKeys.Count; k++)
                    {
                        CombatantState t = _combatants[_combatantKeys[k]];
                        if (t.PlayerId == zone.OwnerId || !t.IsAlive) continue;
                        float dx = t.PosX - zone.X;
                        float dz = t.PosZ - zone.Z;
                        if ((dx * dx) + (dz * dz) <= rSq)
                        {
                            ApplyDamageWithDiagnostics(owner, t, tickDmg, isBasicAttack: false);
                            if (zone.Kind == K2DeliveryKind.GroundDarkDebuff)
                            {
                                t.Status.ApplyOutgoingDamageDebuff(zone.SecondaryValue, 0.75f);
                            }
                        }
                    }

                    if (IsLivingBoss(owner))
                    {
                        CombatantState boss = _boss.State;
                        float bossRSq = (zone.Radius + BossHitRadius) * (zone.Radius + BossHitRadius);
                        float dx = boss.PosX - zone.X;
                        float dz = boss.PosZ - zone.Z;
                        if ((dx * dx) + (dz * dz) <= bossRSq)
                        {
                            ApplyDamageWithDiagnostics(owner, boss, tickDmg, isBasicAttack: false);
                            if (zone.Kind == K2DeliveryKind.GroundDarkDebuff)
                            {
                                boss.Status.ApplyOutgoingDamageDebuff(zone.SecondaryValue, 0.75f);
                            }
                        }
                    }
                }

                if (zone.RemainingSeconds <= 0f)
                {
                    _zones.RemoveAt(i);
                }
            }
        }

        private void DealRadialDamage(
            CombatantState attacker,
            float cx,
            float cz,
            float radius,
            float dmg,
            bool isBasicAttack,
            CcKind? cc = null,
            float ccDuration = 0f,
            float ccStrength = 1f)
        {
            float maxDist = radius + _config.DefaultCharacterRadius;
            float maxDistSq = maxDist * maxDist;
            for (int i = 0; i < _combatantKeys.Count; i++)
            {
                CombatantState target = _combatants[_combatantKeys[i]];
                if ((attacker != null && target.PlayerId == attacker.PlayerId) || !target.IsAlive)
                {
                    continue;
                }

                float dx = target.PosX - cx;
                float dz = target.PosZ - cz;
                if ((dx * dx) + (dz * dz) > maxDistSq) continue;

                if (isBasicAttack && _map.SegmentHitsWall(cx, cz, target.PosX, target.PosZ, out _, out _)) continue;
                DamageResult res = ApplyDamageWithDiagnostics(attacker, target, dmg, isBasicAttack: isBasicAttack);
                if (res.Applied)
                {
                    if (cc.HasValue && ccDuration > 0f)
                    {
                        target.Status.ApplyCc(cc.Value, ccDuration, ccStrength);
                    }

                    _pendingVisualEvents.Add(new CombatVisualEvent(CombatVisualEventKind.DamageHit, target.SlotIndex, target.PosX, target.PosZ, 0f, 0f, 0.5f, 0f, res.FinalDamage));
                }
            }

            if (IsLivingBoss(attacker))
            {
                CombatantState boss = _boss.State;
                float bossMaxDist = radius + BossHitRadius;
                float dx = boss.PosX - cx;
                float dz = boss.PosZ - cz;
                if ((dx * dx) + (dz * dz) <= bossMaxDist * bossMaxDist)
                {
                    if (isBasicAttack && _map.SegmentHitsWall(cx, cz, boss.PosX, boss.PosZ, out _, out _)) return;
                    DamageResult res = ApplyDamageWithDiagnostics(attacker, boss, dmg, isBasicAttack: isBasicAttack);
                    if (res.Applied)
                    {
                        if (cc.HasValue && ccDuration > 0f)
                        {
                            boss.Status.ApplyCc(cc.Value, ccDuration, ccStrength);
                        }

                        _pendingVisualEvents.Add(new CombatVisualEvent(CombatVisualEventKind.DamageHit, boss.SlotIndex, boss.PosX, boss.PosZ, 0f, 0f, 0.8f, 0f, res.FinalDamage));
                    }
                }
            }
        }

        private void TriggerBasicAttack(CombatantState actor)
        {
            actor.RevokeInvulnerability();
            actor.Status.BreakStealth();

            float attackSpeed = Math.Max(0.1f, actor.Stats.Get(StatId.AttackSpeed));
            int berserkStacks = actor.CountPassive("P_BERSERK");
            if (berserkStacks > 0 && (actor.CurrentHp / Math.Max(1f, actor.MaxHp)) < 0.35f)
            {
                attackSpeed *= 1f + (0.20f * berserkStacks);
            }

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

                _pendingVisualEvents.Add(new CombatVisualEvent(CombatVisualEventKind.MeleeSlash, actor.SlotIndex, actor.PosX, actor.PosZ, dirX, dirZ, melee.SlashRadius, melee.SweepAngleDeg, (int)MathF.Round(dmg)));

                float halfConeCos = MathF.Cos((melee.SweepAngleDeg * 0.5f) * (MathF.PI / 180f));
                float maxDist = melee.SlashRadius + _config.DefaultCharacterRadius;

                for (int i = 0; i < _combatantKeys.Count; i++)
                {
                    CombatantState target = _combatants[_combatantKeys[i]];
                    if (target.PlayerId == actor.PlayerId || !target.IsAlive) continue;

                    float toX = target.PosX - actor.PosX;
                    float toZ = target.PosZ - actor.PosZ;
                    float distSq = (toX * toX) + (toZ * toZ);
                    if (distSq > maxDist * maxDist) continue;

                    float dist = MathF.Sqrt(distSq);
                    float dot = dist > 0.001f ? ((toX / dist) * dirX) + ((toZ / dist) * dirZ) : 1f;
                    if (dot < halfConeCos) continue;
                    if (_map.SegmentHitsWall(actor.PosX, actor.PosZ, target.PosX, target.PosZ, out _, out _)) continue;

                    DamageResult result = ApplyDamageWithDiagnostics(actor, target, dmg);
                    if (result.Applied)
                    {
                        _pendingVisualEvents.Add(new CombatVisualEvent(CombatVisualEventKind.DamageHit, target.SlotIndex, target.PosX, target.PosZ, 0f, 0f, 0.5f, 0f, result.FinalDamage));
                    }
                }

                if (IsLivingBoss(actor))
                {
                    CombatantState boss = _boss.State;
                    float bossMaxDist = melee.SlashRadius + BossHitRadius;
                    float toX = boss.PosX - actor.PosX;
                    float toZ = boss.PosZ - actor.PosZ;
                    float distSq = (toX * toX) + (toZ * toZ);
                    if (distSq <= bossMaxDist * bossMaxDist)
                    {
                        float dist = MathF.Sqrt(distSq);
                        float dot = dist > 0.001f ? ((toX / dist) * dirX) + ((toZ / dist) * dirZ) : 1f;
                        if (dot >= halfConeCos && !_map.SegmentHitsWall(actor.PosX, actor.PosZ, boss.PosX, boss.PosZ, out _, out _))
                        {
                            DamageResult result = ApplyDamageWithDiagnostics(actor, boss, dmg);
                            if (result.Applied)
                            {
                                _pendingVisualEvents.Add(new CombatVisualEvent(CombatVisualEventKind.DamageHit, boss.SlotIndex, boss.PosX, boss.PosZ, 0f, 0f, 0.8f, 0f, result.FinalDamage));
                            }
                        }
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
                proj.K2Kind = K2DeliveryKind.None;
                proj.Element = ElementType.None;
                proj.IsBasicAttack = true;
                proj.X = actor.PosX + (dx * (_config.DefaultCharacterRadius + 0.15f));
                proj.Z = actor.PosZ + (dz * (_config.DefaultCharacterRadius + 0.15f));
                // A muzzle against cover must start its sweep on the shooter's side.
                if (_map.SegmentHitsWall(actor.PosX, actor.PosZ, proj.X, proj.Z, out _, out _))
                {
                    proj.X = actor.PosX;
                    proj.Z = actor.PosZ;
                }
                proj.DirX = dx;
                proj.DirZ = dz;
                proj.Speed = speed;
                proj.Radius = actor.Definition.ProjectileRadius;
                proj.SplashRadius = splash;
                proj.Damage = i == 0 ? baseDamage : baseDamage * _config.SecondarySlashDamageRatio;
                proj.RemainingDistance = range;
                proj.RemainingPierce = pierce;
                proj.EffectDuration = 0f;
                proj.EffectValue = 0f;
                proj.HitTargets.Clear();
                _projectiles.Add(proj);
            }

            _pendingVisualEvents.Add(new CombatVisualEvent(CombatVisualEventKind.RangedShot, actor.SlotIndex, actor.PosX, actor.PosZ, actor.AimX, actor.AimZ, 0.6f, 0f, (int)actor.Definition.AttackKind));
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
                    // Keep splash origins just outside the closed wall rectangle.
                    float backoff = proj.IsBasicAttack ? 0.001f : 0f;
                    proj.X = wallX - proj.DirX * backoff;
                    proj.Z = wallZ - proj.DirZ * backoff;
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
                        float extraLs = proj.K2Kind == K2DeliveryKind.ProjectileLifeSteal ? proj.EffectValue : 0f;
                        DamageResult res = ApplyDamageWithDiagnostics(attacker, hit, proj.Damage, isBasicAttack: proj.IsBasicAttack, extraLifeStealRatio: extraLs);
                        if (res.Applied)
                        {
                            ApplyK2ProjectileHitEffect(proj, hit, attacker);
                            _pendingVisualEvents.Add(new CombatVisualEvent(CombatVisualEventKind.DamageHit, hit.SlotIndex, hit.PosX, hit.PosZ, 0f, 0f, 0.5f, 0f, res.FinalDamage));
                        }

                        if (proj.RemainingPierce > 0) proj.RemainingPierce -= 1;
                        else remove = true;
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

        private void ApplyK2ProjectileHitEffect(ActiveProjectile proj, CombatantState hit, CombatantState attacker)
        {
            switch (proj.K2Kind)
            {
                case K2DeliveryKind.ProjectileSlow:
                    hit.Status.ApplyCc(CcKind.Slow, proj.EffectDuration, proj.EffectValue);
                    break;
                case K2DeliveryKind.ProjectilePoison:
                    float poisonTotal = (attacker != null ? attacker.Stats.Get(StatId.SkillDamage) : proj.Damage) * proj.EffectValue;
                    hit.Status.AddDoT(new DoTInstance(proj.OwnerId, poisonTotal, proj.EffectDuration, _config.DotTickIntervalSeconds));
                    break;
                case K2DeliveryKind.ProjectileKnockback:
                    (float kx, float kz) = _map.MoveWithSweptCollision(hit.PosX, hit.PosZ, proj.DirX * proj.EffectValue, proj.DirZ * proj.EffectValue, _config.DefaultCharacterRadius, false);
                    hit.SetPosition(kx, kz);
                    break;
            }
        }

        private void DetonateOrb(ActiveProjectile proj, float targetRadius)
        {
            _combatants.TryGetValue(proj.OwnerId, out CombatantState attacker);
            int elementValue = proj.IsBasicAttack ? (int)ElementType.Dark : (int)proj.Element;
            _pendingVisualEvents.Add(new CombatVisualEvent(CombatVisualEventKind.Explosion, proj.OwnerSlot, proj.X, proj.Z, 0f, 0f, proj.SplashRadius, 360f, elementValue));
            DealRadialDamage(attacker, proj.X, proj.Z, proj.SplashRadius, proj.Damage, proj.IsBasicAttack);
        }

        private const float BossHitRadius = 1.15f;

        private bool IsLivingBoss(CombatantState attacker) =>
            _boss.IsAlive && _boss.State != null && (attacker == null || _boss.State.PlayerId != attacker.PlayerId);

        private DamageResult ApplyDamageWithDiagnostics(
            CombatantState attacker,
            CombatantState target,
            float rawDamage,
            bool isBasicAttack = true,
            float extraLifeStealRatio = 0f)
        {
            DamageResult result = DamageCalculator.ApplyDamage(
                attacker,
                target,
                rawDamage,
                _config,
                _clock,
                _combatRng,
                isBasicAttack: isBasicAttack,
                extraLifeStealRatio: extraLifeStealRatio);
            if (result.Applied && _boss.State != null && target.PlayerId == _boss.State.PlayerId)
            {
                BossHitsAccepted++;
                BossTotalDamageAccepted += result.FinalDamage;
            }

            return result;
        }

        private CombatantState TryFindFirstHitEnemy(ActiveProjectile proj, float targetRadius)
        {
            float hitRadius = proj.Radius + targetRadius;
            float hitRadiusSq = hitRadius * hitRadius;
            for (int i = 0; i < _combatantKeys.Count; i++)
            {
                CombatantState target = _combatants[_combatantKeys[i]];
                if (target.PlayerId == proj.OwnerId || !target.IsAlive || proj.HitTargets.Contains(target.PlayerId)) continue;

                float dx = target.PosX - proj.X;
                float dz = target.PosZ - proj.Z;
                if ((dx * dx) + (dz * dz) <= hitRadiusSq &&
                    (!proj.IsBasicAttack || !_map.SegmentHitsWall(proj.X, proj.Z, target.PosX, target.PosZ, out _, out _))) return target;
            }

            if (_boss.IsAlive && _boss.State != null && _boss.State.PlayerId != proj.OwnerId && !proj.HitTargets.Contains(_boss.State.PlayerId))
            {
                float bRad = proj.Radius + BossHitRadius;
                float dx = _boss.State.PosX - proj.X;
                float dz = _boss.State.PosZ - proj.Z;
                if ((dx * dx) + (dz * dz) <= bRad * bRad &&
                    (!proj.IsBasicAttack || !_map.SegmentHitsWall(proj.X, proj.Z, _boss.State.PosX, _boss.State.PosZ, out _, out _))) return _boss.State;
            }

            return null;
        }

        private CombatantState FindNearestLivingEnemy(CombatantState actor, float maxRange, bool requireSight = false)
        {
            float bestDistSq = maxRange * maxRange;
            CombatantState best = null;
            for (int i = 0; i < _combatantKeys.Count; i++)
            {
                CombatantState candidate = _combatants[_combatantKeys[i]];
                if (candidate.PlayerId == actor.PlayerId || !candidate.IsAlive || candidate.Status.IsStealthed) continue;

                float dx = candidate.PosX - actor.PosX;
                float dz = candidate.PosZ - actor.PosZ;
                float distSq = (dx * dx) + (dz * dz);
                if (distSq <= bestDistSq && (!requireSight || !_map.SegmentHitsWall(actor.PosX, actor.PosZ, candidate.PosX, candidate.PosZ, out _, out _)))
                {
                    bestDistSq = distSq;
                    best = candidate;
                }
            }

            if (_boss.IsAlive && _boss.State != null && _boss.State.PlayerId != actor.PlayerId)
            {
                float dx = _boss.State.PosX - actor.PosX;
                float dz = _boss.State.PosZ - actor.PosZ;
                float distSq = (dx * dx) + (dz * dz);
                if (distSq <= bestDistSq && (!requireSight || !_map.SegmentHitsWall(actor.PosX, actor.PosZ, _boss.State.PosX, _boss.State.PosZ, out _, out _)))
                {
                    best = _boss.State;
                }
            }

            return best;
        }

        private bool HasAimIntent(float aimX, float aimY)
        {
            float deadzone = _config.AimDeadzone;
            return ((aimX * aimX) + (aimY * aimY)) >= (deadzone * deadzone);
        }

        private ActiveProjectile AcquireProjectile() => _projectilePool.Count > 0 ? _projectilePool.Pop() : new ActiveProjectile();

        private void ReleaseProjectile(ActiveProjectile proj)
        {
            proj.HitTargets.Clear();
            _projectilePool.Push(proj);
        }

        private void ClearProjectiles()
        {
            for (int i = 0; i < _projectiles.Count; i++) ReleaseProjectile(_projectiles[i]);
            _projectiles.Clear();
        }
    }
}
