using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Session;

namespace Arena.Gameplay
{
    public enum BotPersonality : byte
    {
        Aggressive = 0,
        Balanced = 1,
        Farmer = 2
    }

    public sealed class BotBrainState
    {
        public float DecisionCooldown;
        public float LastPosX;
        public float LastPosZ;
        public float StuckSeconds;
        public float UnstuckTimer;
        public float UnstuckDirX;
        public float UnstuckDirZ;
        public float CachedMoveX;
        public float CachedMoveZ;
        public float CachedAimX;
        public float CachedAimZ;
        public bool CachedWantsAttack;
        public bool CachedPressK1;
        public BotPersonality Personality;
    }

    public sealed class BotBrain
    {
        private const float UnstuckTriggerSeconds = 0.50f;

        private readonly Dictionary<PlayerId, BotBrainState> _states = new Dictionary<PlayerId, BotBrainState>();
        private readonly DeterministicRng _rng;
        private readonly GameConfig _config;

        public BotBrain(GameRandom random, GameConfig config = null)
        {
            _rng = (random ?? new GameRandom(1L)).GetStream(RandomStream.Bots);
            _config = config ?? GameConfig.CreateDefault();
        }

        public void Clear()
        {
            _states.Clear();
        }

        public void TickAll(
            IReadOnlyList<PlayerSlot> slots,
            CombatSystem combat,
            RoomState roomState,
            float dt)
        {
            if (slots == null || combat == null || (roomState != RoomState.Playing && roomState != RoomState.FinalDuel))
            {
                return;
            }

            for (int i = 0; i < slots.Count; i++)
            {
                PlayerSlot slot = slots[i];
                bool controlledByBot = slot.IsBot || slot.ConnectionState == ConnectionState.ReconnectingBot;
                if (!controlledByBot)
                {
                    continue;
                }

                if (!combat.TryGetCombatant(slot.PlayerId, out CombatantState actor) || actor.LifeState == LifeState.Eliminated)
                {
                    continue;
                }

                BotBrainState brain = GetOrCreateState(slot.PlayerId, slot.SlotIndex);
                brain.DecisionCooldown -= dt;

                if (brain.UnstuckTimer > 0f)
                {
                    brain.UnstuckTimer -= dt;
                }
                else
                {
                    float moveDistSq = ((actor.PosX - brain.LastPosX) * (actor.PosX - brain.LastPosX)) +
                                       ((actor.PosZ - brain.LastPosZ) * (actor.PosZ - brain.LastPosZ));
                    bool tryingToMove = ((brain.CachedMoveX * brain.CachedMoveX) + (brain.CachedMoveZ * brain.CachedMoveZ)) > 0.1f;
                    if (tryingToMove && moveDistSq < 0.0025f)
                    {
                        brain.StuckSeconds += dt;
                        if (brain.StuckSeconds >= UnstuckTriggerSeconds)
                        {
                            brain.StuckSeconds = 0f;
                            brain.UnstuckTimer = 0.6f;
                            float angle = _rng.NextFloat01() * MathF.PI * 2f;
                            brain.UnstuckDirX = MathF.Cos(angle);
                            brain.UnstuckDirZ = MathF.Sin(angle);
                        }
                    }
                    else
                    {
                        brain.StuckSeconds = 0f;
                    }
                }

                brain.LastPosX = actor.PosX;
                brain.LastPosZ = actor.PosZ;

                if (brain.DecisionCooldown <= 0f)
                {
                    float minI = Math.Max(0.05f, _config.BotMinDecisionInterval);
                    float maxI = Math.Max(minI, _config.BotMaxDecisionInterval);
                    brain.DecisionCooldown = minI + ((maxI - minI) * _rng.NextFloat01());
                    ComputeDecision(slot, actor, brain, combat, roomState);
                }

                float mx = brain.UnstuckTimer > 0f ? brain.UnstuckDirX : brain.CachedMoveX;
                float mz = brain.UnstuckTimer > 0f ? brain.UnstuckDirZ : brain.CachedMoveZ;

                combat.ApplyCommand(
                    slot.PlayerId,
                    mx,
                    mz,
                    brain.CachedAimX,
                    brain.CachedAimZ,
                    aimTap: false,
                    roomState,
                    pressK1: brain.CachedPressK1
                );
                brain.CachedPressK1 = false;
            }
        }

