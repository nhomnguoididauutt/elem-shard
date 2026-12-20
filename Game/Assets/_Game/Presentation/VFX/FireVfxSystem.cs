using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Arena.Presentation
{
    public readonly struct FireVfxQualityProfile
    {
        public int QualityLevel { get; }
        public int MaxActiveFireTrails { get; }
        public int TrailFlameTongues { get; }
        public int TrailEmberCount { get; }
        public int FireballTailLayers { get; }
        public int FireballEmberCount { get; }
        public int ExplosionLayers { get; }
        public int MaxActiveTotalEmbers { get; }
        public bool UseDynamicLights => false;

        private FireVfxQualityProfile(
            int qualityLevel,
            int maxActiveFireTrails,
            int trailFlameTongues,
            int trailEmberCount,
            int fireballTailLayers,
            int fireballEmberCount,
            int explosionLayers,
            int maxActiveTotalEmbers)
        {
            QualityLevel = qualityLevel;
            MaxActiveFireTrails = maxActiveFireTrails;
            TrailFlameTongues = trailFlameTongues;
            TrailEmberCount = trailEmberCount;
            FireballTailLayers = fireballTailLayers;
            FireballEmberCount = fireballEmberCount;
            ExplosionLayers = explosionLayers;
            MaxActiveTotalEmbers = maxActiveTotalEmbers;
        }

        public static FireVfxQualityProfile Resolve(int qualityLevel)
        {
            int clamped = Mathf.Clamp(qualityLevel, 0, 2);
            if (clamped == 0)
            {
                return new FireVfxQualityProfile(0, 8, 2, 0, 1, 0, 1, 0);
            }

            if (clamped == 1)
            {
                return new FireVfxQualityProfile(1, 12, 4, 0, 2, 0, 2, 0);
            }

            return new FireVfxQualityProfile(2, 16, 6, 3, 2, 2, 3, 24);
        }
    }

    public static class FireVfxMotion
    {
        public const float CoreSpeedHz = 2.60f;
        public const float OuterSpeedHz = 1.65f;
        public const float EmberSpeedHz = 1.25f;

        public static readonly Color HotCoreColor = new Color(1.00f, 0.96f, 0.72f, 0.96f);
        public static readonly Color MidFlameColor = new Color(1.00f, 0.56f, 0.12f, 0.84f);
        public static readonly Color OuterTailColor = new Color(0.84f, 0.18f, 0.05f, 0.62f);
        public static readonly Color ScorchedBedColor = new Color(0.92f, 0.30f, 0.06f, 0.34f);
        public static readonly Color EmberColor = new Color(1.00f, 0.78f, 0.22f, 0.82f);
        public static readonly Color SmokeColor = new Color(0.32f, 0.22f, 0.18f, 0.38f);

        public static float ComputePhaseOffset(uint instanceId, int subIndex)
        {
            double raw = (instanceId * 0.6180339887498949) + (subIndex * 0.3819660112501051);
            return (float)(raw - Math.Floor(raw));
        }

        public static void EvaluateRisingCycle(float elapsedSeconds, float phaseOffset, float speedHz, out float normalizedHeight, out float widthScale)
        {
            float cycle = (elapsedSeconds * speedHz) + phaseOffset;
            float u = cycle - Mathf.Floor(cycle);
            normalizedHeight = u;
            widthScale = Mathf.Sin(u * Mathf.PI);
        }
    }

    public sealed class FireVfxPool : IDisposable
    {
        private sealed class FireTrailInstance
        {
            public GameObject Root;
            public Renderer BedRenderer;
            public Renderer RimRenderer;
            public Transform[] Tongues;
            public Renderer[] TongueRenderers;
            public Transform[] Embers;
            public Renderer[] EmberRenderers;
            public float Elapsed;
            public float Duration;
            public float Radius;
            public uint SeedId;
            public int ActiveTongues;
            public int ActiveEmbers;
        }

        private sealed class FireExplosionInstance
        {
            public GameObject Root;
            public Transform FlashCore;
            public Renderer FlashRenderer;
            public Transform ShockRing;
            public Renderer RingRenderer;
            public Transform[] Embers;
            public Renderer[] EmberRenderers;
            public float Elapsed;
            public float Duration;
            public float Radius;
            public uint SeedId;
            public int ActiveLayers;
            public int ActiveEmbers;
        }

        private readonly Transform _parent;
        private readonly Material _sharedMat;
        private Material _transparentMat;
        private bool _ownsTransparentMat;
        private readonly Action<Renderer, Color> _applyColor;
        private readonly List<FireTrailInstance> _activeTrails = new List<FireTrailInstance>(16);
        private readonly Stack<FireTrailInstance> _freeTrails = new Stack<FireTrailInstance>(16);
        private readonly List<FireExplosionInstance> _activeExplosions = new List<FireExplosionInstance>(16);
        private readonly Stack<FireExplosionInstance> _freeExplosions = new Stack<FireExplosionInstance>(16);

        private int _activeEmberBudgetUsed;

        public int ActiveTrailCount => _activeTrails.Count;
        public int ActiveExplosionCount => _activeExplosions.Count;
        public int PooledTrailCount => _freeTrails.Count;
        public int ActiveEmberCount => _activeEmberBudgetUsed;

        public FireVfxPool(Transform parent, Material sharedMat, Action<Renderer, Color> applyColor)
        {
            _parent = parent;
            _sharedMat = sharedMat;
            _transparentMat = CreateTransparentFireMaterial(sharedMat, out _ownsTransparentMat);
            _applyColor = applyColor;
        }

        private static Material CreateTransparentFireMaterial(Material fallback, out bool ownsMaterial)
        {
            Shader s = Shader.Find("Sprites/Default");
            if (s != null)
            {
                ownsMaterial = true;
                var mat = new Material(s) { name = "FireVfxTransparentMat" };
                mat.color = Color.white;
                return mat;
            }
            ownsMaterial = false;
            return fallback;
        }

        public void Dispose()
        {
            ClearAll();
            if (_ownsTransparentMat && _transparentMat != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_transparentMat);
                else UnityEngine.Object.DestroyImmediate(_transparentMat);
                _transparentMat = null;
                _ownsTransparentMat = false;
            }
        }

        public void SpawnFireTrail(Vector3 center, float radius, float duration, int qualityLevel, uint seedId)
        {
            FireVfxQualityProfile profile = FireVfxQualityProfile.Resolve(qualityLevel);
            bool overDetailCap = _activeTrails.Count >= profile.MaxActiveFireTrails;

            FireTrailInstance inst = _freeTrails.Count > 0 ? _freeTrails.Pop() : CreateTrailInstance();
            inst.Elapsed = 0f;
            inst.Duration = Mathf.Clamp(duration, 0.25f, 15f);
            inst.Radius = Mathf.Max(0.8f, radius);
            inst.SeedId = seedId;
            inst.ActiveTongues = overDetailCap ? 0 : Mathf.Min(profile.TrailFlameTongues, inst.Tongues.Length);

            int emberAllowance = overDetailCap ? 0 : Mathf.Max(0, profile.MaxActiveTotalEmbers - _activeEmberBudgetUsed);
            inst.ActiveEmbers = Mathf.Min(profile.TrailEmberCount, Mathf.Min(inst.Embers.Length, emberAllowance));
            _activeEmberBudgetUsed += inst.ActiveEmbers;

            inst.Root.transform.position = new Vector3(center.x, 0.06f, center.z);
            float diam = inst.Radius * 2f;
            inst.Root.transform.localScale = Vector3.one;
            inst.BedRenderer.transform.localScale = new Vector3(diam * 0.94f, diam * 0.94f, 1f);
            inst.RimRenderer.transform.localScale = new Vector3(diam, diam, 1f);

            for (int i = 0; i < inst.Tongues.Length; i++)
            {
                inst.Tongues[i].gameObject.SetActive(i < inst.ActiveTongues);
            }
            for (int i = 0; i < inst.Embers.Length; i++)
            {
                inst.Embers[i].gameObject.SetActive(i < inst.ActiveEmbers);
            }

            inst.Root.SetActive(true);
            UpdateTrailVisual(inst);
            _activeTrails.Add(inst);
        }

        public void SpawnFireExplosion(Vector3 center, float radius, int qualityLevel, uint seedId)
        {
            FireVfxQualityProfile profile = FireVfxQualityProfile.Resolve(qualityLevel);
            if (_activeExplosions.Count >= 16)
            {
                ReturnExplosionAt(0);
            }

            FireExplosionInstance inst = _freeExplosions.Count > 0 ? _freeExplosions.Pop() : CreateExplosionInstance();
            inst.Elapsed = 0f;
            inst.Duration = profile.ExplosionLayers >= 3 ? 0.36f : 0.28f;
            inst.Radius = Mathf.Max(0.8f, radius);
            inst.SeedId = seedId;
            inst.ActiveLayers = profile.ExplosionLayers;

            inst.Root.transform.position = new Vector3(center.x, 0.14f, center.z);
            inst.FlashCore.gameObject.SetActive(true);
            inst.ShockRing.gameObject.SetActive(inst.ActiveLayers >= 2);
            int emberAllowance = inst.ActiveLayers >= 3 ? Mathf.Max(0, profile.MaxActiveTotalEmbers - _activeEmberBudgetUsed) : 0;
            inst.ActiveEmbers = Mathf.Min(inst.Embers.Length, emberAllowance);
            _activeEmberBudgetUsed += inst.ActiveEmbers;
            for (int i = 0; i < inst.Embers.Length; i++)
            {
                inst.Embers[i].gameObject.SetActive(i < inst.ActiveEmbers);
            }

            inst.Root.SetActive(true);
            UpdateExplosionVisual(inst);
            _activeExplosions.Add(inst);
        }

        public void Step(float dt)
        {
            if (dt <= 0f) return;

            for (int i = _activeTrails.Count - 1; i >= 0; i--)
            {
                FireTrailInstance inst = _activeTrails[i];
                inst.Elapsed += dt;
                if (inst.Elapsed >= inst.Duration)
                {
                    ReturnTrailAt(i);
                    continue;
                }
                UpdateTrailVisual(inst);
            }

            for (int i = _activeExplosions.Count - 1; i >= 0; i--)
            {
                FireExplosionInstance inst = _activeExplosions[i];
                inst.Elapsed += dt;
                if (inst.Elapsed >= inst.Duration)
                {
                    ReturnExplosionAt(i);
                    continue;
                }
                UpdateExplosionVisual(inst);
            }
        }

        public void ClearAll()
        {
            for (int i = _activeTrails.Count - 1; i >= 0; i--)
            {
                ReturnTrailAt(i);
            }
            for (int i = _activeExplosions.Count - 1; i >= 0; i--)
            {
                ReturnExplosionAt(i);
            }
            _activeEmberBudgetUsed = 0;
        }

        public static void ApplyFireballVisual(
            GameObject go,
            uint projectileId,
            float elapsedSeconds,
            float radius,
            int qualityLevel,
            Action<Renderer, Color> applyColor)
        {
            if (go == null) return;

            FireVfxQualityProfile profile = FireVfxQualityProfile.Resolve(qualityLevel);
            float corePhase = FireVfxMotion.ComputePhaseOffset(projectileId, 0);
            float outerPhase = FireVfxMotion.ComputePhaseOffset(projectileId, 1);

            FireVfxMotion.EvaluateRisingCycle(elapsedSeconds, corePhase, FireVfxMotion.CoreSpeedHz, out float coreU, out float coreW);
            FireVfxMotion.EvaluateRisingCycle(elapsedSeconds, outerPhase, FireVfxMotion.OuterSpeedHz, out float outerU, out float outerW);

            Transform headTf = go.transform.Find("ProjHead");
            Transform tailTf = go.transform.Find("ProjTail");
            if (headTf != null)
            {
                float headScale = 0.88f + (0.20f * coreW);
                headTf.localScale = new Vector3(headScale, headScale, headScale);
                applyColor?.Invoke(headTf.GetComponent<Renderer>(), FireVfxMotion.HotCoreColor);
            }

            if (tailTf != null)
            {
                float smoothPulse = 0.5f + (0.5f * Mathf.Sin(outerU * Mathf.PI * 2f));
                float tailLen = (profile.FireballTailLayers >= 2 ? 1.75f : 1.35f) + (0.38f * smoothPulse);
                float tailWidth = 0.62f + (0.20f * outerW);
                tailTf.localPosition = new Vector3(0f, 0f, -0.45f - (0.22f * smoothPulse));
                tailTf.localScale = new Vector3(tailWidth, tailWidth, tailLen);
                Color tailCol = Color.Lerp(FireVfxMotion.MidFlameColor, FireVfxMotion.OuterTailColor, smoothPulse);
                applyColor?.Invoke(tailTf.GetComponent<Renderer>(), tailCol);
            }
        }

        private void UpdateTrailVisual(FireTrailInstance inst)
        {
            float lifeRatio = Mathf.Clamp01(inst.Elapsed / inst.Duration);
            float fade = lifeRatio > 0.82f ? Mathf.Clamp01((1f - lifeRatio) / 0.18f) : 1f;

            Color bed = FireVfxMotion.ScorchedBedColor;
            bed.a *= fade;
            _applyColor?.Invoke(inst.BedRenderer, bed);

            Color rim = FireVfxMotion.MidFlameColor;
            rim.a = 0.58f * fade;
            _applyColor?.Invoke(inst.RimRenderer, rim);

            float ringRadius = inst.Radius * 0.62f;
            for (int i = 0; i < inst.ActiveTongues; i++)
            {
                bool isInner = (i % 2) == 0;
                float speed = isInner ? FireVfxMotion.CoreSpeedHz : FireVfxMotion.OuterSpeedHz;
                float phase = FireVfxMotion.ComputePhaseOffset(inst.SeedId, i);
                FireVfxMotion.EvaluateRisingCycle(inst.Elapsed, phase, speed, out float h, out float w);

                float angle = (i * 2.3999632f) + (inst.SeedId * 0.7f);
                float radial = isInner ? ringRadius * 0.45f : ringRadius * 0.92f;
                float x = Mathf.Cos(angle) * radial;
                float z = Mathf.Sin(angle) * radial;
                float height = 0.14f + (h * (isInner ? 0.55f : 0.42f));
                float width = (0.18f + (0.20f * w)) * Mathf.Clamp(inst.Radius * 0.35f, 0.7f, 1.4f);

                Transform tf = inst.Tongues[i];
                tf.localPosition = new Vector3(x, height * 0.5f, z);
                tf.localScale = new Vector3(width, Mathf.Max(0.08f, height), width);

                Color c = isInner
                    ? Color.Lerp(FireVfxMotion.HotCoreColor, FireVfxMotion.MidFlameColor, h)
                    : Color.Lerp(FireVfxMotion.MidFlameColor, FireVfxMotion.OuterTailColor, h);
                c.a *= fade;
                _applyColor?.Invoke(inst.TongueRenderers[i], c);
            }

            for (int i = 0; i < inst.ActiveEmbers; i++)
            {
                float phase = FireVfxMotion.ComputePhaseOffset(inst.SeedId + 97u, i);
                FireVfxMotion.EvaluateRisingCycle(inst.Elapsed, phase, FireVfxMotion.EmberSpeedHz, out float h, out float w);
                float angle = (i * 2.1f) + (inst.SeedId * 1.3f);
                float r = inst.Radius * (0.3f + (0.55f * h));
                Transform tf = inst.Embers[i];
                tf.localPosition = new Vector3(Mathf.Cos(angle) * r, 0.25f + (h * 0.85f), Mathf.Sin(angle) * r);
                float s = (0.08f + (0.06f * w)) * fade;
                tf.localScale = new Vector3(s, s, s);
                Color ec = (i == 0) ? FireVfxMotion.SmokeColor : FireVfxMotion.EmberColor;
                ec.a *= fade * (1f - (h * 0.7f));
                _applyColor?.Invoke(inst.EmberRenderers[i], ec);
            }
        }

        private void UpdateExplosionVisual(FireExplosionInstance inst)
        {
            float t = Mathf.Clamp01(inst.Elapsed / inst.Duration);
            float easeOut = 1f - ((1f - t) * (1f - t));
            float fade = 1f - t;

            // Step 1: Hot flash core (fast expand & fade).
            float flashScale = inst.Radius * (0.7f + (0.9f * Mathf.Min(1f, t * 3f)));
            inst.FlashCore.localScale = new Vector3(flashScale, flashScale, 1f);
            Color fc = Color.Lerp(FireVfxMotion.HotCoreColor, FireVfxMotion.MidFlameColor, t);
            fc.a = Mathf.Clamp01(1f - (t * 1.4f));
            _applyColor?.Invoke(inst.FlashRenderer, fc);

            // Step 2: Expanding shockwave ring.
            if (inst.ActiveLayers >= 2)
            {
                float ringDiam = inst.Radius * 2f * (0.35f + (0.65f * easeOut));
                inst.ShockRing.localScale = new Vector3(ringDiam, ringDiam, 1f);
                Color rc = Color.Lerp(FireVfxMotion.MidFlameColor, FireVfxMotion.OuterTailColor, t);
                rc.a = 0.72f * fade;
                _applyColor?.Invoke(inst.RingRenderer, rc);
            }

            // Step 3: Capped rising embers/smoke wisps (High only).
            if (inst.ActiveLayers >= 3)
            {
                for (int i = 0; i < inst.Embers.Length; i++)
                {
                    if (!inst.Embers[i].gameObject.activeSelf) continue;
                    float ang = (i * 2.094395f) + (inst.SeedId * 0.5f);
                    float dist = inst.Radius * 0.85f * easeOut;
                    inst.Embers[i].localPosition = new Vector3(Mathf.Cos(ang) * dist, 0.15f + (0.75f * easeOut), Mathf.Sin(ang) * dist);
                    float s = 0.14f * fade;
                    inst.Embers[i].localScale = new Vector3(s, s, s);
                    Color ec = i == 0 ? FireVfxMotion.SmokeColor : FireVfxMotion.EmberColor;
                    ec.a *= fade;
                    _applyColor?.Invoke(inst.EmberRenderers[i], ec);
                }
            }
        }

        private void ReturnTrailAt(int index)
        {
            FireTrailInstance inst = _activeTrails[index];
            _activeTrails.RemoveAt(index);
            _activeEmberBudgetUsed = Mathf.Max(0, _activeEmberBudgetUsed - inst.ActiveEmbers);
            inst.ActiveEmbers = 0;
            inst.Root.SetActive(false);
            _freeTrails.Push(inst);
        }

        private void ReturnExplosionAt(int index)
        {
            FireExplosionInstance inst = _activeExplosions[index];
            _activeExplosions.RemoveAt(index);
            _activeEmberBudgetUsed = Mathf.Max(0, _activeEmberBudgetUsed - inst.ActiveEmbers);
            inst.ActiveEmbers = 0;
            inst.Root.SetActive(false);
            _freeExplosions.Push(inst);
        }

        private FireTrailInstance CreateTrailInstance()
        {
            var root = new GameObject("PooledFireTrail");
            if (_parent != null) root.transform.SetParent(_parent, false);

            Renderer bed = CreateQuadPart("FireBed", root.transform, Quaternion.Euler(90f, 0f, 0f));
            Renderer rim = CreateQuadPart("FireRim", root.transform, Quaternion.Euler(90f, 0f, 0f));
            rim.transform.localPosition = new Vector3(0f, -0.01f, 0f);

            var tongues = new Transform[6];
            var tongueRenderers = new Renderer[6];
            for (int i = 0; i < tongues.Length; i++)
            {
                Renderer r = CreateQuadPart($"FlameTongue_{i}", root.transform, Quaternion.Euler(45f, i * 60f, 0f));
                tongues[i] = r.transform;
                tongueRenderers[i] = r;
            }

            var embers = new Transform[3];
            var emberRenderers = new Renderer[3];
            for (int i = 0; i < embers.Length; i++)
            {
                Renderer r = CreateQuadPart($"FireEmber_{i}", root.transform, Quaternion.Euler(45f, i * 120f, 0f));
                embers[i] = r.transform;
                emberRenderers[i] = r;
            }

            root.SetActive(false);
            return new FireTrailInstance
            {
                Root = root,
                BedRenderer = bed,
                RimRenderer = rim,
                Tongues = tongues,
                TongueRenderers = tongueRenderers,
                Embers = embers,
                EmberRenderers = emberRenderers
            };
        }

        private FireExplosionInstance CreateExplosionInstance()
        {
            var root = new GameObject("PooledFireExplosion");
            if (_parent != null) root.transform.SetParent(_parent, false);

            Renderer flash = CreateQuadPart("FireFlashCore", root.transform, Quaternion.Euler(90f, 0f, 0f));
            Renderer ring = CreateQuadPart("FireShockRing", root.transform, Quaternion.Euler(90f, 0f, 0f));
            ring.transform.localPosition = new Vector3(0f, -0.02f, 0f);

            var embers = new Transform[3];
            var emberRenderers = new Renderer[3];
            for (int i = 0; i < embers.Length; i++)
            {
                Renderer r = CreateQuadPart($"BlastEmber_{i}", root.transform, Quaternion.Euler(45f, i * 120f, 0f));
                embers[i] = r.transform;
                emberRenderers[i] = r;
            }

            root.SetActive(false);
            return new FireExplosionInstance
            {
                Root = root,
                FlashCore = flash.transform,
                FlashRenderer = flash,
                ShockRing = ring.transform,
                RingRenderer = ring,
                Embers = embers,
                EmberRenderers = emberRenderers
            };
        }

        private Renderer CreateQuadPart(string name, Transform parent, Quaternion localRot)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localRotation = localRot;
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                else UnityEngine.Object.DestroyImmediate(col);
            }
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                Material mat = _transparentMat != null ? _transparentMat : _sharedMat;
                if (mat != null) r.sharedMaterial = mat;
            }
            return r;
        }
    }
}
