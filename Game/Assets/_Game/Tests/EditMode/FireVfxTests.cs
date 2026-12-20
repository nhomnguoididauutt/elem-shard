using Arena.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace Arena.Tests.EditMode
{
    public sealed class FireVfxTests
    {
        [Test]
        public void FireVfxQualityProfile_LowMediumHigh_RespectsLayerBudgetsAndZeroDynamicLights()
        {
            FireVfxQualityProfile low = FireVfxQualityProfile.Resolve(0);
            FireVfxQualityProfile med = FireVfxQualityProfile.Resolve(1);
            FireVfxQualityProfile high = FireVfxQualityProfile.Resolve(2);

            Assert.IsFalse(low.UseDynamicLights);
            Assert.IsFalse(med.UseDynamicLights);
            Assert.IsFalse(high.UseDynamicLights);

            Assert.Less(low.TrailFlameTongues, med.TrailFlameTongues);
            Assert.Less(med.TrailFlameTongues, high.TrailFlameTongues);
            Assert.AreEqual(0, low.TrailEmberCount);
            Assert.AreEqual(0, med.TrailEmberCount);
            Assert.Greater(high.TrailEmberCount, 0);
            Assert.LessOrEqual(high.MaxActiveTotalEmbers, 24, "High tier embers must be hard-capped.");
        }

        [Test]
        public void FireVfxMotion_DesynchronizedPhases_ContinuousRisingCycle_AndHotCoreFasterThanOuter()
        {
            Assert.Greater(FireVfxMotion.CoreSpeedHz, FireVfxMotion.OuterSpeedHz, "Hotter core must move faster than cooler outer flame.");
            Assert.Greater(FireVfxMotion.OuterSpeedHz, FireVfxMotion.EmberSpeedHz);

            float p0 = FireVfxMotion.ComputePhaseOffset(1u, 0);
            float p1 = FireVfxMotion.ComputePhaseOffset(1u, 1);
            float p2 = FireVfxMotion.ComputePhaseOffset(2u, 0);
            Assert.AreNotEqual(p0, p1);
            Assert.AreNotEqual(p0, p2);

            FireVfxMotion.EvaluateRisingCycle(0.10f, 0f, 1.0f, out float h1, out float w1);
            FireVfxMotion.EvaluateRisingCycle(0.50f, 0f, 1.0f, out float h2, out float w2);
            Assert.Greater(h2, h1, "Flame must rise continuously over time.");
            Assert.Greater(w2, w1, "Flame width peaks smoothly mid-cycle.");
        }

        [Test]
        public void FireVfxPool_FireTrailExplosionAnd70Fireballs_ExactRadiusDuration_ZeroLights_AndCappedReuse()
        {
            var root = new GameObject("FireVfxTestRoot");
            try
            {
                var pool = new FireVfxPool(root.transform, null, null);
                pool.SpawnFireTrail(new Vector3(4f, 0f, -2f), radius: 2.5f, duration: 3.0f, qualityLevel: 2, seedId: 1u);
                Assert.AreEqual(1, pool.ActiveTrailCount);
                Assert.AreEqual(0, root.GetComponentsInChildren<Light>(true).Length, "Fire VFX must never create dynamic lights.");
                Assert.AreEqual(0, root.GetComponentsInChildren<Collider>(true).Length, "Fire VFX must have zero colliders.");
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode);
                }
                foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    Assert.IsNotNull(mf.sharedMesh);
                    Assert.AreEqual(6, mf.sharedMesh.triangles.Length, "FireVfxPool parts must use lightweight 2-triangle Quads (no heavy spheres/capsules).");
                }
                Shader fireFlightShader = Resources.Load<Shader>("FireFlight");
                Assert.IsNotNull(fireFlightShader, "Resources/FireFlight.shader must load.");
                Assert.IsTrue(fireFlightShader.isSupported, "FireFlight.shader must compile cleanly.");

                Transform rim = root.transform.Find("PooledFireTrail/FireRim");
                Assert.IsNotNull(rim);
                Assert.AreEqual(5.0f, rim.localScale.x, 0.01f, "FireTrail rim diameter must match exact Host radius * 2.");

                // Still active at 2.9s, returned to pool at 3.05s.
                pool.Step(2.90f);
                Assert.AreEqual(1, pool.ActiveTrailCount);
                pool.Step(0.15f);
                Assert.AreEqual(0, pool.ActiveTrailCount);
                Assert.AreEqual(1, pool.PooledTrailCount);

                // Re-spawning reuses pooled instance instead of creating a second root.
                pool.SpawnFireTrail(Vector3.zero, radius: 2.0f, duration: 2.0f, qualityLevel: 0, seedId: 2u);
                Assert.AreEqual(1, pool.ActiveTrailCount);
                Assert.AreEqual(0, pool.PooledTrailCount);

                // Stress 20 FireTrails + 70 Fireballs at High quality: never hide active damage zones, degrade detail & cap embers.
                for (uint i = 0; i < 20; i++)
                {
                    pool.SpawnFireTrail(new Vector3(i, 0f, 0f), 2.5f, 3.0f, qualityLevel: 2, seedId: 10u + i);
                }
                Assert.AreEqual(21, pool.ActiveTrailCount, "Over-cap FireTrails must degrade detail rather than hiding active damage zones.");
                Assert.LessOrEqual(pool.ActiveEmberCount, 24);

                pool.ClearAll();
                Assert.AreEqual(0, pool.ActiveEmberCount);
                pool.SpawnFireExplosion(Vector3.zero, 2.2f, qualityLevel: 2, seedId: 5u);
                Assert.AreEqual(1, pool.ActiveExplosionCount);
                Assert.Greater(pool.ActiveEmberCount, 0, "High explosion must account for its embers in shared budget.");
                pool.Step(0.40f);
                Assert.AreEqual(0, pool.ActiveExplosionCount);
                Assert.AreEqual(0, pool.ActiveEmberCount, "Explosion return must release its ember budget.");

                var projGo = new GameObject("TestFireball");
                projGo.transform.SetParent(root.transform, false);
                var head = new GameObject("ProjHead");
                head.transform.SetParent(projGo.transform, false);
                var tail = new GameObject("ProjTail");
                tail.transform.SetParent(projGo.transform, false);

                for (uint i = 1; i <= 70; i++)
                {
                    FireVfxPool.ApplyFireballVisual(projGo, i, 0.5f, 0.38f, qualityLevel: 2, null);
                    Assert.Less(tail.transform.localPosition.z, 0f, "Fireball tail must trail opposite flight direction (-Z).");
                }

                pool.Dispose();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DirectionalProjectileRig_ReusedAfterFireball_RestoresExactOriginalHeadAndTailTransforms()
        {
            var root = new GameObject("RigReuseTestRoot");
            Material sharedFallback = new Material(Shader.Find("Sprites/Default"));
            try
            {
                GameObject rig = LowPolyVisualFactory.CreateDirectionalProjectileRig("DirProj", root.transform, sharedFallback, null);
                Transform head = rig.transform.Find("ProjHead");
                Transform tail = rig.transform.Find("ProjTail");
                Assert.IsNotNull(head);
                Assert.IsNotNull(tail);

                Assert.AreEqual(LowPolyVisualFactory.DirectionalProjectileHeadPosition, head.localPosition);
                Assert.AreEqual(LowPolyVisualFactory.DirectionalProjectileHeadScale, head.localScale);
                Assert.AreEqual(LowPolyVisualFactory.DirectionalProjectileTailPosition, tail.localPosition);
                Assert.AreEqual(LowPolyVisualFactory.DirectionalProjectileTailScale, tail.localScale);

                // Mutate via Fireball visual, then restore for normal projectile reuse.
                FireVfxPool.ApplyFireballVisual(rig, 7u, 0.42f, 0.38f, qualityLevel: 2, null);
                Assert.AreNotEqual(LowPolyVisualFactory.DirectionalProjectileTailScale, tail.localScale);

                LowPolyVisualFactory.ResetDirectionalProjectileRig(head, tail);
                Assert.AreEqual(LowPolyVisualFactory.DirectionalProjectileHeadPosition, head.localPosition);
                Assert.AreEqual(LowPolyVisualFactory.DirectionalProjectileHeadScale, head.localScale);
                Assert.AreEqual(LowPolyVisualFactory.DirectionalProjectileTailPosition, tail.localPosition);
                Assert.AreEqual(LowPolyVisualFactory.DirectionalProjectileTailScale, tail.localScale);

                // Dispose must not destroy caller-owned shared fallback material.
                var pool = new FireVfxPool(root.transform, sharedFallback, null);
                pool.Dispose();
                Assert.IsTrue(sharedFallback != null, "FireVfxPool.Dispose must never destroy shared fallback material.");
            }
            finally
            {
                if (sharedFallback != null) UnityEngine.Object.DestroyImmediate(sharedFallback);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
