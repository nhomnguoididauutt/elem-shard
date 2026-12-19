using System;

namespace Arena.Core
{
    public sealed class CoreContext
    {
        public MatchId MatchId { get; }
        public GameClock Clock { get; }
        public GameRandom Random { get; }
        public GameConfig Config { get; }
        public IGameLogger Logger { get; }

        private CoreContext(
            MatchId matchId,
            GameClock clock,
            GameRandom random,
            GameConfig config,
            IGameLogger logger)
        {
            MatchId = matchId;
            Clock = clock;
            Random = random;
            Config = config;
            Logger = logger;
        }

        public static CoreContext Create(
            long sessionSeed,
            GameConfig config,
            IGameLogger logger,
            MatchId? matchId = null)
        {
            if (logger == null)
            {
                throw new ArgumentNullException(nameof(logger));
            }

            GameConfigValidator.Validate(config);
            MatchId resolvedMatchId = matchId ?? MatchId.NewId();
            if (resolvedMatchId.IsEmpty)
            {
                throw new CoreException(CoreErrorCode.InvalidIdentifier, "MatchId cannot be empty.");
            }
            var clock = new GameClock(logger);
            var random = new GameRandom(sessionSeed);

            return new CoreContext(resolvedMatchId, clock, random, config, logger);
        }
    }
}
