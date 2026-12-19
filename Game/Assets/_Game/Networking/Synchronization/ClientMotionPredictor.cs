using System;
using Arena.Core;
using Arena.Gameplay;

namespace Arena.Networking
{
    public sealed class ClientMotionPredictor
    {
        private const float SnapErrorThreshold = 2.5f;
        private const float BlendStrength = 10.0f;

        private readonly ArenaMap _map;
        private readonly GameConfig _config;
        private bool _initialized;

        public float PosX { get; private set; }
        public float PosZ { get; private set; }

        public ClientMotionPredictor(ArenaMap map, GameConfig config)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public void Reset(float x, float z)
        {
            PosX = x;
            PosZ = z;
            _initialized = true;
        }

        public void PredictStep(float moveX, float moveZ, float speed, float dt, bool ignoreWalls)
        {
            if (!_initialized || dt <= 0f)
            {
                return;
            }

            (float nx, float nz) = ArenaMap.NormalizeMoveVector(moveX, moveZ);
            if (MathF.Abs(nx) < 0.0001f && MathF.Abs(nz) < 0.0001f)
            {
                return;
            }

            (float nextX, float nextZ) = _map.MoveWithSweptCollision(
                PosX,
                PosZ,
                nx * speed * dt,
                nz * speed * dt,
                _config.DefaultCharacterRadius,
                ignoreWalls
            );
            PosX = nextX;
            PosZ = nextZ;
        }

        public void Reconcile(float serverX, float serverZ, float dt)
        {
            if (!_initialized)
            {
                Reset(serverX, serverZ);
                return;
            }

            float dx = serverX - PosX;
            float dz = serverZ - PosZ;
            float distSq = (dx * dx) + (dz * dz);
            if (distSq >= SnapErrorThreshold * SnapErrorThreshold)
            {
                PosX = serverX;
                PosZ = serverZ;
                return;
            }

            float factor = Math.Clamp(BlendStrength * Math.Max(0.016f, dt), 0f, 1f);
            PosX += dx * factor;
            PosZ += dz * factor;
        }
    }

    public sealed class RemotePoseInterpolator
    {
        private const float SnapJumpDistance = 3.5f;
        private const float InterpSpeed = 16.0f;

        private bool _initialized;

        public float PosX { get; private set; }
        public float PosZ { get; private set; }
        public float TargetX { get; private set; }
        public float TargetZ { get; private set; }

        public void SetTarget(float x, float z, bool snapImmediately = false)
        {
            TargetX = x;
            TargetZ = z;
            if (!_initialized || snapImmediately)
            {
                PosX = x;
                PosZ = z;
                _initialized = true;
                return;
            }

            float dx = x - PosX;
            float dz = z - PosZ;
            if ((dx * dx) + (dz * dz) > SnapJumpDistance * SnapJumpDistance)
            {
                PosX = x;
                PosZ = z;
            }
        }

        public void Step(float dt)
        {
            if (!_initialized || dt <= 0f)
            {
                return;
            }

            float t = Math.Clamp(InterpSpeed * dt, 0f, 1f);
            PosX += (TargetX - PosX) * t;
            PosZ += (TargetZ - PosZ) * t;
        }
    }
}
