using System;

namespace Arena.Core
{
    public readonly struct MatchId : IEquatable<MatchId>
    {
        public static readonly MatchId Empty = default;

        public Guid Value { get; }
        public bool IsEmpty => Value == Guid.Empty;

        public MatchId(Guid value)
        {
            if (value == Guid.Empty)
            {
                throw new CoreException(CoreErrorCode.InvalidIdentifier, "MatchId cannot be empty.");
            }

            Value = value;
        }

        public static MatchId NewId() => new MatchId(Guid.NewGuid());

        public static MatchId Parse(string raw)
        {
            if (!TryParse(raw, out MatchId parsed))
            {
                throw new CoreException(CoreErrorCode.InvalidIdentifier, $"Invalid MatchId format: '{raw}'.");
            }

            return parsed;
        }

        public static bool TryParse(string raw, out MatchId result)
        {
            if (!string.IsNullOrWhiteSpace(raw) && Guid.TryParse(raw, out Guid guid) && guid != Guid.Empty)
            {
                result = new MatchId(guid);
                return true;
            }

            result = Empty;
            return false;
        }

        public bool Equals(MatchId other) => Value.Equals(other.Value);
        public override bool Equals(object obj) => obj is MatchId other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value.ToString("D");

        public static bool operator ==(MatchId left, MatchId right) => left.Equals(right);
        public static bool operator !=(MatchId left, MatchId right) => !left.Equals(right);
    }
}
