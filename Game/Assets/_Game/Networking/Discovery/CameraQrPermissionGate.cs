using System;

namespace Arena.Networking
{
    public interface ICameraPermissionProvider
    {
        bool HasCameraPermission();
        bool HasCameraDevice();
        void RequestCameraPermission();
    }

    public sealed class CameraQrScannerGate
    {
        private readonly ICameraPermissionProvider _provider;

        public bool IsScanning { get; private set; }
        public bool FallbackToManualOrPaste { get; private set; }
        public string LastErrorCode { get; private set; } = string.Empty;

        public CameraQrScannerGate(ICameraPermissionProvider provider)
        {
            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        public bool TryBeginScan(out string errorCode)
        {
            if (!_provider.HasCameraPermission())
            {
                _provider.RequestCameraPermission();
                IsScanning = false;
                FallbackToManualOrPaste = true;
                LastErrorCode = RoomQrPayloadCodec.ErrorCameraPermissionDenied;
                errorCode = LastErrorCode;
                return false;
            }

            if (!_provider.HasCameraDevice())
            {
                IsScanning = false;
                FallbackToManualOrPaste = true;
                LastErrorCode = RoomQrPayloadCodec.ErrorCameraPermissionDenied;
                errorCode = LastErrorCode;
                return false;
            }

            IsScanning = true;
            FallbackToManualOrPaste = false;
            LastErrorCode = string.Empty;
            errorCode = string.Empty;
            return true;
        }

        public void StopScan()
        {
            IsScanning = false;
        }

        public bool ProcessGrayscaleFrame(byte[] luma, int width, int height, string expectedProtocolVersion, out RoomQrParseResult parseResult)
        {
            parseResult = RoomQrParseResult.Fail(RoomQrPayloadCodec.ErrorQrMalformed);
            if (!IsScanning)
            {
                return false;
            }

            if (!QrMatrixDecoder.TryDecodeGrayscale(luma, width, height, out string raw))
            {
                return false;
            }

            parseResult = RoomQrPayloadCodec.TryParse(raw, expectedProtocolVersion);
            if (parseResult.Success)
            {
                IsScanning = false;
                LastErrorCode = string.Empty;
                return true;
            }

            LastErrorCode = parseResult.ErrorCode;
            return false;
        }
    }
}
