using System;

namespace Arena.Networking.Unity
{
    public enum LanPermissionStatus
    {
        Granted = 0,
        Pending = 1,
        Denied = 2
    }

    public static class AndroidLanPermissionHelper
    {
        public const string LocalNetworkPermission = "android.permission.ACCESS_LOCAL_NETWORK";
        public const int LocalNetworkPermissionMinApiLevel = 37;

#if UNITY_ANDROID && !UNITY_EDITOR
        private static bool _wasDenied;
#endif

        public static bool RequiresLocalNetworkRuntimePermission(int androidSdkInt)
        {
            return androidSdkInt >= LocalNetworkPermissionMinApiLevel;
        }

        public static LanPermissionStatus EvaluatePermissionStatus(
            bool isAndroidRuntime,
            int androidSdkInt,
            bool hasSystemPermission,
            bool wasDenied = false)
        {
            if (!isAndroidRuntime || !RequiresLocalNetworkRuntimePermission(androidSdkInt))
            {
                return LanPermissionStatus.Granted;
            }

            if (hasSystemPermission)
            {
                return LanPermissionStatus.Granted;
            }

            return wasDenied ? LanPermissionStatus.Denied : LanPermissionStatus.Pending;
        }

        public static int GetAndroidSdkInt()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var versionClass = new UnityEngine.AndroidJavaClass("android.os.Build$VERSION");
                return versionClass.GetStatic<int>("SDK_INT");
            }
            catch (Exception)
            {
                return 0;
            }
#else
            return 0;
#endif
        }

        public static LanPermissionStatus CheckStatus()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            int sdkInt = GetAndroidSdkInt();
            if (!RequiresLocalNetworkRuntimePermission(sdkInt))
            {
                _wasDenied = false;
                return LanPermissionStatus.Granted;
            }

            bool hasPerm = UnityEngine.Android.Permission.HasUserAuthorizedPermission(LocalNetworkPermission);
            if (hasPerm)
            {
                _wasDenied = false;
            }

            return EvaluatePermissionStatus(true, sdkInt, hasPerm, _wasDenied);
#else
            return LanPermissionStatus.Granted;
#endif
        }

        public static void RequestIfNeeded(Action<LanPermissionStatus> onCompleted)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            int sdkInt = GetAndroidSdkInt();
            if (!RequiresLocalNetworkRuntimePermission(sdkInt))
            {
                _wasDenied = false;
                onCompleted?.Invoke(LanPermissionStatus.Granted);
                return;
            }

            if (UnityEngine.Android.Permission.HasUserAuthorizedPermission(LocalNetworkPermission))
            {
                _wasDenied = false;
                onCompleted?.Invoke(LanPermissionStatus.Granted);
                return;
            }

            var callbacks = new UnityEngine.Android.PermissionCallbacks();
            callbacks.PermissionGranted += _ =>
            {
                _wasDenied = false;
                onCompleted?.Invoke(LanPermissionStatus.Granted);
            };
            callbacks.PermissionDenied += _ =>
            {
                _wasDenied = true;
                onCompleted?.Invoke(LanPermissionStatus.Denied);
            };
            UnityEngine.Android.Permission.RequestUserPermission(LocalNetworkPermission, callbacks);
#else
            onCompleted?.Invoke(LanPermissionStatus.Granted);
#endif
        }
    }
}
