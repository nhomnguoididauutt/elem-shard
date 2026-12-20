using UnityEngine;

namespace Arena.Presentation
{
    public struct ProceduralAnimState
    {
        public float WalkPhase;
        public float AttackPulse;
        public float HitPulse;
        public float PrevX;
        public float PrevZ;
        public float PrevHp;
        public float PrevK1Cd;
        public float PrevK2Cd;
        public int AttackComboIndex;
        public bool Initialized;
    }

    public readonly struct ProceduralAnimPose
    {
        public Vector3 LocalOffset { get; }
        public Vector3 LocalScale { get; }
        public float PitchTiltDeg { get; }
        public float BodyTwistDeg { get; }
        public float WeaponSwingDeg { get; }
        public float HitFlashAmount { get; }

        public ProceduralAnimPose(
            Vector3 localOffset,
            Vector3 localScale,
            float pitchTiltDeg,
            float bodyTwistDeg,
            float weaponSwingDeg,
            float hitFlashAmount)
        {
            LocalOffset = localOffset;
            LocalScale = localScale;
            PitchTiltDeg = pitchTiltDeg;
            BodyTwistDeg = bodyTwistDeg;
            WeaponSwingDeg = weaponSwingDeg;
            HitFlashAmount = hitFlashAmount;
        }
    }

    // Visual-only procedural animation solver (guard stance with pre-cocked windup, extreme-easing strike,
    // full-body follow-through twist, and per-character weapon weight). Never alters simulation position or hitboxes.
    public static class ProceduralCharacterAnimator
    {
        public const float HeavyAttackDurationSeconds = 0.24f;
        public const float FastAttackDurationSeconds = 0.14f;
        public const float DefaultAttackDurationSeconds = 0.18f;
        public const float HitDurationSeconds = 0.14f;

        public static void TriggerAttack(ref ProceduralAnimState state)
        {
            state.AttackPulse = 1f;
            state.AttackComboIndex++;
        }

        public static void TriggerHit(ref ProceduralAnimState state)
        {
            state.HitPulse = 1f;
        }

