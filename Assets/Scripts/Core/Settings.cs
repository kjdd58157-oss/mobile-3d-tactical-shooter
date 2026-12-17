using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class Settings
{
    public static float Sensitivity { get => PlayerPrefs.GetFloat("sens", 1f); set => PlayerPrefs.SetFloat("sens", value); }
    public static float AdsSensitivity { get => PlayerPrefs.GetFloat("adsSens", 0.8f); set => PlayerPrefs.SetFloat("adsSens", value); }
    public static int Quality { get => PlayerPrefs.GetInt("quality", 2); set => PlayerPrefs.SetInt("quality", value); }
    public static int Fps { get => PlayerPrefs.GetInt("fps", 120); set => PlayerPrefs.SetInt("fps", value); }
    public static bool AimAssist { get => PlayerPrefs.GetInt("aimAssist", 1) == 1; set => PlayerPrefs.SetInt("aimAssist", value ? 1 : 0); }
    public static int Weapon { get => PlayerPrefs.GetInt("weapon", 0); set => PlayerPrefs.SetInt("weapon", value); }
    public static int TotalKills { get => PlayerPrefs.GetInt("totalKills", 0); set => PlayerPrefs.SetInt("totalKills", value); }
    public static int Wins { get => PlayerPrefs.GetInt("wins", 0); set => PlayerPrefs.SetInt("wins", value); }

    public static readonly string[] QualityNames = { "DÜŞÜK", "ORTA", "YÜKSEK" };

    public static void Apply()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = Fps;
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null)
        {
            int q = Mathf.Clamp(Quality, 0, 2);
            urp.renderScale = q == 0 ? 0.72f : q == 1 ? 0.86f : 1f;
            urp.msaaSampleCount = q == 2 ? 4 : q == 1 ? 2 : 1;
            urp.shadowDistance = q == 0 ? 60f : 80f;
            urp.shadowCascadeCount = q == 2 ? 2 : 1;
        }
    }
}

public static class Bootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        Screen.orientation = ScreenOrientation.AutoRotation;
        Screen.autorotateToPortrait = false;
        Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Input.multiTouchEnabled = true;
        Settings.Apply();
    }
}
