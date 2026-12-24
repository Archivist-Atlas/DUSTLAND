using UnityEngine;

namespace Dustland.Core
{
    public enum TargetPlatformCategory
    {
        Android,
        iOS,
        WindowsDesktop,
        OtherDesktop
    }

    /// <summary>
    /// Centralizes cross-platform detection, orientation enforcement, frame-rate targets,
    /// and quality tier selection for Android (initial target), iOS, and Windows PC.
    /// </summary>
    public static class PlatformService
    {
        public static TargetPlatformCategory CurrentPlatform
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return TargetPlatformCategory.Android;
#elif UNITY_IOS && !UNITY_EDITOR
                return TargetPlatformCategory.iOS;
#elif UNITY_STANDALONE_WIN
                return TargetPlatformCategory.WindowsDesktop;
#else
                return TargetPlatformCategory.WindowsDesktop;
#endif
            }
        }

        public static bool IsMobile =>
            CurrentPlatform == TargetPlatformCategory.Android ||
            CurrentPlatform == TargetPlatformCategory.iOS;

        public static bool SupportsGyroscope =>
            SystemInfo.supportsGyroscope || IsMobile;

        public static void ApplyPlatformDefaults(GameSettingsSO settings)
        {
            if (IsMobile)
            {
                Screen.orientation = ScreenOrientation.AutoRotation;
                Screen.autorotateToPortrait = false;
                Screen.autorotateToPortraitUpsideDown = false;
                Screen.autorotateToLandscapeLeft = true;
                Screen.autorotateToLandscapeRight = true;
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
                Application.targetFrameRate = settings != null ? settings.mobileTargetFps : 60;
            }
            else
            {
                Application.targetFrameRate = settings != null ? settings.desktopTargetFps : 120;
            }
        }
    }
}