        private BotBrainState GetOrCreateState(PlayerId id, int slotIndex)
        {
            if (!_states.TryGetValue(id, out BotBrainState s))
            {
                s = new BotBrainState
                {
                    Personality = (BotPersonality)(Math.Abs(slotIndex) % 3),
                    DecisionCooldown = 0.02f * (Math.Abs(slotIndex) % 5)
                };
                _states[id] = s;
            }

            return s;
        }

        private void ComputeDecision(PlayerSlot slot, CombatantState actor, BotBrainState brain, CombatSystem combat, RoomState roomState)
        {
            brain.CachedMoveX = 0f;
            brain.CachedMoveZ = 0f;
            brain.CachedAimX = 0f;
            brain.CachedAimZ = 0f;
            brain.CachedWantsAttack = false;
            brain.CachedPressK1 = false;

            // Ghost priority: pick hearts or stand on altar.
            if (actor.LifeState == LifeState.Ghost)
            {
                if (!actor.UsedAltarRevive && TryGetNearestAltar(actor, combat.Revival, out float ax, out float az))
                {
                    SetDirectionTo(actor.PosX, actor.PosZ, ax, az, out brain.CachedMoveX, out brain.CachedMoveZ);
                    return;
                }

                if (!actor.UsedHeartRevive && TryGetNearestHeart(actor, combat.Revival, out float hx, out float hz))
                {
                    SetDirectionTo(actor.PosX, actor.PosZ, hx, hz, out brain.CachedMoveX, out brain.CachedMoveZ);
                    return;
                }

                return;
            }

            // Spend pending card upgrade automatically using real CardDrawEngine.
            if (actor.PendingUpgradeCount > 0 && combat.Cards.TryCreateOffer(actor, out CardOffer offer, out _))
            {
                int pick = _rng.NextInt(0, offer.Items.Count);
                combat.Cards.TrySelectCard(actor, offer.OfferId, pick, out _);
            }

            CombatantState enemy = FindNearestEnemy(actor, combat);
            if (enemy == null && combat.Boss.IsAlive)
            {
                enemy = combat.Boss.State;
            }

            float hpRatio = actor.CurrentHp / Math.Max(1f, actor.MaxHp);
            if (hpRatio < 0.30f && actor.K1CooldownRemaining <= 0f)
            {
                brain.CachedPressK1 = true;
            }

            if (enemy != null)
            {
                float dx = enemy.PosX - actor.PosX;
                float dz = enemy.PosZ - actor.PosZ;
                float dist = MathF.Sqrt(Math.Max(0.0001f, (dx * dx) + (dz * dz)));
                float range = actor.Stats.Get(StatId.AttackRange);

                if (dist <= range + 2.5f || roomState == RoomState.FinalDuel)
                {
                    float baseAimX = dx / dist;
                    float baseAimZ = dz / dist;
                    float spreadRad = ((_rng.NextFloat01() * 2f) - 1f) * (_config.BotAimSpreadDeg * (MathF.PI / 180f));
                    float cosS = MathF.Cos(spreadRad);
                    float sinS = MathF.Sin(spreadRad);
                    bool shouldFire = _rng.NextFloat01() <= _config.BotAttackChance;
                    if (shouldFire)
                    {
                        brain.CachedAimX = (baseAimX * cosS) - (baseAimZ * sinS);
                        brain.CachedAimZ = (baseAimX * sinS) + (baseAimZ * cosS);
                    }
                    else
                    {
                        brain.CachedAimX = 0f;
                        brain.CachedAimZ = 0f;
                    }

                    brain.CachedWantsAttack = shouldFire && dist <= range + 1.0f;

                    if (shouldFire && actor.K2Chain.Entries.Count > 0 && actor.K2Chain.CooldownRemaining <= 0f && dist <= Math.Max(range, 8f))
                    {
                        uint nextK2Seq = slot.LastProcessedK2Seq + 1u;
                        combat.TriggerK2(slot, actor.PlayerId, nextK2Seq, brain.CachedAimX, brain.CachedAimZ, roomState);
                    }

                    if (dist > range * 0.72f)
                    {
                        brain.CachedMoveX = dx / dist;
                        brain.CachedMoveZ = dz / dist;
                    }
                    else if (hpRatio < 0.35f)
                    {
                        brain.CachedMoveX = -(dx / dist);
                        brain.CachedMoveZ = -(dz / dist);
                    }
                    else
                    {
                        // Strafe slightly to feel lively.
                        float side = ((slot.SlotIndex & 1) == 0) ? 1f : -1f;
                        brain.CachedMoveX = -(dz / dist) * side * 0.6f;
                        brain.CachedMoveZ = (dx / dist) * side * 0.6f;
                    }

                    return;
                }
            }

            // Otherwise farm nearest EXP orb if available.
            if (TryGetNearestExpOrb(actor, combat.ExpOrbs, out float ox, out float oz))
            {
                SetDirectionTo(actor.PosX, actor.PosZ, ox, oz, out brain.CachedMoveX, out brain.CachedMoveZ);
                return;
            }

            if (enemy != null)
            {
                SetDirectionTo(actor.PosX, actor.PosZ, enemy.PosX, enemy.PosZ, out brain.CachedMoveX, out brain.CachedMoveZ);
            }
        }

