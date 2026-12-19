using Arena.Core;

namespace Arena.Session
{
    public sealed class MatchStateMachine
    {
        private readonly GameClock _clock;
        private readonly GameConfig _config;
        private double _phaseEnteredAtSeconds;

        public RoomState CurrentState { get; private set; }
        public double PhaseElapsedSeconds => _clock.ElapsedSeconds - _phaseEnteredAtSeconds;

        public MatchStateMachine(GameClock clock, GameConfig config, RoomState initialState = RoomState.Lobby)
        {
            _clock = clock;
            _config = config;
            CurrentState = initialState;
            _phaseEnteredAtSeconds = clock.ElapsedSeconds;
        }

        public bool IsCountdownExpired =>
            CurrentState == RoomState.Countdown && PhaseElapsedSeconds >= _config.CountdownSeconds;

        public bool IsLoadingTimedOut =>
            CurrentState == RoomState.Loading && PhaseElapsedSeconds >= _config.LoadingTimeoutSeconds;

        public SessionResult TryTransition(RoomState nextState)
        {
            if (!IsValidTransition(CurrentState, nextState))
            {
                return SessionResult.Fail(
                    SessionErrorCode.InvalidStateTransition,
                    $"Cannot transition from {CurrentState} to {nextState}."
                );
            }

            CurrentState = nextState;
            _phaseEnteredAtSeconds = _clock.ElapsedSeconds;
            return SessionResult.Ok();
        }

        public static bool IsValidTransition(RoomState from, RoomState to)
        {
            if (to == RoomState.Offline)
            {
                return true;
            }

            return (from, to) switch
            {
                (RoomState.Offline, RoomState.MainMenu) => true,
                (RoomState.Offline, RoomState.Lobby) => true,
                (RoomState.MainMenu, RoomState.Lobby) => true,
                (RoomState.Lobby, RoomState.Countdown) => true,
                (RoomState.Countdown, RoomState.Loading) => true,
                (RoomState.Countdown, RoomState.Lobby) => true,
                (RoomState.Loading, RoomState.Playing) => true,
                (RoomState.Playing, RoomState.FinalDuel) => true,
                (RoomState.Playing, RoomState.Results) => true,
                (RoomState.FinalDuel, RoomState.Results) => true,
                (RoomState.Results, RoomState.Lobby) => true,
                _ => false
            };
        }
    }
}
