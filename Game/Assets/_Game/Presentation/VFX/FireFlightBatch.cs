using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Arena.Presentation
{
    // One quad per live projectile, with all flight animation done by the shared material.
    public sealed class FireFlightBatch
    {
        readonly List<Vector3> vertices = new List<Vector3>(4 * 128);
        readonly List<Vector3> uv = new List<Vector3>(4 * 128);
        readonly List<int> indices = new List<int>(6 * 128);
        readonly Mesh mesh;
        readonly Material material;
        readonly MeshRenderer renderer;
        int quality = -1;
        public int Count => vertices.Count / 4;
        public bool Available => material != null;

        public FireFlightBatch(Transform parent)
        {
            Shader shader = Resources.Load<Shader>("FireFlight");
            if (!shader || (!shader.isSupported && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)) return;
            var root = new GameObject("FireFlightBatch");
            root.transform.SetParent(parent, false);
            mesh = new Mesh { name = "FireFlightQuads" };
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = root.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.enabled = false;
            renderer.sharedMaterial = material = new Material(shader);
        }

        public void Begin(int level)
        {
            vertices.Clear();
            uv.Clear();
            indices.Clear();
            if (!Available || quality == level) return;
            quality = level;
            material.DisableKeyword("FIRE_HIGH");
            material.DisableKeyword("FIRE_MEDIUM");
            if (level == 2) material.EnableKeyword("FIRE_HIGH");
            if (level == 1) material.EnableKeyword("FIRE_MEDIUM");
        }

        public void Add(float x, float z, float dx, float dz, float radius, uint id)
        {
            var direction = new Vector3(dx, 0f, dz).normalized;
            if (direction == Vector3.zero) direction = Vector3.forward;
            var center = new Vector3(x, 0.55f, z);
            float r = Mathf.Max(radius, 0.16f);
            var side = new Vector3(direction.z, 0f, -direction.x) * (1.2f * r);
            var front = center + direction * r;
            var back = center - direction * (r * 3.75f);
            int i = vertices.Count;
            vertices.Add(front - side); vertices.Add(front + side);
            vertices.Add(back + side); vertices.Add(back - side);
            float phase = FireVfxMotion.ComputePhaseOffset(id, 0) * 6.283185f;
            uv.Add(new Vector3(-1.2f,-1f,phase)); uv.Add(new Vector3(1.2f,-1f,phase));
            uv.Add(new Vector3(1.2f,3.75f,phase)); uv.Add(new Vector3(-1.2f,3.75f,phase));
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i); indices.Add(i+2); indices.Add(i+3);
        }

        public void Flush()
        {
            if (!Available) return;
            if (renderer.enabled != (Count > 0)) renderer.enabled = Count > 0;
            if (Count == 0) return;
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0, true);
        }

        public void Dispose()
        {
            if (!Available) return;
            if (Application.isPlaying)
            {
                Object.Destroy(mesh);
                Object.Destroy(material);
                if (renderer) Object.Destroy(renderer.gameObject);
            }
            else
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(material);
                if (renderer) Object.DestroyImmediate(renderer.gameObject);
            }
        }
    }
}
