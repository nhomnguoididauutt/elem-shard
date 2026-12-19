using UnityEngine;

namespace Arena.Core.Unity
{
    public sealed class UnityGameLogger : IGameLogger
    {
        public void Log(LogLevel level, string code, string message)
        {
            string formatted = string.IsNullOrEmpty(code) ? message : $"[{code}] {message}";
            switch (level)
            {
                case LogLevel.Warning:
                    Debug.LogWarning(formatted);
                    break;
                case LogLevel.Error:
                    Debug.LogError(formatted);
                    break;
                default:
                    Debug.Log(formatted);
                    break;
            }
        }
    }
}