        public static ProceduralAnimPose Step(
            ref ProceduralAnimState state,
            float worldX,
            float worldZ,
            float currentHp,
            float k1Cd,
            float k2Cd,
            float dt,
            string characterId = "NV01")
        {
            if (dt <= 0f) dt = 0.016f;

            if (!state.Initialized)
            {
                state.PrevX = worldX;
                state.PrevZ = worldZ;
                state.PrevHp = currentHp;
                state.PrevK1Cd = k1Cd;
                state.PrevK2Cd = k2Cd;
                state.Initialized = true;
                float initGuard = characterId == "NV01" ? -42f : 0f;
                return new ProceduralAnimPose(Vector3.zero, Vector3.one, 0f, 0f, initGuard, 0f);
            }

            float dx = worldX - state.PrevX;
            float dz = worldZ - state.PrevZ;
            float speed = Mathf.Sqrt((dx * dx) + (dz * dz)) / dt;

            if (currentHp < state.PrevHp - 0.5f)
            {
                state.HitPulse = 1f;
            }

            if (k1Cd > state.PrevK1Cd + 0.1f || k2Cd > state.PrevK2Cd + 0.1f)
            {
                TriggerAttack(ref state);
            }

            state.PrevX = worldX;
            state.PrevZ = worldZ;
            state.PrevHp = currentHp;
            state.PrevK1Cd = k1Cd;
            state.PrevK2Cd = k2Cd;

            bool moving = speed > 0.25f;
            if (moving)
            {
                state.WalkPhase += dt * Mathf.Clamp(speed * 2.4f, 6f, 16f);
                if (state.WalkPhase > Mathf.PI * 2f) state.WalkPhase -= Mathf.PI * 2f;
            }
            else
            {
                state.WalkPhase = 0f;
            }

            float attackDuration = characterId == "NV01"
                ? HeavyAttackDurationSeconds
                : (characterId == "NV04" ? FastAttackDurationSeconds : DefaultAttackDurationSeconds);
            state.AttackPulse = Mathf.Max(0f, state.AttackPulse - (dt / attackDuration));
            state.HitPulse = Mathf.Max(0f, state.HitPulse - (dt / HitDurationSeconds));

            float bobY = moving ? Mathf.Abs(Mathf.Sin(state.WalkPhase)) * 0.09f : 0f;
            float pitchTilt = moving ? 7f : 0f;
            float lungeZ = 0f;
            float bodyTwist = 0f;
            float weaponSwing = characterId == "NV01" ? -42f : 0f;

            if (state.AttackPulse > 0.001f)
            {
                // Elapsed normalized time t in [0..1]: 0 = instant strike start, 1 = recovered back to guard.
                float t = 1f - state.AttackPulse;
                if (characterId == "NV01")
                {
                    // Heavy greatsword: fast snap strike (0..0.28), follow-through hold (0.28..0.55), smooth recovery (0.55..1.0).
                    if (t < 0.28f)
                    {
                        float k = t / 0.28f;
                        float ease = 1f - ((1f - k) * (1f - k));
                        weaponSwing = Mathf.Lerp(-42f, 84f, ease);
                        bodyTwist = Mathf.Lerp(-16f, 24f, ease);
                        lungeZ = ease * 0.22f;
                    }
                    else if (t < 0.55f)
                    {
                        float k = (t - 0.28f) / 0.27f;
                        weaponSwing = Mathf.Lerp(84f, 92f, k);
                        bodyTwist = Mathf.Lerp(24f, 28f, k);
                        lungeZ = Mathf.Lerp(0.22f, 0.14f, k);
                    }
                    else
                    {
                        float k = (t - 0.55f) / 0.45f;
                        float ease = k * k;
                        weaponSwing = Mathf.Lerp(92f, -42f, ease);
                        bodyTwist = Mathf.Lerp(28f, 0f, ease);
                        lungeZ = Mathf.Lerp(0.14f, 0f, ease);
                    }
                }
                else if (characterId == "NV04")
                {
                    // Twin daggers: 1 fast slash per event, alternating right (+1) and left (-1) hands.
                    float dir = (state.AttackComboIndex & 1) == 0 ? 1f : -1f;
                    if (t < 0.35f)
                    {
                        float k = t / 0.35f;
                        float ease = 1f - ((1f - k) * (1f - k));
                        weaponSwing = Mathf.Lerp(-36f * dir, 60f * dir, ease);
                        bodyTwist = Mathf.Lerp(-12f * dir, 20f * dir, ease);
                        lungeZ = ease * 0.20f;
                    }
                    else
                    {
                        float k = (t - 0.35f) / 0.65f;
                        weaponSwing = Mathf.Lerp(60f * dir, 0f, k);
                        bodyTwist = Mathf.Lerp(20f * dir, 0f, k);
                        lungeZ = Mathf.Lerp(0.20f, 0f, k);
                    }
                }
                else if (characterId == "NV02")
                {
                    // Bow: crisp recoil pull-back then snap forward.
                    float p = state.AttackPulse;
                    lungeZ = -Mathf.Sin(p * Mathf.PI) * 0.14f;
                    weaponSwing = Mathf.Sin(p * Mathf.PI) * 12f;
                    bodyTwist = -Mathf.Sin(p * Mathf.PI) * 8f;
                }
                else
                {
                    // NV03 Mage staff: forward thrust & arcane pulse.
                    float p = state.AttackPulse;
                    lungeZ = Mathf.Sin(p * Mathf.PI) * 0.18f;
                    weaponSwing = Mathf.Sin(p * Mathf.PI) * 20f;
                    bodyTwist = Mathf.Sin(p * Mathf.PI) * 10f;
                }
            }

            float hitSquash = state.HitPulse * 0.14f;
            Vector3 scale = new Vector3(1f + hitSquash, 1f - (hitSquash * 0.8f), 1f + hitSquash);
            Vector3 offset = new Vector3(0f, bobY, lungeZ);

            return new ProceduralAnimPose(offset, scale, pitchTilt, bodyTwist, weaponSwing, state.HitPulse);
        }
    }
}
