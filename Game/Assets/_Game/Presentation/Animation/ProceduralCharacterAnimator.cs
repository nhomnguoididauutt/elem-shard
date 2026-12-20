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
        public bool Initialized;
    }

    public readonly struct ProceduralAnimPose
    {
        public Vector3 LocalOffset { get; }
        public Vector3 LocalScale { get; }
        public float PitchTiltDeg { get; }
        public float WeaponSwingDeg { get; }
        public float HitFlashAmount { get; }

        public ProceduralAnimPose(Vector3 localOffset, Vector3 localScale, float pitchTiltDeg, float weaponSwingDeg, float hitFlashAmount)
        {
            LocalOffset = localOffset;
            LocalScale = localScale;
            PitchTiltDeg = pitchTiltDeg;
            WeaponSwingDeg = weaponSwingDeg;
            HitFlashAmount = hitFlashAmount;
        }
    }

    // Lightweight visual-only procedural animation solver (walk bob, attack lunge/swing, hit recoil/flash).
    // Strictly modifies child visual transforms — never alters simulation position or hitboxes.
    public static class ProceduralCharacterAnimator
    {
        public const float AttackDurationSeconds = 0.18f;
        public const float HitDurationSeconds = 0.14f;

        public static void TriggerAttack(ref ProceduralAnimState state)
        {
            state.AttackPulse = 1f;
        }

        public static void TriggerHit(ref ProceduralAnimState state)
        {
            state.HitPulse = 1f;
        }

        public static ProceduralAnimPose Step(ref ProceduralAnimState state, float worldX, float worldZ, float currentHp, float k1Cd, float k2Cd, float dt, string characterId = "NV01")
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
                return new ProceduralAnimPose(Vector3.zero, Vector3.one, 0f, 0f, 0f);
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
                state.AttackPulse = 1f;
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

            state.AttackPulse = Mathf.Max(0f, state.AttackPulse - (dt / AttackDurationSeconds));
            state.HitPulse = Mathf.Max(0f, state.HitPulse - (dt / HitDurationSeconds));

            float bobY = moving ? Mathf.Abs(Mathf.Sin(state.WalkPhase)) * 0.09f : 0f;
            float pitchTilt = moving ? 7f : 0f;
            float lungeZ;
            float weaponSwing;
            if (state.AttackPulse > 0.001f)
            {
                float p = state.AttackPulse;
                if (characterId == "NV01")
                {
                    // Wide unmistakable greatsword cleave sweep (-65 deg to +80 deg).
                    lungeZ = p * 0.22f;
                    weaponSwing = Mathf.Lerp(80f, -65f, p);
                }
                else if (characterId == "NV02")
                {
                    // Crisp bow recoil back then snap forward.
                    lungeZ = -Mathf.Sin(p * Mathf.PI) * 0.14f;
                    weaponSwing = Mathf.Sin(p * Mathf.PI) * 14f;
                }
                else if (characterId == "NV03")
                {
                    // Arcane staff forward thrust & arcane pulse.
                    lungeZ = Mathf.Sin(p * Mathf.PI) * 0.20f;
                    weaponSwing = Mathf.Sin(p * Mathf.PI) * 24f;
                }
                else
                {
                    // NV04 fast twin-dagger snappy slash.
                    lungeZ = p * 0.24f;
                    weaponSwing = Mathf.Sin(p * Mathf.PI * 2f) * 52f;
                }
            }
            else
            {
                lungeZ = 0f;
                weaponSwing = 0f;
            }

            float hitSquash = state.HitPulse * 0.14f;
            Vector3 scale = new Vector3(1f + hitSquash, 1f - (hitSquash * 0.8f), 1f + hitSquash);
            Vector3 offset = new Vector3(0f, bobY, lungeZ);

            return new ProceduralAnimPose(offset, scale, pitchTilt, weaponSwing, state.HitPulse);
        }
    }
}
