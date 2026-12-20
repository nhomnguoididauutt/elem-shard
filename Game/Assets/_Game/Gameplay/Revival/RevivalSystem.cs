using System;
using System.Collections.Generic;
using Arena.Core;

namespace Arena.Gameplay
{
    public sealed class HeartPickupRecord
    {
        public uint HeartId { get; }
        public PlayerId OwnerPlayerId { get; }
        public float PosX { get; }
        public float PosZ { get; }
        public bool IsCollected { get; set; }

        public HeartPickupRecord(uint heartId, PlayerId ownerPlayerId, float posX, float posZ)
        {
            HeartId = heartId;
            OwnerPlayerId = ownerPlayerId;
            PosX = posX;
            PosZ = posZ;
        }
    }

    public sealed class AltarRecord
    {
        public uint AltarId { get; }
        public float PosX { get; }
        public float PosZ { get; }
        public float Radius { get; }
        public bool IsActive { get; set; } = true;

        public AltarRecord(uint altarId, float posX, float posZ, float radius = 2.6f)
        {
            AltarId = altarId;
            PosX = posX;
            PosZ = posZ;
            Radius = radius;
        }
    }

    public sealed class RevivalSystem
    {
        private const float HeartPickupRadius = 1.6f;

        private readonly GameConfig _config;
        private readonly ArenaMap _map;
        private readonly DeterministicRng _rng;
        private readonly List<HeartPickupRecord> _hearts = new List<HeartPickupRecord>();
        private readonly HashSet<PlayerId> _playersWithHeartsSpawned = new HashSet<PlayerId>();
        private readonly List<AltarRecord> _altars = new List<AltarRecord>();
        private uint _nextHeartId = 1u;
        private int _nextEliminatedOrder = 1;

        public bool RevivesLocked { get; private set; }
        public IReadOnlyList<HeartPickupRecord> Hearts => _hearts;
        public IReadOnlyList<AltarRecord> Altars => _altars;

        public RevivalSystem(GameConfig config, ArenaMap map, GameRandom random)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _rng = (random ?? new GameRandom(1L)).GetStream(RandomStream.Exp);
        }

        public void InitializeForMatch()
        {
            Clear();
            RevivesLocked = false;
            _nextEliminatedOrder = 1;

            (float ax, float az)[] altarCandidates =
            {
                (-18f, -18f),
                (18f, -18f),
                (0f, 20f)
            };

            for (int i = 0; i < altarCandidates.Length; i++)
            {
                (float x, float z) = FindClearSpot(altarCandidates[i].ax, altarCandidates[i].az, 1.5f);
                _altars.Add(new AltarRecord((uint)(i + 1), x, z, radius: 2.8f));
            }
        }

        // UX-007: Spawn at most HeartsRequired (5) private hearts per player per match, strictly on first Ghost transition.
        public void EnsurePrivateHeartsSpawned(PlayerId ownerPlayerId)
        {
            if (RevivesLocked || ownerPlayerId == PlayerId.Empty || !_playersWithHeartsSpawned.Add(ownerPlayerId))
            {
                return;
            }

            float margin = 5.0f;
            float minX = -_map.HalfWidth + margin;
            float maxX = _map.HalfWidth - margin;
            float minZ = -_map.HalfHeight + margin;
            float maxZ = _map.HalfHeight - margin;
            int required = Math.Max(1, _config.HeartsRequired);

            for (int i = 0; i < required; i++)
            {
                float hx = 0f;
                float hz = 0f;
                for (int attempt = 0; attempt < 24; attempt++)
                {
                    float cx = minX + ((maxX - minX) * _rng.NextFloat01());
                    float cz = minZ + ((maxZ - minZ) * _rng.NextFloat01());
                    if (!_map.OverlapsAnyWall(cx, cz, 0.7f))
                    {
                        hx = cx;
                        hz = cz;
                        break;
                    }
                }

                _hearts.Add(new HeartPickupRecord(_nextHeartId++, ownerPlayerId, hx, hz));
            }
        }

        public void CopyPrivateHeartsForOwner(PlayerId ownerPlayerId, List<HeartPickupRecord> target)
        {
            target.Clear();
            if (ownerPlayerId == PlayerId.Empty) return;
            for (int i = 0; i < _hearts.Count; i++)
            {
                if (_hearts[i].OwnerPlayerId == ownerPlayerId)
                {
                    target.Add(_hearts[i]);
                }
            }
        }

