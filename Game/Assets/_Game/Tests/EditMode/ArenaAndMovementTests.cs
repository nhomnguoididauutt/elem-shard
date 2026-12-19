using System;
using Arena.Core;
using Arena.Gameplay;
using NUnit.Framework;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class ArenaAndMovementTests
    {
        private GameConfig _config;
        private ArenaMap _map;

        [SetUp]
        public void SetUp()
        {
            _config = GameConfig.CreateDefault();
            _map = ArenaMap.CreateDefault(_config);
        }

        [Test]
        public void HappyPath_ArenaDimensionsMatchConfig_AndSpawnPointsAreClearOfWalls()
        {
            Assert.AreEqual(80f, _map.Width, 0.001f);
            Assert.AreEqual(80f, _map.Height, 0.001f);
            Assert.GreaterOrEqual(_map.Walls.Count, 4);

            for (int slot = 0; slot < _config.MaxRoomPlayers; slot++)
            {
                (float sx, float sz) = _map.GetSpawnPoint(slot, _config.MaxRoomPlayers);
                Assert.IsFalse(_map.OverlapsAnyWall(sx, sz, _config.DefaultCharacterRadius), $"Spawn slot {slot} overlaps a wall.");
                Assert.GreaterOrEqual(sx, -_map.HalfWidth + _config.DefaultCharacterRadius);
                Assert.LessOrEqual(sx, _map.HalfWidth - _config.DefaultCharacterRadius);
                Assert.GreaterOrEqual(sz, -_map.HalfHeight + _config.DefaultCharacterRadius);
                Assert.LessOrEqual(sz, _map.HalfHeight - _config.DefaultCharacterRadius);
            }
        }

        [Test]
        public void Boundary_DiagonalMovementIntoWall_NormalizesSpeedAndNeverPenetrates()
        {
            ArenaWallRect wall = _map.Walls[0];
            float r = _config.DefaultCharacterRadius;
            float startX = wall.CenterX - wall.HalfWidth - r - 0.05f;
            float startZ = wall.CenterZ;

            (float nx, float nz) = ArenaMap.NormalizeMoveVector(1f, 1f);
            float mag = MathF.Sqrt((nx * nx) + (nz * nz));
            Assert.AreEqual(1.0f, mag, 0.0001f);

            float x = startX;
            float z = startZ;
            // Slide for 8 ticks (~1.41m in Z, remaining alongside the compact 2.0m half-depth wall face).
            for (int i = 0; i < 8; i++)
            {
                (x, z) = _map.MoveWithSweptCollision(x, z, nx * 5f * 0.05f, nz * 5f * 0.05f, r, ignoreWalls: false);
            }

            Assert.IsFalse(_map.OverlapsAnyWall(x, z, r - 0.001f), "Living character penetrated a wall.");
            Assert.LessOrEqual(x, wall.CenterX - wall.HalfWidth - r + 0.002f);
            Assert.Greater(z, startZ + 0.8f, "Character should slide cleanly along the wall face.");
        }

        [Test]
        public void Boundary_HighSpeedMovement_SweptCollisionPreventsWallTunneling()
        {
            ArenaWallRect wall = _map.Walls[0];
            float r = _config.DefaultCharacterRadius;
            float startX = wall.CenterX - wall.HalfWidth - r - 0.5f;
            float startZ = wall.CenterZ;
            float hugeStepX = (wall.HalfWidth * 2f) + 8.0f;

            (float finalX, float finalZ) = _map.MoveWithSweptCollision(startX, startZ, hugeStepX, 0f, r, ignoreWalls: false);

            Assert.Less(finalX, wall.CenterX, "Swept collision failed and tunneled past wall center.");
            Assert.IsFalse(_map.OverlapsAnyWall(finalX, finalZ, r - 0.001f));
        }

        [Test]
        public void Boundary_GhostPassesThroughWalls_ButStaysInsideArenaBounds()
        {
            ArenaWallRect wall = _map.Walls[0];
            float r = _config.DefaultCharacterRadius;
            float startX = wall.CenterX - wall.HalfWidth - 1.0f;
            float startZ = wall.CenterZ;
            float stepAcross = (wall.HalfWidth * 2f) + 4.0f;

            (float afterWallX, _) = _map.MoveWithSweptCollision(startX, startZ, stepAcross, 0f, r, ignoreWalls: true);
            Assert.Greater(afterWallX, wall.CenterX + wall.HalfWidth, "Ghost must pass through interior walls.");

            (float clampedX, float clampedZ) = _map.MoveWithSweptCollision(_map.HalfWidth - 1f, _map.HalfHeight - 1f, 50f, 50f, r, ignoreWalls: true);
            Assert.AreEqual(_map.HalfWidth - r, clampedX, 0.001f);
            Assert.AreEqual(_map.HalfHeight - r, clampedZ, 0.001f);
        }

        [Test]
        public void HappyPath_LineSegmentHitWall_DetectsNormalProjectileBlocking()
        {
            ArenaWallRect wall = _map.Walls[0];
            float leftX = wall.CenterX - wall.HalfWidth - 2.0f;
            float rightX = wall.CenterX + wall.HalfWidth + 2.0f;

            bool hit = _map.SegmentHitsWall(leftX, wall.CenterZ, rightX, wall.CenterZ, out float hitX, out _);
            Assert.IsTrue(hit);
            Assert.LessOrEqual(hitX, wall.CenterX - wall.HalfWidth + 0.05f);
            Assert.GreaterOrEqual(hitX, leftX);
        }
    }
}
