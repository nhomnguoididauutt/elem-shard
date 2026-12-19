using Arena.Session;

namespace Arena.Networking
{
    public readonly struct GuardResult
    {
        public bool Accepted { get; }
        public string ErrorCode { get; }

        private GuardResult(bool accepted, string errorCode)
        {
            Accepted = accepted;
            ErrorCode = errorCode;
        }

        public static GuardResult Ok() => new GuardResult(true, string.Empty);
        public static GuardResult Reject(string errorCode) => new GuardResult(false, errorCode);
    }

    public static class CommandSequenceGuard
    {
        public const string ErrorOutOfOrder = "ERR_CMD_OUT_OF_ORDER";
        public const string ErrorDuplicateK2Cast = "ERR_K2_DUPLICATE_CAST";

        public static GuardResult TryAcceptMovementCommand(PlayerSlot slot, uint sequenceNumber)
        {
            if (slot == null || sequenceNumber == 0u || sequenceNumber <= slot.LastProcessedCommandSeq)
            {
                return GuardResult.Reject(ErrorOutOfOrder);
            }

            slot.LastProcessedCommandSeq = sequenceNumber;
            return GuardResult.Ok();
        }

        public static GuardResult TryAcceptK2Command(PlayerSlot slot, uint k2CommandSeq)
        {
            if (slot == null || k2CommandSeq == 0u || k2CommandSeq <= slot.LastProcessedK2Seq)
            {
                return GuardResult.Reject(ErrorDuplicateK2Cast);
            }

            slot.LastProcessedK2Seq = k2CommandSeq;
            return GuardResult.Ok();
        }
    }
}
