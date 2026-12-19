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

        public static LanPermissionStatus CheckStatus()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return UnityEngine.Android.Permission.HasUserAuthorizedPermission(LocalNetworkPermission)
                ? LanPermissionStatus.Granted
                : LanPermissionStatus.Denied;
#else
            return LanPermissionStatus.Granted;
#endif
        }

        public static void RequestIfNeeded(Action<LanPermissionStatus> onCompleted)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (UnityEngine.Android.Permission.HasUserAuthorizedPermission(LocalNetworkPermission))
            {
                onCompleted?.Invoke(LanPermissionStatus.Granted);
                return;
            }

            var callbacks = new UnityEngine.Android.PermissionCallbacks();
            callbacks.PermissionGranted += _ => onCompleted?.Invoke(LanPermissionStatus.Granted);
            callbacks.PermissionDenied += _ => onCompleted?.Invoke(LanPermissionStatus.Denied);
            UnityEngine.Android.Permission.RequestUserPermission(LocalNetworkPermission, callbacks);
#else
            onCompleted?.Invoke(LanPermissionStatus.Granted);
#endif
        }
    }
}
