using System;

namespace Arena.Core
{
    public enum LogLevel
    {
        Info = 0,
        Warning = 1,
        Error = 2
    }

    public readonly struct LogEntry
    {
        public LogLevel Level { get; }
        public string Code { get; }
        public string Message { get; }
        public DateTime TimestampUtc { get; }

        public LogEntry(LogLevel level, string code, string message, DateTime timestampUtc)
        {
            Level = level;
            Code = code;
            Message = message;
            TimestampUtc = timestampUtc;
        }
    }

    public interface IGameLogger
    {
        void Log(LogLevel level, string code, string message);
    }
}
