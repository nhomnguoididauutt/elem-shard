using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Arena.Core;

namespace Arena.Gameplay
{
    public readonly struct ArenaWallRect
    {
        public float CenterX { get; }
        public float CenterZ { get; }
        public float HalfWidth { get; }
        public float HalfDepth { get; }
        public float Height { get; }

        public float MinX => CenterX - HalfWidth;
        public float MaxX => CenterX + HalfWidth;
        public float MinZ => CenterZ - HalfDepth;
        public float MaxZ => CenterZ + HalfDepth;

        public ArenaWallRect(float centerX, float centerZ, float width, float depth, float height = 1.6f)
        {
            CenterX = centerX;
            CenterZ = centerZ;
            HalfWidth = width * 0.5f;
            HalfDepth = depth * 0.5f;
            Height = height;
        }

        public bool OverlapsCircle(float cx, float cz, float radius)
        {
            float closestX = Math.Clamp(cx, MinX, MaxX);
            float closestZ = Math.Clamp(cz, MinZ, MaxZ);
            float dx = cx - closestX;
            float dz = cz - closestZ;
            return (dx * dx) + (dz * dz) < radius * radius;
        }

        public bool ResolveCircle(ref float cx, ref float cz, float radius)
        {
            float closestX = Math.Clamp(cx, MinX, MaxX);
            float closestZ = Math.Clamp(cz, MinZ, MaxZ);
            float dx = cx - closestX;
            float dz = cz - closestZ;
            float distSq = (dx * dx) + (dz * dz);
            float rSq = radius * radius;

            if (distSq >= rSq)
            {
                return false;
            }

            if (distSq > 0.000001f)
            {
                float dist = MathF.Sqrt(distSq);
                float push = radius - dist;
                cx += (dx / dist) * push;
                cz += (dz / dist) * push;
                return true;
            }

            // Circle center is inside the rectangle; push out along the shallowest axis.
            float penLeft = cx - MinX;
            float penRight = MaxX - cx;
            float penBottom = cz - MinZ;
            float penTop = MaxZ - cz;
            float minPen = Math.Min(Math.Min(penLeft, penRight), Math.Min(penBottom, penTop));

            if (minPen == penLeft) cx = MinX - radius;
            else if (minPen == penRight) cx = MaxX + radius;
            else if (minPen == penBottom) cz = MinZ - radius;
            else cz = MaxZ + radius;

            return true;
        }

        public bool IntersectsSegment(float x0, float z0, float x1, float z1, out float hitX, out float hitZ, out float hitT)
        {
            hitX = x1;
            hitZ = z1;
            hitT = 1f;

            float dx = x1 - x0;
            float dz = z1 - z0;
            float tMin = 0f;
            float tMax = 1f;

            if (MathF.Abs(dx) < 0.000001f)
            {
                if (x0 < MinX || x0 > MaxX) return false;
            }
            else
            {
                float invD = 1f / dx;
                float t1 = (MinX - x0) * invD;
                float t2 = (MaxX - x0) * invD;
                if (t1 > t2) (t1, t2) = (t2, t1);
                tMin = Math.Max(tMin, t1);
                tMax = Math.Min(tMax, t2);
                if (tMin > tMax) return false;
            }

            if (MathF.Abs(dz) < 0.000001f)
            {
                if (z0 < MinZ || z0 > MaxZ) return false;
            }
            else
            {
                float invD = 1f / dz;
                float t1 = (MinZ - z0) * invD;
                float t2 = (MaxZ - z0) * invD;
                if (t1 > t2) (t1, t2) = (t2, t1);
                tMin = Math.Max(tMin, t1);
                tMax = Math.Min(tMax, t2);
                if (tMin > tMax) return false;
            }

            hitT = tMin;
            hitX = x0 + (dx * tMin);
            hitZ = z0 + (dz * tMin);
            return true;
        }
    }

    public sealed class ArenaMap
    {
        private const float MaxSubStepDistance = 0.25f;
        private readonly ReadOnlyCollection<ArenaWallRect> _walls;
        private readonly float _spawnRingRatio;

        public float Width { get; }
        public float Height { get; }
        public float HalfWidth { get; }
        public float HalfHeight { get; }
        public IReadOnlyList<ArenaWallRect> Walls => _walls;

        public ArenaMap(float width, float height, IReadOnlyList<ArenaWallRect> walls, float spawnRingRatio = GameConfigDefaults.SpawnRingRatio)
        {
            if (width <= 0f || height <= 0f)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, "Arena dimensions must be positive.");
            }

