using UnityEngine;

/// Applies the mobile frame budget before the first scene loads.
/// Mobile Low targets 30 FPS; the original Mobile preset targets 60 FPS.
/// Startup leaves the Editor and desktop players unchanged.
public static class FrameRateSetup
{
    public const int MobileTargetFps = 60;
    public const int LowPowerTargetFps = 30;
    public const string LowPowerQualityName = "Mobile Low";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Apply()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        ApplyForCurrentQuality();
#endif
    }

    /// Call after changing quality at runtime to update its frame-rate budget too.
    public static void ApplyForCurrentQuality()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = QualitySettings.names[QualitySettings.GetQualityLevel()] == LowPowerQualityName
            ? LowPowerTargetFps
            : MobileTargetFps;
    }
}
