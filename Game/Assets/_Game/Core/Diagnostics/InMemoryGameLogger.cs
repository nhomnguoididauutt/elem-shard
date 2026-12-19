using System;
using System.Collections.Generic;

namespace Arena.Core
{
    public sealed class InMemoryGameLogger : IGameLogger
    {
        public const int DefaultMaxCapacity = 1024;

        private readonly List<LogEntry> _entries;

        public int MaxCapacity { get; }
        public int DroppedCount { get; private set; }
        public IReadOnlyList<LogEntry> Entries => _entries;

        public InMemoryGameLogger(int maxCapacity = DefaultMaxCapacity)
        {
            if (maxCapacity <= 0)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, $"InMemoryGameLogger.MaxCapacity ({maxCapacity}) must be > 0.");
            }

            MaxCapacity = maxCapacity;
            _entries = new List<LogEntry>(Math.Min(maxCapacity, 64));
        }

        public void Log(LogLevel level, string code, string message)
        {
            if (_entries.Count >= MaxCapacity)
            {
                _entries.RemoveAt(0);
                DroppedCount += 1;
            }

            _entries.Add(new LogEntry(level, code ?? string.Empty, message ?? string.Empty, DateTime.UtcNow));
        }

        public void Clear()
        {
            _entries.Clear();
            DroppedCount = 0;
        }
    }
}
