using System;

namespace Arena.Core
{
    public readonly struct EntityId : IEquatable<EntityId>, IComparable<EntityId>
    {
        public static readonly EntityId None = new EntityId(0u);

        public uint Value { get; }
        public bool IsValid => Value > 0u;

        public EntityId(uint value)
        {
            Value = value;
        }

        public bool Equals(EntityId other) => Value == other.Value;
        public int CompareTo(EntityId other) => Value.CompareTo(other.Value);
        public override bool Equals(object obj) => obj is EntityId other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value.ToString();

        public static bool operator ==(EntityId left, EntityId right) => left.Equals(right);
        public static bool operator !=(EntityId left, EntityId right) => !left.Equals(right);
        public static bool operator <(EntityId left, EntityId right) => left.Value < right.Value;
        public static bool operator >(EntityId left, EntityId right) => left.Value > right.Value;
    }

    public sealed class EntityIdGenerator
    {
        private readonly object _syncRoot = new object();
        private uint _current;

        public EntityIdGenerator(uint startingValue = 0u)
        {
            _current = startingValue;
        }

        public EntityId Next()
        {
            lock (_syncRoot)
            {
                if (_current == uint.MaxValue)
                {
                    throw new CoreException(CoreErrorCode.EntityIdOverflow, "EntityId counter reached uint.MaxValue.");
                }

                _current += 1u;
                return new EntityId(_current);
            }
        }

        public void Reset()
        {
            lock (_syncRoot)
            {
                _current = 0u;
            }
        }
    }
}
