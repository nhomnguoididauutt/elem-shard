using System;

namespace Arena.Core
{
    public sealed class CoreException : Exception
    {
        public CoreErrorCode ErrorCode { get; }
        public string Code { get; }

        public CoreException(CoreErrorCode errorCode, string message)
            : base($"[{errorCode.ToCodeString()}] {message}")
        {
            ErrorCode = errorCode;
            Code = errorCode.ToCodeString();
        }
    }
}
