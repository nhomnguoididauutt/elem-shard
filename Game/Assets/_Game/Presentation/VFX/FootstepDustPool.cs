using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Arena.Presentation
{
    public struct FootstepDustTracker
    {
        public bool HasPrevPos;
        public float PrevX;
        public float PrevZ;
        public float DistanceAccum;
        public byte LastLifeState;
        public bool WasStealthed;

        public void Reset()
        {
            HasPrevPos = false;
            DistanceAccum = 0f;
        }

        public bool Step(FootstepDustPool pool, float x, float z, byte lifeState, bool isStealthed, int qualityLevel)
        {
            if (lifeState != 0 || isStealthed)
            {
                HasPrevPos = false;
                DistanceAccum = 0f;
                LastLifeState = lifeState;
                WasStealthed = isStealthed;
                return false;
            }

            if (!HasPrevPos || LastLifeState != 0 || WasStealthed)
            {
                PrevX = x;
                PrevZ = z;
                HasPrevPos = true;
                DistanceAccum = 0f;
                LastLifeState = lifeState;
                WasStealthed = isStealthed;
                return false;
            }

            float dx = x - PrevX;
            float dz = z - PrevZ;
            float dist = Mathf.Sqrt((dx * dx) + (dz * dz));
            PrevX = x;
            PrevZ = z;

            if (dist >= 2.5f)
            {
                DistanceAccum = 0f;
                return false;
            }

            if (!FootstepDustPool.ShouldEmitDust(lifeState, isStealthed, dist, qualityLevel))
            {
                return false;
            }

            DistanceAccum += dist;
            float interval = FootstepDustPool.GetEmitDistanceInterval(qualityLevel);
            if (DistanceAccum >= interval)
            {
                DistanceAccum -= interval;
                pool?.SpawnPuff(new Vector3(x, 0f, z), qualityLevel);
                return true;
            }

            return false;
        }
    }

    public sealed class FootstepDustPool : IDisposable
    {
        private sealed class DustPuff
        {
            public GameObject Go;
            public Renderer Rend;
            public float Elapsed;
            public float Duration;
            public float StartScale;
            public float EndScale;
        }

        private readonly Transform _parent;
        private readonly Material _fallbackMat;
        private Material _transparentMat;
        private bool _ownsMat;
        private readonly Action<Renderer, Color> _applyColor;
        private readonly List<DustPuff> _active = new List<DustPuff>(24);
        private readonly Stack<DustPuff> _free = new Stack<DustPuff>(24);

        public static readonly Color DustBaseColor = new Color(0.76f, 0.70f, 0.58f, 0.44f);

        public int ActiveCount => _active.Count;
        public int PooledCount => _free.Count;

        public FootstepDustPool(Transform parent, Material fallbackMat, Action<Renderer, Color> applyColor)
        {
            _parent = parent;
            _fallbackMat = fallbackMat;
            _applyColor = applyColor;
            Shader s = Shader.Find("Sprites/Default");
            if (s != null)
            {
                _ownsMat = true;
                _transparentMat = new Material(s) { name = "FootstepDustMat", color = Color.white };
            }
            else
            {
                _ownsMat = false;
                _transparentMat = fallbackMat;
            }
        }

        public static int GetMaxPuffsForQuality(int qualityLevel)
        {
            int q = Mathf.Clamp(qualityLevel, 0, 2);
            if (q == 0) return 0; // Low disables decorative footstep dust.
            if (q == 1) return 10;
            return 20;
        }

        public static float GetEmitDistanceInterval(int qualityLevel)
        {
            return Mathf.Clamp(qualityLevel, 0, 2) >= 2 ? 0.75f : 1.15f;
        }

        public static bool ShouldEmitDust(byte lifeState, bool isStealthed, float frameDeltaDistance, int qualityLevel)
        {
            // LifeState.Alive == 0; never reveal Ghost (1), Eliminated (2), or Stealthed players; skip stationary or teleports (>= 2.5m/frame).
            if (GetMaxPuffsForQuality(qualityLevel) <= 0) return false;
            return lifeState == 0 && !isStealthed && frameDeltaDistance > 0.01f && frameDeltaDistance < 2.5f;
        }

        public void SpawnPuff(Vector3 worldPos, int qualityLevel)
        {
            int cap = GetMaxPuffsForQuality(qualityLevel);
            if (cap <= 0) return;
            if (_active.Count >= cap && _active.Count > 0)
            {
                ReturnAt(0);
            }

            DustPuff puff = _free.Count > 0 ? _free.Pop() : CreatePuff();
            puff.Elapsed = 0f;
            puff.Duration = 0.28f;
            puff.StartScale = 0.22f;
            puff.EndScale = 0.58f;
            puff.Go.transform.position = new Vector3(worldPos.x, 0.04f, worldPos.z);
            puff.Go.transform.localScale = new Vector3(puff.StartScale, puff.StartScale, 1f);
            puff.Go.SetActive(true);
            _applyColor?.Invoke(puff.Rend, DustBaseColor);
            _active.Add(puff);
        }

        public void Step(float dt)
        {
            if (dt <= 0f) return;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                DustPuff p = _active[i];
                p.Elapsed += dt;
                if (p.Elapsed >= p.Duration)
                {
                    ReturnAt(i);
                    continue;
                }

                float t = Mathf.Clamp01(p.Elapsed / p.Duration);
                float scale = Mathf.Lerp(p.StartScale, p.EndScale, t);
                p.Go.transform.localScale = new Vector3(scale, scale, 1f);
                Color c = DustBaseColor;
                c.a = DustBaseColor.a * (1f - t);
                _applyColor?.Invoke(p.Rend, c);
            }
        }

        public void ClearAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ReturnAt(i);
            }
        }

        public void Dispose()
        {
            ClearAll();
            if (_ownsMat && _transparentMat != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_transparentMat);
                else UnityEngine.Object.DestroyImmediate(_transparentMat);
                _transparentMat = null;
                _ownsMat = false;
            }
        }

        private void ReturnAt(int index)
        {
            DustPuff p = _active[index];
            _active.RemoveAt(index);
            p.Go.SetActive(false);
            _free.Push(p);
        }

        private DustPuff CreatePuff()
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "PooledFootstepDust";
            if (_parent != null) go.transform.SetParent(_parent, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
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
                Material m = _transparentMat != null ? _transparentMat : _fallbackMat;
                if (m != null) r.sharedMaterial = m;
            }
            go.SetActive(false);
            return new DustPuff { Go = go, Rend = r };
        }
    }
}
