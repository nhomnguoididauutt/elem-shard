using System;
using System.Collections.Generic;

namespace Arena.Core
{
    public sealed class DeterministicRng
    {
        private ulong _s0;
        private ulong _s1;
        private ulong _s2;
        private ulong _s3;

        public DeterministicRng(ulong seed)
        {
            ulong state = seed;
            _s0 = SplitMix64(ref state);
            _s1 = SplitMix64(ref state);
            _s2 = SplitMix64(ref state);
            _s3 = SplitMix64(ref state);
        }

        public ulong NextUInt64()
        {
            ulong result = RotateLeft(_s1 * 5UL, 7) * 9UL;
            ulong t = _s1 << 17;

            _s2 ^= _s0;
            _s3 ^= _s1;
            _s1 ^= _s2;
            _s0 ^= _s3;

            _s2 ^= t;
            _s3 = RotateLeft(_s3, 45);

            return result;
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (minInclusive >= maxExclusive)
            {
                throw new ArgumentException($"minInclusive ({minInclusive}) must be < maxExclusive ({maxExclusive}).");
            }

            ulong range = (ulong)((long)maxExclusive - minInclusive);
            ulong threshold = unchecked((ulong)(0L - (long)range)) % range;

            while (true)
            {
                ulong candidate = NextUInt64();
                if (candidate >= threshold)
                {
                    return (int)((long)minInclusive + (long)(candidate % range));
                }
            }
        }

        public double NextDouble01()
        {
            return (NextUInt64() >> 11) * (1.0 / (1UL << 53));
        }

        public float NextFloat01()
        {
            return (NextUInt64() >> 40) * (1.0f / (1u << 24));
        }

        public int NextWeightedIndex(IReadOnlyList<float> weights)
        {
            if (weights == null || weights.Count == 0)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, "Weights collection cannot be null or empty.");
            }

            double total = 0.0;
            for (int i = 0; i < weights.Count; i++)
            {
                float weight = weights[i];
                if (float.IsNaN(weight) || float.IsInfinity(weight) || weight < 0f)
                {
                    throw new CoreException(CoreErrorCode.InvalidConfig, $"Weight at index {i} must be a finite number >= 0.");
                }

                total += weight;
            }

            if (total <= 0.0)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, "Sum of weights must be > 0.");
            }

            double roll = NextDouble01() * total;
            double cumulative = 0.0;
            int lastPositiveIndex = 0;

            for (int i = 0; i < weights.Count; i++)
            {
                float weight = weights[i];
                if (weight <= 0f)
                {
                    continue;
                }

                lastPositiveIndex = i;
                cumulative += weight;
                if (roll < cumulative)
                {
                    return i;
                }
            }

            return lastPositiveIndex;
        }

        public static ulong SplitMix64(ref ulong state)
        {
            state += 0x9E3779B97F4A7C15UL;
            ulong z = state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        private static ulong RotateLeft(ulong x, int k)
        {
            return (x << k) | (x >> (64 - k));
        }
    }
}
