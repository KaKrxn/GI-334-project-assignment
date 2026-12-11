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
        Screen.fullScreen = Fullscreen;
#endif
    }
}
