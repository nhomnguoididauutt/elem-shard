using System;
using System.Collections.Generic;
using Arena.Core;

namespace Arena.Gameplay
{
    public sealed class ExpOrbRecord
    {
        public uint OrbId { get; }
        public float PosX { get; }
        public float PosZ { get; }
        public int Value { get; }
        public bool IsCollected { get; set; }

        public ExpOrbRecord(uint orbId, float posX, float posZ, int value)
        {
            OrbId = orbId;
            PosX = posX;
            PosZ = posZ;
            Value = value;
        }
    }

    public readonly struct ExpPickupResult
    {
        public bool Collected { get; }
        public uint OrbId { get; }
        public PlayerId PlayerId { get; }
        public int GrantedExp { get; }
        public int NewLevel { get; }
        public int NewCurrentExp { get; }
        public int NewPendingUpgrades { get; }
        public string ErrorCode { get; }

        private ExpPickupResult(bool collected, uint orbId, PlayerId playerId, int grantedExp, int newLevel, int newCurrentExp, int newPendingUpgrades, string errorCode)
        {
            Collected = collected;
            OrbId = orbId;
            PlayerId = playerId;
            GrantedExp = grantedExp;
            NewLevel = newLevel;
            NewCurrentExp = newCurrentExp;
            NewPendingUpgrades = newPendingUpgrades;
            ErrorCode = errorCode ?? string.Empty;
        }

        public static ExpPickupResult Success(uint orbId, CombatantState actor, int grantedExp) =>
            new ExpPickupResult(true, orbId, actor.PlayerId, grantedExp, actor.Level, actor.CurrentExp, actor.PendingUpgradeCount, string.Empty);

        public static ExpPickupResult Fail(uint orbId, GameplayErrorCode code) =>
            new ExpPickupResult(false, orbId, PlayerId.Empty, 0, 0, 0, 0, code.ToCodeString());
    }

    public sealed class ExpOrbTable
    {
        private readonly GameConfig _config;
        private readonly ArenaMap _map;
        private readonly DeterministicRng _rng;
        private readonly List<ExpOrbRecord> _orbs = new List<ExpOrbRecord>();
        private readonly Dictionary<uint, ExpOrbRecord> _orbById = new Dictionary<uint, ExpOrbRecord>();
        private uint _nextOrbId = 1u;
        private bool _refilledOnce;

        public int ExpCap { get; private set; }
        public bool HasRefilledOnce => _refilledOnce;
        public IReadOnlyList<ExpOrbRecord> AllOrbs => _orbs;

        public int RemainingGroundExp
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < _orbs.Count; i++)
                {
                    if (!_orbs[i].IsCollected)
                    {
                        sum += _orbs[i].Value;
                    }
                }

