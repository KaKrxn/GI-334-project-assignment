using UnityEngine;

internal readonly struct PlayerPreferences
{
    private const string VolumeKey = "BeyondTheLastChart.Options.Volume";
    private const string CameraKey = "BeyondTheLastChart.Options.CameraSpeed";
    private const string FullscreenKey = "BeyondTheLastChart.Options.Fullscreen";

    internal readonly float Volume;
    internal readonly float CameraSpeed;
    internal readonly bool Fullscreen;

    internal PlayerPreferences(float volume, float cameraSpeed, bool fullscreen)
    {
        Volume = Mathf.Clamp01(float.IsNaN(volume) ? 1f : volume);
        CameraSpeed = Mathf.Clamp(float.IsNaN(cameraSpeed) ? 1f : cameraSpeed, .5f, 1.5f);
        Fullscreen = fullscreen;
    }

    internal static PlayerPreferences Read() => new PlayerPreferences(
        PlayerPrefs.GetFloat(VolumeKey, 1f),
        PlayerPrefs.GetFloat(CameraKey, 1f),
        PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) != 0);

    internal void Save()
    {
        PlayerPrefs.SetFloat(VolumeKey, Volume);
        PlayerPrefs.SetFloat(CameraKey, CameraSpeed);
        PlayerPrefs.SetInt(FullscreenKey, Fullscreen ? 1 : 0);
        PlayerPrefs.Save();
        Apply();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplySavedPreferences() => Read().Apply();

    private void Apply()
    {
        AudioListener.volume = Volume;
#if !UNITY_EDITOR
        ApplyDisplayMode();
#endif
    }

#if !UNITY_EDITOR
    private void ApplyDisplayMode()
    {
        if (Fullscreen)
        {
            Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
            return;
        }

        // Keep room for the Windows title bar and frame when returning from a full-monitor resolution.
        RectInt workArea = Screen.mainWindowDisplayInfo.workArea;
        Resolution display = Screen.currentResolution;
        int availableWidth = Mathf.Max(1, (workArea.width > 0 ? workArea.width : display.width) - 64);
        int availableHeight = Mathf.Max(1, (workArea.height > 0 ? workArea.height : display.height) - 64);
        if (!Screen.fullScreen && Screen.width <= availableWidth && Screen.height <= availableHeight) return;

        const int windowWidth = 1280;
        const int windowHeight = 720;
        float scale = Mathf.Min(1f, Mathf.Min((float)availableWidth / windowWidth, (float)availableHeight / windowHeight));
        Screen.SetResolution(Mathf.Max(1, Mathf.FloorToInt(windowWidth * scale)),
            Mathf.Max(1, Mathf.FloorToInt(windowHeight * scale)), FullScreenMode.Windowed);
    }
#endif
}