            Width = width;
            Height = height;
            HalfWidth = width * 0.5f;
            HalfHeight = height * 0.5f;
            _spawnRingRatio = Math.Clamp(spawnRingRatio, 0.2f, 0.9f);
            _walls = new ReadOnlyCollection<ArenaWallRect>(walls != null ? new List<ArenaWallRect>(walls) : new List<ArenaWallRect>());
        }

        public static ArenaMap CreateDefault(GameConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            float sx = config.ArenaWidth / 80f;
            float sz = config.ArenaHeight / 80f;

            // UX-010 experimental layout: 20 thinner & longer cover walls keeping >= 6m lanes clear for EXP and Bots.
            var walls = new List<ArenaWallRect>
            {
                // Inner diamond thin long covers (leave center open for Boss & clear lanes)
                new ArenaWallRect(-10f * sx, 0f, 1.4f * sx, 5.0f * sz),
                new ArenaWallRect(10f * sx, 0f, 1.4f * sx, 5.0f * sz),
                new ArenaWallRect(0f, 10f * sz, 5.0f * sx, 1.4f * sz),
                new ArenaWallRect(0f, -10f * sz, 5.0f * sx, 1.4f * sz),

                // Mid-ring diagonal thin covers
                new ArenaWallRect(-15f * sx, 13f * sz, 4.8f * sx, 1.4f * sz),
                new ArenaWallRect(15f * sx, 13f * sz, 4.8f * sx, 1.4f * sz),
                new ArenaWallRect(-15f * sx, -13f * sz, 4.8f * sx, 1.4f * sz),
                new ArenaWallRect(15f * sx, -13f * sz, 4.8f * sx, 1.4f * sz),

                // Outer lane thin covers
                new ArenaWallRect(-24f * sx, 8f * sz, 1.4f * sx, 4.6f * sz),
                new ArenaWallRect(-24f * sx, -8f * sz, 1.4f * sx, 4.6f * sz),
                new ArenaWallRect(24f * sx, 8f * sz, 1.4f * sx, 4.6f * sz),
                new ArenaWallRect(24f * sx, -8f * sz, 1.4f * sx, 4.6f * sz),

                new ArenaWallRect(-8f * sx, 23f * sz, 4.8f * sx, 1.4f * sz),
                new ArenaWallRect(8f * sx, 23f * sz, 4.8f * sx, 1.4f * sz),
                new ArenaWallRect(-8f * sx, -23f * sz, 4.8f * sx, 1.4f * sz),
                new ArenaWallRect(8f * sx, -23f * sz, 4.8f * sx, 1.4f * sz),

                // Perimeter flank covers (E/W/N/S)
                new ArenaWallRect(-31f * sx, 0f, 1.4f * sx, 4.6f * sz),
                new ArenaWallRect(31f * sx, 0f, 1.4f * sx, 4.6f * sz),
                new ArenaWallRect(0f, 31f * sz, 4.6f * sx, 1.4f * sz),
                new ArenaWallRect(0f, -31f * sz, 4.6f * sx, 1.4f * sz)
            };

            return new ArenaMap(config.ArenaWidth, config.ArenaHeight, walls, config.SpawnRingRatio);
        }

        public static (float x, float z) NormalizeMoveVector(float moveX, float moveZ)
        {
            if (float.IsNaN(moveX) || float.IsInfinity(moveX)) moveX = 0f;
            if (float.IsNaN(moveZ) || float.IsInfinity(moveZ)) moveZ = 0f;

            float magSq = (moveX * moveX) + (moveZ * moveZ);
            if (magSq > 1f)
            {
                float invMag = 1f / MathF.Sqrt(magSq);
                return (moveX * invMag, moveZ * invMag);
            }

            return (moveX, moveZ);
        }

        public (float x, float z) GetSpawnPoint(int slotIndex, int totalSlots)
        {
            int count = Math.Max(1, totalSlots);
            float angle = (slotIndex * (MathF.PI * 2f / count)) + 0.35f;
            // UX-006: distribute humans and bots around outer spawn ring instead of clustering in center.
            float radius = Math.Min(HalfWidth, HalfHeight) * _spawnRingRatio;
            float px = MathF.Cos(angle) * radius;
            float pz = MathF.Sin(angle) * radius;
            (px, pz) = ResolvePosition(px, pz, 0.95f, ignoreWalls: false);
            return (px, pz);
        }

        public bool OverlapsAnyWall(float x, float z, float radius)
        {
            for (int i = 0; i < _walls.Count; i++)
            {
                if (_walls[i].OverlapsCircle(x, z, radius))
                {
                    return true;
                }
            }

            return false;
        }

        public (float x, float z) ClampToBounds(float x, float z, float radius)
        {
            float maxX = Math.Max(0f, HalfWidth - radius);
            float maxZ = Math.Max(0f, HalfHeight - radius);
            return (Math.Clamp(x, -maxX, maxX), Math.Clamp(z, -maxZ, maxZ));
        }

        public (float x, float z) MoveWithSweptCollision(
            float startX,
            float startZ,
            float deltaX,
            float deltaZ,
            float radius,
            bool ignoreWalls)
        {
            if (ignoreWalls)
            {
                return ClampToBounds(startX + deltaX, startZ + deltaZ, radius);
            }

            float dist = MathF.Sqrt((deltaX * deltaX) + (deltaZ * deltaZ));
            int steps = Math.Max(1, (int)MathF.Ceiling(dist / MaxSubStepDistance));
            float stepX = deltaX / steps;
            float stepZ = deltaZ / steps;
            float x = startX;
            float z = startZ;

            for (int s = 0; s < steps; s++)
            {
                (x, z) = ResolvePosition(x + stepX, z + stepZ, radius, ignoreWalls: false);
            }

            return (x, z);
        }

        public bool SegmentHitsWall(float x0, float z0, float x1, float z1, out float hitX, out float hitZ)
        {
            float bestT = float.MaxValue;
            hitX = x1;
            hitZ = z1;
            bool anyHit = false;

            for (int i = 0; i < _walls.Count; i++)
            {
                if (_walls[i].IntersectsSegment(x0, z0, x1, z1, out float hx, out float hz, out float t) && t < bestT)
                {
                    bestT = t;
                    hitX = hx;
                    hitZ = hz;
                    anyHit = true;
                }
            }

            return anyHit;
        }

        private (float x, float z) ResolvePosition(float x, float z, float radius, bool ignoreWalls)
        {
            if (!ignoreWalls)
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int i = 0; i < _walls.Count; i++)
                    {
                        _walls[i].ResolveCircle(ref x, ref z, radius);
                    }
                }
            }

            return ClampToBounds(x, z, radius);
        }
    }
}