                return sum;
            }
        }

        public ExpOrbTable(GameConfig config, ArenaMap map, GameRandom random)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _rng = (random ?? new GameRandom(1L)).GetStream(RandomStream.Exp);
        }

        public void InitializeForMatch(int initialParticipantCount)
        {
            Clear();
            ExpCap = _config.CalculateExpCap(initialParticipantCount);
            SpawnAmount(ExpCap);
        }

        public void InitializeEmptyForTesting(int expCap)
        {
            Clear();
            ExpCap = Math.Max(0, expCap);
        }

        public uint AddOrbForTesting(float x, float z, int value)
        {
            uint id = _nextOrbId++;
            var orb = new ExpOrbRecord(id, x, z, Math.Max(1, value));
            _orbs.Add(orb);
            _orbById[id] = orb;
            return id;
        }

        public void Clear()
        {
            _orbs.Clear();
            _orbById.Clear();
            _nextOrbId = 1u;
            _refilledOnce = false;
            ExpCap = 0;
        }

        public int RefillToCapOnce()
        {
            if (_refilledOnce)
            {
                return 0;
            }

            _refilledOnce = true;
            int deficit = Math.Max(0, ExpCap - RemainingGroundExp);
            if (deficit > 0)
            {
                SpawnAmount(deficit);
            }

            return deficit;
        }

        public List<ExpOrbRecord> GetUncollectedOrbs()
        {
            var list = new List<ExpOrbRecord>();
            for (int i = 0; i < _orbs.Count; i++)
            {
                if (!_orbs[i].IsCollected)
                {
                    list.Add(_orbs[i]);
                }
            }

            return list;
        }

        public void CopyUncollectedOrbs(List<ExpOrbRecord> target)
        {
            target.Clear();
            for (int i = 0; i < _orbs.Count; i++)
            {
                if (!_orbs[i].IsCollected)
                {
                    target.Add(_orbs[i]);
                }
            }
        }

        public ExpPickupResult TryCollectOrb(CombatantState actor, uint orbId)
        {
            if (actor == null || !actor.IsAlive)
            {
                return ExpPickupResult.Fail(orbId, GameplayErrorCode.ActionForbiddenInState);
            }

            if (!_orbById.TryGetValue(orbId, out ExpOrbRecord orb) || orb.IsCollected)
            {
                return ExpPickupResult.Fail(orbId, GameplayErrorCode.OrbAlreadyCollected);
            }

            orb.IsCollected = true;
            float bonus = 1f + Math.Max(0f, actor.Stats.Get(StatId.ExpBonus));
            int granted = Math.Max(1, (int)MathF.Round(orb.Value * bonus));
            GrantExp(actor, granted, _config);
            return ExpPickupResult.Success(orbId, actor, granted);
        }

        public List<ExpPickupResult> CollectInTick(IReadOnlyList<CombatantState> combatants)
        {
            var results = new List<ExpPickupResult>();
            if (combatants == null || combatants.Count == 0)
            {
                return results;
            }

            for (int i = 0; i < _orbs.Count; i++)
            {
                ExpOrbRecord orb = _orbs[i];
                if (orb.IsCollected)
                {
                    continue;
                }

                CombatantState winner = null;
                float bestDistSq = float.MaxValue;

                for (int c = 0; c < combatants.Count; c++)
                {
                    CombatantState candidate = combatants[c];
                    if (candidate == null || !candidate.IsAlive)
                    {
                        continue;
                    }

                    float pickupRadius = candidate.Stats.Get(StatId.ExpPickupRadius);
                    float dx = candidate.PosX - orb.PosX;
                    float dz = candidate.PosZ - orb.PosZ;
                    float distSq = (dx * dx) + (dz * dz);
                    if (distSq > pickupRadius * pickupRadius)
                    {
                        continue;
                    }

                    bool isCloser = distSq < bestDistSq - 0.0001f;
                    bool isTieWithSmallerEntity = MathF.Abs(distSq - bestDistSq) <= 0.0001f &&
                                                  winner != null &&
                                                  candidate.EntityId.Value < winner.EntityId.Value;

                    if (winner == null || isCloser || isTieWithSmallerEntity)
                    {
                        winner = candidate;
                        bestDistSq = distSq;
                    }
                }

                if (winner != null)
                {
                    ExpPickupResult res = TryCollectOrb(winner, orb.OrbId);
                    if (res.Collected)
                    {
                        results.Add(res);
                    }
                }
            }

            return results;
        }

        public static int GrantExp(CombatantState actor, int amount, GameConfig config)
        {
            if (actor == null || amount <= 0 || config == null)
            {
                return 0;
            }

            actor.CurrentExp += amount;
            int levelsGained = 0;

            while (true)
            {
                int needed = config.CalculateExpRequiredForNextLevel(actor.Level);
                if (actor.CurrentExp < needed)
                {
                    break;
                }

                actor.CurrentExp -= needed;
                actor.Level += 1;
                actor.PendingUpgradeCount += 1;
                levelsGained += 1;
            }

            return levelsGained;
        }

        public static void GrantDirectLevelKeepPercent(CombatantState actor, GameConfig config)
        {
            if (actor == null || config == null)
            {
                return;
            }

            int oldRequired = Math.Max(1, config.CalculateExpRequiredForNextLevel(actor.Level));
            float ratio = Math.Clamp(actor.CurrentExp / (float)oldRequired, 0f, 0.9999f);

            actor.Level += 1;
            actor.PendingUpgradeCount += 1;

            int newRequired = config.CalculateExpRequiredForNextLevel(actor.Level);
            actor.CurrentExp = Math.Clamp((int)MathF.Round(newRequired * ratio), 0, Math.Max(0, newRequired - 1));
        }

        private void SpawnAmount(int totalAmount)
        {
            int remaining = totalAmount;
            int defaultValue = Math.Max(5, _config.DefaultExpOrbValue);
            float margin = 1.5f;
            float minX = -_map.HalfWidth + margin;
            float maxX = _map.HalfWidth - margin;
            float minZ = -_map.HalfHeight + margin;
            float maxZ = _map.HalfHeight - margin;

            while (remaining > 0)
            {
                int value = Math.Min(remaining, defaultValue);
                remaining -= value;

                float x = 0f;
                float z = 0f;
                for (int attempt = 0; attempt < 24; attempt++)
                {
                    float cx = minX + ((maxX - minX) * _rng.NextFloat01());
                    float cz = minZ + ((maxZ - minZ) * _rng.NextFloat01());
                    if (!_map.OverlapsAnyWall(cx, cz, 0.45f))
                    {
                        x = cx;
                        z = cz;
                        break;
                    }
                }

                uint id = _nextOrbId++;
                var orb = new ExpOrbRecord(id, x, z, value);
                _orbs.Add(orb);
                _orbById[id] = orb;
            }
        }
    }
}
