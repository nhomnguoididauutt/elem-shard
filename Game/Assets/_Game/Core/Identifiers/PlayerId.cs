using System;

namespace Arena.Core
{
    public readonly struct PlayerId : IEquatable<PlayerId>
    {
        public static readonly PlayerId Empty = default;

        public Guid Value { get; }
        public bool IsEmpty => Value == Guid.Empty;

        public PlayerId(Guid value)
        {
            if (value == Guid.Empty)
            {
                throw new CoreException(CoreErrorCode.InvalidIdentifier, "PlayerId cannot be empty.");
            }

            Value = value;
        }

        public static PlayerId NewId() => new PlayerId(Guid.NewGuid());

        public static PlayerId Parse(string raw)
        {
            if (!TryParse(raw, out PlayerId parsed))
            {
                throw new CoreException(CoreErrorCode.InvalidIdentifier, $"Invalid PlayerId format: '{raw}'.");
            }

            return parsed;
        }

        public static bool TryParse(string raw, out PlayerId result)
        {
            if (!string.IsNullOrWhiteSpace(raw) && Guid.TryParse(raw, out Guid guid) && guid != Guid.Empty)
            {
                result = new PlayerId(guid);
                return true;
            }

            result = Empty;
            return false;
        }

        public bool Equals(PlayerId other) => Value.Equals(other.Value);
        public override bool Equals(object obj) => obj is PlayerId other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value.ToString("D");

        public static bool operator ==(PlayerId left, PlayerId right) => left.Equals(right);
        public static bool operator !=(PlayerId left, PlayerId right) => !left.Equals(right);
    }
}