        private static CombatantState FindNearestEnemy(CombatantState actor, CombatSystem combat)
        {
            CombatantState best = null;
            float bestDistSq = float.MaxValue;
            IReadOnlyList<PlayerId> keys = combat.CombatantKeys;
            for (int i = 0; i < keys.Count; i++)
            {
                if (!combat.TryGetCombatant(keys[i], out CombatantState c)) continue;
                if (c.PlayerId == actor.PlayerId || c.IsBoss || !c.IsAlive || c.Status.IsStealthed) continue;

                float dx = c.PosX - actor.PosX;
                float dz = c.PosZ - actor.PosZ;
                float distSq = (dx * dx) + (dz * dz);
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    best = c;
                }
            }

            return best;
        }

        private static bool TryGetNearestAltar(CombatantState actor, RevivalSystem revival, out float x, out float z)
        {
            x = z = 0f;
            float bestDistSq = float.MaxValue;
            bool found = false;
            for (int i = 0; i < revival.Altars.Count; i++)
            {
                AltarRecord a = revival.Altars[i];
                if (!a.IsActive) continue;
                float dSq = ((a.PosX - actor.PosX) * (a.PosX - actor.PosX)) + ((a.PosZ - actor.PosZ) * (a.PosZ - actor.PosZ));
                if (dSq < bestDistSq) { bestDistSq = dSq; x = a.PosX; z = a.PosZ; found = true; }
            }

            return found;
        }

        private static bool TryGetNearestHeart(CombatantState actor, RevivalSystem revival, out float x, out float z)
        {
            x = z = 0f;
            float bestDistSq = float.MaxValue;
            bool found = false;
            for (int i = 0; i < revival.Hearts.Count; i++)
            {
                HeartPickupRecord h = revival.Hearts[i];
                if (h.IsCollected || h.OwnerPlayerId != actor.PlayerId) continue;
                float dSq = ((h.PosX - actor.PosX) * (h.PosX - actor.PosX)) + ((h.PosZ - actor.PosZ) * (h.PosZ - actor.PosZ));
                if (dSq < bestDistSq) { bestDistSq = dSq; x = h.PosX; z = h.PosZ; found = true; }
            }

            return found;
        }

        private static bool TryGetNearestExpOrb(CombatantState actor, ExpOrbTable table, out float x, out float z)
        {
            x = z = 0f;
            float bestDistSq = float.MaxValue;
            bool found = false;
            IReadOnlyList<ExpOrbRecord> orbs = table.AllOrbs;
            for (int i = 0; i < orbs.Count; i++)
            {
                ExpOrbRecord o = orbs[i];
                if (o.IsCollected) continue;
                float dSq = ((o.PosX - actor.PosX) * (o.PosX - actor.PosX)) + ((o.PosZ - actor.PosZ) * (o.PosZ - actor.PosZ));
                if (dSq < bestDistSq) { bestDistSq = dSq; x = o.PosX; z = o.PosZ; found = true; }
            }

            return found;
        }

        private static void SetDirectionTo(float fromX, float fromZ, float toX, float toZ, out float dirX, out float dirZ)
        {
            float dx = toX - fromX;
            float dz = toZ - fromZ;
            float mag = MathF.Sqrt((dx * dx) + (dz * dz));
            if (mag < 0.001f) { dirX = 0f; dirZ = 0f; return; }
            dirX = dx / mag;
            dirZ = dz / mag;
        }
    }
}
