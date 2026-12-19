namespace Arena.Networking
{
    public sealed class NetworkTickAccumulator
    {
        private readonly double _tickIntervalSeconds;
        private double _accumulated;

        public float TickRateHz { get; }

        public NetworkTickAccumulator(float tickRateHz = 20.0f)
        {
            TickRateHz = tickRateHz;
            _tickIntervalSeconds = 1.0 / tickRateHz;
        }

        public int ConsumeTicks(double deltaSeconds)
        {
            if (deltaSeconds <= 0.0)
            {
                return 0;
            }

            _accumulated += deltaSeconds;
            int ticks = 0;
            while (_accumulated + 1e-9 >= _tickIntervalSeconds)
            {
                _accumulated -= _tickIntervalSeconds;
                if (_accumulated < 0.0)
                {
                    _accumulated = 0.0;
                }

                ticks += 1;
            }

            return ticks;
        }

        public void Reset()
        {
            _accumulated = 0.0;
        }
    }
}