        public string TryCollectSpecificHeart(CombatantState actor, uint heartId, double nowSeconds, CardDrawEngine cards)
        {
            if (RevivesLocked)
            {
                return GameplayErrorCode.ReviveLockedInFinalDuel.ToCodeString();
            }

            if (actor == null || actor.IsBoss || actor.LifeState != LifeState.Ghost)
            {
                return GameplayErrorCode.ActionForbiddenInState.ToCodeString();
            }

            if (actor.UsedHeartRevive)
            {
                return GameplayErrorCode.ReviveMethodExhausted.ToCodeString();
            }

            HeartPickupRecord heart = null;
            for (int i = 0; i < _hearts.Count; i++)
            {
                if (_hearts[i].HeartId == heartId)
                {
                    heart = _hearts[i];
                    break;
                }
            }

            if (heart == null || heart.OwnerPlayerId != actor.PlayerId)
            {
                return GameplayErrorCode.HeartNotOwned.ToCodeString();
            }

            if (heart.IsCollected)
            {
                return GameplayErrorCode.ActionForbiddenInState.ToCodeString();
            }

            heart.IsCollected = true;
            actor.HeartsCollected += 1;
            if (actor.HeartsCollected >= _config.HeartsRequired)
            {
                TryCompleteHeartRevive(actor, nowSeconds, cards);
            }

            return string.Empty;
        }

        public void Clear()
        {
            _hearts.Clear();
            _playersWithHeartsSpawned.Clear();
            _altars.Clear();
            _nextHeartId = 1u;
            RevivesLocked = false;
            _nextEliminatedOrder = 1;
        }

        public void LockForFinalDuel(IReadOnlyList<CombatantState> combatants)
        {
            RevivesLocked = true;
            for (int i = 0; i < _hearts.Count; i++)
            {
                _hearts[i].IsCollected = true;
            }

            for (int i = 0; i < _altars.Count; i++)
            {
                _altars[i].IsActive = false;
            }

            if (combatants == null)
            {
                return;
            }

            for (int i = 0; i < combatants.Count; i++)
            {
                CombatantState c = combatants[i];
                if (c != null && !c.IsBoss && c.LifeState == LifeState.Ghost)
                {
                    MarkEliminated(c, inFinalDuel: true);
                }
            }
        }

        public void ProcessPendingDeath(CombatantState actor, bool inFinalDuel)
        {
            if (actor == null || actor.IsBoss || !actor.HasPendingDeathProcessing)
            {
                return;
            }

            actor.HasPendingDeathProcessing = false;
            actor.DeathCount += 1;
            actor.ActiveCardOffer = null;
            actor.MoveX = 0f;
            actor.MoveZ = 0f;
            actor.Status.ClearAll();
            actor.RevokeInvulnerability();

            bool canRevive = !RevivesLocked && !inFinalDuel && (!actor.UsedHeartRevive || !actor.UsedAltarRevive);
            if (!canRevive)
            {
                MarkEliminated(actor, inFinalDuel);
                return;
            }

            actor.LifeState = LifeState.Ghost;
            actor.AltarProgressSeconds = 0f;
            if (!actor.UsedHeartRevive)
            {
                EnsurePrivateHeartsSpawned(actor.PlayerId);
            }
        }

        public void MarkEliminated(CombatantState actor, bool inFinalDuel)
        {
            if (actor == null || actor.IsBoss)
            {
                return;
            }

            actor.LifeState = LifeState.Eliminated;
            actor.DiedInFinalDuel = actor.DiedInFinalDuel || inFinalDuel;
            actor.MoveX = 0f;
            actor.MoveZ = 0f;
            actor.HeartsCollected = 0;
            actor.AltarProgressSeconds = 0f;
            if (actor.EliminatedOrder == 0)
            {
                actor.EliminatedOrder = _nextEliminatedOrder++;
            }
        }

        public void ForceEliminate(CombatantState actor)
        {
            if (actor == null || actor.IsBoss)
            {
                return;
            }

            actor.CurrentHp = 0f;
            actor.LifeState = LifeState.Eliminated;
            actor.MoveX = 0f;
            actor.MoveZ = 0f;
            actor.HeartsCollected = 0;
            actor.AltarProgressSeconds = 0f;
            actor.UsedHeartRevive = true;
            actor.UsedAltarRevive = true;
            actor.Status.ClearAll();
            if (actor.EliminatedOrder == 0)
            {
                actor.EliminatedOrder = _nextEliminatedOrder++;
            }
        }

