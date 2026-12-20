using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Arena.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Arena.Editor
{
    public static class FireVfxGpuHarness
    {
        private const int Width = 1280;
        private const int Height = 720;
        private const int WarmupFrames = 10;
        private const int MeasureFrames = 30;
        private const float FixedDt = 1f / 60f;

        [MenuItem("Arena/Test/Run Fire VFX Offline GPU Harness")]
        public static void RunFromCli()
        {
            string reportDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/Reports/FireVfx_EditorGpuHarness"));
            Directory.CreateDirectory(reportDir);

            int originalQuality = QualitySettings.GetQualityLevel();
            UnityEngine.ShadowQuality originalShadows = QualitySettings.shadows;
            bool originalSoftParticles = QualitySettings.softParticles;

            var root = new GameObject("FireVfxGpuHarnessRoot");
            RenderTexture rt = null;
            Texture2D readTex = null;
            Material floorMat = null;
            Material projMat = null;

            var report = new StringBuilder();
            report.AppendLine("# Fire VFX Offline Unity Editor GPU Harness Report");
            report.AppendLine($"- Utc: `{DateTime.UtcNow:o}`");
            report.AppendLine($"- GraphicsDevice: `{SystemInfo.graphicsDeviceName}` ({SystemInfo.graphicsDeviceType})");
            report.AppendLine($"- Resolution: `{Width}x{Height}` (RenderTexture, top-down camera, beige floor `#E5DBC6`)");
            report.AppendLine($"- Frames: `{WarmupFrames}` warmup + `{MeasureFrames}` measured per scene (`dt = 1/60s`)");
            report.AppendLine("- Scope: Offline Unity Editor GPU harness using `FireVfxPool` + `FireFlightBatch` (0 sockets, 0 NGO, 0 player exe).");
            report.AppendLine("- **Caveat:** Measured timings are CPU-side `Step + Camera.Render()` in Unity Editor batchmode; they include Editor overhead and are **NOT** extrapolated to standalone player FPS.");
            report.AppendLine();
            report.AppendLine("| Quality | Scene | Avg CPU+Render (ms) | p95 (ms) | Max (ms) | ActiveTrails | ActiveEmbers | Screenshot |");
            report.AppendLine("| :--- | :--- | ---: | ---: | ---: | ---: | ---: | :--- |");

            try
            {
                // Top-down camera matching arena view.
                var camGo = new GameObject("HarnessCamera");
                camGo.transform.SetParent(root.transform, false);
                camGo.transform.position = new Vector3(0f, 18f, -10f);
                camGo.transform.rotation = Quaternion.Euler(60f, 0f, 0f);
                Camera cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.14f, 0.16f, 0.19f, 1f);
                cam.fieldOfView = 50f;
                cam.nearClipPlane = 0.3f;
                cam.farClipPlane = 100f;

                rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                readTex = new Texture2D(Width, Height, TextureFormat.RGB24, false);

                // Beige floor (UX-010).
                Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
                floorMat = new Material(unlitShader) { color = new Color(0.90f, 0.86f, 0.78f, 1f) };
                projMat = new Material(unlitShader) { color = Color.white };

                GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
                floor.name = "BeigeFloor";
                floor.transform.SetParent(root.transform, false);
                floor.transform.position = Vector3.zero;
                floor.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                floor.transform.localScale = new Vector3(40f, 40f, 1f);
                UnityEngine.Object.DestroyImmediate(floor.GetComponent<Collider>());
                Renderer floorRend = floor.GetComponent<Renderer>();
                floorRend.sharedMaterial = floorMat;
                floorRend.shadowCastingMode = ShadowCastingMode.Off;
                floorRend.receiveShadows = false;

                var mpb = new MaterialPropertyBlock();
                Action<Renderer, Color> applyColor = (r, c) =>
                {
                    if (r == null) return;
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor("_BaseColor", c);
                    mpb.SetColor("_Color", c);
                    r.SetPropertyBlock(mpb);
                };

                var vfxRoot = new GameObject("HarnessVfxRoot");
                vfxRoot.transform.SetParent(root.transform, false);

                string[] tierNames = { "Low", "Medium", "High" };
                string[] scenes = { "baseline", "fireball", "trail_explosion", "high_load" };

                for (int q = 0; q <= 2; q++)
                {
                    if (QualitySettings.names != null && q < QualitySettings.names.Length)
                    {
                        QualitySettings.SetQualityLevel(q, applyExpensiveChanges: true);
                    }

                    using var pool = new FireVfxPool(vfxRoot.transform, projMat, applyColor);
                    var flightBatch = new FireFlightBatch(vfxRoot.transform);
                    try
                    {

                    for (int s = 0; s < scenes.Length; s++)
                    {
                        string sceneName = scenes[s];
                        pool.ClearAll();

                        var timesMs = new List<double>(MeasureFrames);
                        var sw = new Stopwatch();
                        float simTime = 0f;

                        // Initial spawns for static/loop scenes.
                        if (sceneName == "trail_explosion")
                        {
                            pool.SpawnFireTrail(new Vector3(-3f, 0f, 0f), 2.5f, 5f, q, 101u);
                            pool.SpawnFireTrail(new Vector3(3f, 0f, 1f), 2.5f, 5f, q, 102u);
                            pool.SpawnFireExplosion(new Vector3(0f, 0f, -1.5f), 2.4f, q, 201u);
                        }
                        else if (sceneName == "high_load")
                        {
                            for (int i = 0; i < 16; i++)
                            {
                                float gx = ((i % 4) - 1.5f) * 4.5f;
                                float gz = ((i / 4) - 1.5f) * 3.5f;
                                pool.SpawnFireTrail(new Vector3(gx, 0f, gz), 2.2f, 5f, q, (uint)(300 + i));
                            }
                            for (int i = 0; i < 4; i++)
                            {
                                pool.SpawnFireExplosion(new Vector3((i - 1.5f) * 4f, 0f, 0f), 2.4f, q, (uint)(400 + i));
                            }
                        }

                        int totalFrames = WarmupFrames + MeasureFrames;
                        for (int f = 0; f < totalFrames; f++)
                        {
                            simTime += FixedDt;
                            sw.Restart();

                            pool.Step(FixedDt);
                            if (sceneName == "fireball" || sceneName == "high_load")
                            {
                                int count = sceneName == "high_load" ? 70 : 6;
                                flightBatch.Begin(q);
                                for (int i = 0; i < count; i++)
                                {
                                    float ang = (i * 0.55f) + (simTime * 0.4f);
                                    float rad = 2.0f + ((i % 5) * 1.4f);
                                    float px = Mathf.Cos(ang) * rad;
                                    float pz = Mathf.Sin(ang) * rad;
                                    float dx = -Mathf.Sin(ang);
                                    float dz = Mathf.Cos(ang);
                                    flightBatch.Add(px, pz, dx, dz, 0.38f, (uint)(i + 1));
                                }
                                flightBatch.Flush();
                            }
                            else
                            {
                                flightBatch.Begin(q);
                                flightBatch.Flush();
                            }

                            cam.Render();
                            sw.Stop();

                            if (f >= WarmupFrames)
                            {
                                timesMs.Add(sw.Elapsed.TotalMilliseconds);
                            }
                        }

                        string pngName = $"{tierNames[q]}_{sceneName}.png";
                        string pngPath = Path.Combine(reportDir, pngName);
                        RenderTexture prevActive = RenderTexture.active;
                        RenderTexture.active = rt;
                        readTex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                        readTex.Apply();
                        RenderTexture.active = prevActive;
                        File.WriteAllBytes(pngPath, readTex.EncodeToPNG());

                        timesMs.Sort();
                        double sum = 0;
                        for (int i = 0; i < timesMs.Count; i++) sum += timesMs[i];
                        double avg = sum / timesMs.Count;
                        double p95 = timesMs[Math.Min(timesMs.Count - 1, (int)Math.Floor(timesMs.Count * 0.95))];
                        double max = timesMs[timesMs.Count - 1];

                        report.AppendLine(string.Format(
                            CultureInfo.InvariantCulture,
                            "| {0} | {1} | {2:F2} | {3:F2} | {4:F2} | {5} | {6} | `{7}` |",
                            tierNames[q], sceneName, avg, p95, max, pool.ActiveTrailCount, pool.ActiveEmberCount, pngName));
                    }
                    }
                    finally
                    {
                        flightBatch.Dispose();
                    }
                }

                string reportPath = Path.Combine(reportDir, "REPORT.md");
                File.WriteAllText(reportPath, report.ToString(), Encoding.UTF8);
                UnityEngine.Debug.Log($"[FireVfxGpuHarness] Completed successfully. Report: {reportPath}");
            }
            finally
            {
                QualitySettings.SetQualityLevel(originalQuality, applyExpensiveChanges: true);
                QualitySettings.shadows = originalShadows;
                QualitySettings.softParticles = originalSoftParticles;
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
                if (readTex != null) UnityEngine.Object.DestroyImmediate(readTex);
                if (floorMat != null) UnityEngine.Object.DestroyImmediate(floorMat);
                if (projMat != null) UnityEngine.Object.DestroyImmediate(projMat);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
