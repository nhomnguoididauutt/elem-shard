using System;

namespace Arena.Core
{
    public sealed class GameClock
    {
        public const float DefaultMaxDeltaStep = 0.1f;

        private readonly IGameLogger _logger;
        private float _timeScale;

        public double ElapsedSeconds { get; private set; }
        public long TickCount { get; private set; }
        public float MaxDeltaStep { get; }

        public float TimeScale
        {
            get => _timeScale;
            set
            {
                if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
                {
                    throw new CoreException(CoreErrorCode.InvalidConfig, "GameClock.TimeScale must be a finite number >= 0.");
                }

                _timeScale = value;
            }
        }

        public GameClock(IGameLogger logger, float maxDeltaStep = DefaultMaxDeltaStep, float timeScale = 1.0f)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            if (float.IsNaN(maxDeltaStep) || float.IsInfinity(maxDeltaStep) || maxDeltaStep <= 0f)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, "GameClock.MaxDeltaStep must be a finite number > 0.");
            }

            MaxDeltaStep = maxDeltaStep;
            TimeScale = timeScale;
        }

        public float Advance(float rawDeltaTime)
        {
            if (float.IsNaN(rawDeltaTime) || float.IsInfinity(rawDeltaTime) || rawDeltaTime < 0f)
            {
                _logger.Log(
                    LogLevel.Warning,
                    CoreErrorCode.NegativeDeltaTime.ToCodeString(),
                    $"Ignored invalid deltaTime: {rawDeltaTime}."
                );
                return 0f;
            }

            if (rawDeltaTime == 0f || _timeScale == 0f)
            {
                return 0f;
            }

            float clamped = rawDeltaTime > MaxDeltaStep ? MaxDeltaStep : rawDeltaTime;
            float scaled = clamped * _timeScale;
            if (float.IsInfinity(scaled))
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, "Scaled deltaTime exceeds the float range.");
            }
            AddTime(scaled, 1);
            return scaled;
        }

        public double AdvanceFastForward(double totalSeconds, float stepSeconds = 0.05f)
        {
            if (double.IsNaN(totalSeconds) || double.IsInfinity(totalSeconds) || totalSeconds < 0.0)
            {
                _logger.Log(
                    LogLevel.Warning,
                    CoreErrorCode.NegativeDeltaTime.ToCodeString(),
                    $"Ignored invalid fast-forward duration: {totalSeconds}."
                );
                return 0.0;
            }

            if (float.IsNaN(stepSeconds) || float.IsInfinity(stepSeconds) || stepSeconds <= 0f)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, "GameClock.AdvanceFastForward stepSeconds must be > 0.");
            }

            if (totalSeconds == 0.0 || _timeScale == 0f)
            {
                return 0.0;
            }

            double effectiveStep = Math.Min(stepSeconds, MaxDeltaStep);
            double rawTicks = totalSeconds / effectiveStep;
            if (rawTicks >= (double)long.MaxValue)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, "Fast-forward exceeds the tick counter range.");
            }

            double nearestInt = Math.Round(rawTicks);
            const double floatRatioTolerance = 1e-6;
            double ticks = (nearestInt >= 1.0 && Math.Abs(rawTicks - nearestInt) <= floatRatioTolerance * nearestInt)
                ? nearestInt
                : Math.Ceiling(rawTicks);

            double advanced = totalSeconds * _timeScale;
            if (double.IsInfinity(advanced))
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, "Fast-forward elapsed time exceeds the double range.");
            }

            AddTime(advanced, (long)ticks);
            return advanced;
        }

        private void AddTime(double seconds, long ticks)
        {
            if (ticks > long.MaxValue - TickCount)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, "GameClock.TickCount would overflow.");
            }

            ElapsedSeconds += seconds;
            TickCount += ticks;
        }

        public void Reset()
        {
            ElapsedSeconds = 0.0;
            TickCount = 0L;
        }
    }
}