        public bool StepGhostProgression(IReadOnlyList<CombatantState> combatants, float dt, double nowSeconds, CardDrawEngine cards)
        {
            if (RevivesLocked || dt <= 0f || combatants == null)
            {
                return false;
            }

            bool anyChanged = false;
            float heartRadiusSq = HeartPickupRadius * HeartPickupRadius;

            for (int i = 0; i < combatants.Count; i++)
            {
                CombatantState c = combatants[i];
                if (c == null || c.IsBoss || c.LifeState != LifeState.Ghost)
                {
                    continue;
                }

                if (!c.UsedHeartRevive)
                {
                    EnsurePrivateHeartsSpawned(c.PlayerId);
                    for (int h = 0; h < _hearts.Count; h++)
                    {
                        HeartPickupRecord heart = _hearts[h];
                        if (heart.IsCollected || heart.OwnerPlayerId != c.PlayerId)
                        {
                            continue;
                        }

                        float dx = c.PosX - heart.PosX;
                        float dz = c.PosZ - heart.PosZ;
                        if ((dx * dx) + (dz * dz) <= heartRadiusSq)
                        {
                            heart.IsCollected = true;
                            c.HeartsCollected += 1;
                            anyChanged = true;
                            if (c.HeartsCollected >= _config.HeartsRequired)
                            {
                                TryCompleteHeartRevive(c, nowSeconds, cards);
                                break;
                            }
                        }
                    }
                }

                if (c.LifeState != LifeState.Ghost)
                {
                    continue;
                }

                if (!c.UsedAltarRevive)
                {
                    bool standingOnAltar = false;
                    for (int a = 0; a < _altars.Count; a++)
                    {
                        AltarRecord altar = _altars[a];
                        if (!altar.IsActive)
                        {
                            continue;
                        }

                        float dx = c.PosX - altar.PosX;
                        float dz = c.PosZ - altar.PosZ;
                        if ((dx * dx) + (dz * dz) <= altar.Radius * altar.Radius)
                        {
                            standingOnAltar = true;
                            break;
                        }
                    }

                    if (standingOnAltar)
                    {
                        c.AltarProgressSeconds = Math.Min(_config.AltarDurationSeconds, c.AltarProgressSeconds + dt);
                        anyChanged = true;
                        if (c.AltarProgressSeconds >= _config.AltarDurationSeconds - 0.0001f)
                        {
                            TryCompleteAltarRevive(c, nowSeconds, cards);
                        }
                    }
                }
            }

            return anyChanged;
        }

        public string TryCompleteHeartRevive(CombatantState actor, double nowSeconds, CardDrawEngine cards)
        {
            if (RevivesLocked)
            {
                return GameplayErrorCode.ReviveLockedInFinalDuel.ToCodeString();
            }

            if (actor == null || actor.IsBoss || actor.LifeState != LifeState.Ghost)
            {
                return GameplayErrorCode.ActionForbiddenInState.ToCodeString();
            }

            if (actor.UsedHeartRevive || actor.RevivedDeathCount == actor.DeathCount)
            {
                return GameplayErrorCode.ReviveMethodExhausted.ToCodeString();
            }

            actor.UsedHeartRevive = true;
            actor.HeartsCollected = 0;
            ExecuteRevive(actor, nowSeconds, cards);
            return string.Empty;
        }

        public string TryCompleteAltarRevive(CombatantState actor, double nowSeconds, CardDrawEngine cards)
        {
            if (RevivesLocked)
            {
                return GameplayErrorCode.ReviveLockedInFinalDuel.ToCodeString();
            }

            if (actor == null || actor.IsBoss || actor.LifeState != LifeState.Ghost)
            {
                return GameplayErrorCode.ActionForbiddenInState.ToCodeString();
            }

            if (actor.UsedAltarRevive || actor.RevivedDeathCount == actor.DeathCount)
            {
                return GameplayErrorCode.ReviveMethodExhausted.ToCodeString();
            }

            actor.UsedAltarRevive = true;
            ExecuteRevive(actor, nowSeconds, cards);
            return string.Empty;
        }

        public void ForceReviveForDev(CombatantState actor, double nowSeconds)
        {
            if (actor == null || actor.IsBoss)
            {
                return;
            }

            actor.LifeState = LifeState.Alive;
            actor.CurrentHp = actor.MaxHp;
            actor.AltarProgressSeconds = 0f;
            actor.Status.ClearAll();
            actor.GrantInvulnerability(nowSeconds + _config.ReviveInvulnerableSeconds);
        }

        private void ExecuteRevive(CombatantState actor, double nowSeconds, CardDrawEngine cards)
        {
            actor.RevivedDeathCount = actor.DeathCount;
            actor.LifeState = LifeState.Alive;
            actor.AltarProgressSeconds = 0f;
            actor.Status.ClearAll();
            cards?.ApplyRevivalRules(actor);
            actor.CurrentHp = actor.MaxHp;
            (float sx, float sz) = _map.GetSpawnPoint(actor.SlotIndex, _config.MaxRoomPlayers);
            actor.SetPosition(sx, sz);
            actor.GrantInvulnerability(nowSeconds + _config.ReviveInvulnerableSeconds);
        }

        private (float x, float z) FindClearSpot(float targetX, float targetZ, float radius)
        {
            if (!_map.OverlapsAnyWall(targetX, targetZ, radius))
            {
                return (targetX, targetZ);
            }

            for (int r = 2; r <= 12; r += 2)
            {
                for (int a = 0; a < 8; a++)
                {
                    float ang = (a / 8f) * MathF.PI * 2f;
                    float cx = Math.Clamp(targetX + (MathF.Cos(ang) * r), -_map.HalfWidth + 3f, _map.HalfWidth - 3f);
                    float cz = Math.Clamp(targetZ + (MathF.Sin(ang) * r), -_map.HalfHeight + 3f, _map.HalfHeight - 3f);
                    if (!_map.OverlapsAnyWall(cx, cz, radius))
                    {
                        return (cx, cz);
                    }
                }
            }

            return (0f, 0f);
        }
    }
}
