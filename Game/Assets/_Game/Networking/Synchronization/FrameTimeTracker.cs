using System;

namespace Arena.Networking
{
    public sealed class FrameTimeTracker
    {
        public const float DefaultWindowSeconds = 1.0f;
        public const float DefaultSlowFrameThresholdMs = 34.0f;

        private readonly float _windowSeconds;
        private readonly float _slowFrameThresholdMs;
        private float _windowElapsed;
        private int _frameCount;
        private float _currentMaxMs;
        private int _currentSlowFrames;

        public int CurrentFps { get; private set; }
        public float LastWindowMaxMs { get; private set; }
        public int LastWindowSlowFrames { get; private set; }

        public FrameTimeTracker(
            float windowSeconds = DefaultWindowSeconds,
            float slowFrameThresholdMs = DefaultSlowFrameThresholdMs)
        {
            _windowSeconds = Math.Max(0.1f, windowSeconds);
            _slowFrameThresholdMs = Math.Max(1.0f, slowFrameThresholdMs);
        }

        public void RecordFrame(float unscaledDeltaSeconds)
        {
            if (unscaledDeltaSeconds <= 0f || float.IsNaN(unscaledDeltaSeconds) || float.IsInfinity(unscaledDeltaSeconds))
            {
                return;
            }

            float frameMs = unscaledDeltaSeconds * 1000f;
            _frameCount += 1;
            _windowElapsed += unscaledDeltaSeconds;
            if (frameMs > _currentMaxMs)
            {
                _currentMaxMs = frameMs;
            }

            if (frameMs > _slowFrameThresholdMs)
            {
                _currentSlowFrames += 1;
            }

            if (_windowElapsed >= _windowSeconds)
            {
                CurrentFps = (int)MathF.Round(_frameCount / _windowElapsed);
                LastWindowMaxMs = _currentMaxMs;
                LastWindowSlowFrames = _currentSlowFrames;
                _windowElapsed = 0f;
                _frameCount = 0;
                _currentMaxMs = 0f;
                _currentSlowFrames = 0;
            }
        }

        public void Reset()
        {
            _windowElapsed = 0f;
            _frameCount = 0;
            _currentMaxMs = 0f;
            _currentSlowFrames = 0;
            CurrentFps = 0;
            LastWindowMaxMs = 0f;
            LastWindowSlowFrames = 0;
        }
    }
}
