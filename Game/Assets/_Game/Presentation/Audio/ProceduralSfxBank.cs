using System;
using UnityEngine;

namespace Arena.Presentation
{
    public enum SfxGroup
    {
        BasicMelee = 0,
        BasicRanged = 1,
        HitImpact = 2,
        ExpPickup = 3,
        LevelUp = 4,
        K1Cast = 5,
        K2Cast = 6,
        BossSpawn = 7,
        Revive = 8,
        UiClick = 9
    }

    // Zero-dependency procedural PCM synthesizer for all 10 gameplay SFX groups (no copyrighted audio files).
    public static class ProceduralSfxBank
    {
        private const int SampleRate = 22050;

        public static AudioClip[] CreateAllClips()
        {
            var clips = new AudioClip[10];
            clips[(int)SfxGroup.BasicMelee] = CreateTone("SFX_Melee", 0.08f, 340f, 140f, noiseMix: 0.35f);
            clips[(int)SfxGroup.BasicRanged] = CreateTone("SFX_Ranged", 0.09f, 620f, 280f, noiseMix: 0.15f);
            clips[(int)SfxGroup.HitImpact] = CreateTone("SFX_Hit", 0.07f, 190f, 70f, noiseMix: 0.45f);
            clips[(int)SfxGroup.ExpPickup] = CreateTone("SFX_Exp", 0.08f, 780f, 1180f, noiseMix: 0.0f);
            clips[(int)SfxGroup.LevelUp] = CreateChord("SFX_LevelUp", 0.28f, new[] { 440f, 554.37f, 659.25f, 880f });
            clips[(int)SfxGroup.K1Cast] = CreateTone("SFX_K1", 0.14f, 420f, 760f, noiseMix: 0.10f);
            clips[(int)SfxGroup.K2Cast] = CreateChord("SFX_K2", 0.22f, new[] { 220f, 329.6f, 523.2f });
            clips[(int)SfxGroup.BossSpawn] = CreateTone("SFX_Boss", 0.45f, 140f, 55f, noiseMix: 0.25f);
            clips[(int)SfxGroup.Revive] = CreateChord("SFX_Revive", 0.30f, new[] { 392f, 493.88f, 587.33f });
            clips[(int)SfxGroup.UiClick] = CreateTone("SFX_UiClick", 0.04f, 900f, 650f, noiseMix: 0.0f);
            return clips;
        }

        private static AudioClip CreateTone(string name, float seconds, float startFreq, float endFreq, float noiseMix)
        {
            int samples = Math.Max(64, (int)(SampleRate * seconds));
            float[] data = new float[samples];
            double phase = 0.0;
            uint rng = 2166136261u;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = (1f - t) * MathF.Min(1f, t * 18f);
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                phase += (2.0 * Math.PI * freq) / SampleRate;
                float tone = MathF.Sin((float)phase);
                rng = (rng * 1664525u) + 1013904223u;
                float noise = ((rng & 0xFFFF) / 32768f) - 1f;
                data[i] = ((tone * (1f - noiseMix)) + (noise * noiseMix)) * env * 0.35f;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, stream: false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateChord(string name, float seconds, float[] freqs)
        {
            int samples = Math.Max(64, (int)(SampleRate * seconds));
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = (1f - t) * MathF.Min(1f, t * 14f);
                float sum = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    sum += MathF.Sin((float)(2.0 * Math.PI * freqs[f] * i / SampleRate));
                }

                data[i] = (sum / freqs.Length) * env * 0.35f;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, stream: false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
