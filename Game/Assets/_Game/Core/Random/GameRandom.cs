using System;
using System.Collections.Generic;

namespace Arena.Core
{
    public sealed class GameRandom
    {
        private readonly Dictionary<RandomStream, DeterministicRng> _streams;

        public long SessionSeed { get; }

        public GameRandom(long sessionSeed)
        {
            if (sessionSeed == 0L)
            {
                throw new CoreException(CoreErrorCode.InvalidSeed, "Session seed cannot be 0.");
            }

            SessionSeed = sessionSeed;
            _streams = new Dictionary<RandomStream, DeterministicRng>();

            foreach (RandomStream stream in Enum.GetValues(typeof(RandomStream)))
            {
                ulong mixState = unchecked((ulong)sessionSeed ^ ((ulong)(int)stream * 0xD2B74407B1CE6E93UL));
                ulong derivedSeed = DeterministicRng.SplitMix64(ref mixState);
                _streams[stream] = new DeterministicRng(derivedSeed);
            }
        }

        public DeterministicRng GetStream(RandomStream stream)
        {
            if (!_streams.TryGetValue(stream, out DeterministicRng rng))
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, $"Unknown random stream: {stream}.");
            }

            return rng;
        }
    }
}
