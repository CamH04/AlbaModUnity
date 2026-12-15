using UnityEngine;

public static class GameSettings
{
    public const string MasterVolumeKey = "AlbaMod_MasterVolume";
    public const string MusicVolumeKey = "AlbaMod_MusicVolume";
    public const string GunVolumeKey = "AlbaMod_GunVolume";
    public const string MouseSensitivityKey = "AlbaMod_MouseSensitivity";

    public const float DefaultMasterVolume = 1f;
    public const float DefaultMusicVolume = 0.5f;
    public const float DefaultGunVolume = 1f;
    public const float DefaultMouseSensitivity = 1f;

    public static float MasterVolume { get; private set; } = DefaultMasterVolume;
    public static float MusicVolume { get; private set; } = DefaultMusicVolume;
    public static float GunVolume { get; private set; } = DefaultGunVolume;
    public static float MouseSensitivity { get; private set; } = DefaultMouseSensitivity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        Load();
        ApplyAll();
    }

    public static void Load()
    {
        MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, DefaultMasterVolume));
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, DefaultMusicVolume));
        GunVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(GunVolumeKey, DefaultGunVolume));
        // Sensitivity is a multiplier (0.1x .. 3x) so players can tune without breaking defaults.
        MouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(MouseSensitivityKey, DefaultMouseSensitivity), 0.1f, 3f);
    }

    public static void ApplyAll()
    {
        ApplyMasterVolume();
        ApplyMusicVolume();
    }

    public static void SetMasterVolume(float value)
    {
        MasterVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MasterVolumeKey, MasterVolume);
        PlayerPrefs.Save();
        ApplyMasterVolume();
    }

    public static void SetMusicVolume(float value)
    {
        MusicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MusicVolumeKey, MusicVolume);
        PlayerPrefs.Save();
        ApplyMusicVolume();
    }

    // Called by legacy UI/code paths that change music volume directly (e.g. PauseMenu slider).
    public static void SyncMusicVolume(float value)
    {
        MusicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MusicVolumeKey, MusicVolume);
        PlayerPrefs.Save();
        // Do not call back into MusicPlayer here; the caller is already applying it.
    }

    public static void SetGunVolume(float value)
    {
        GunVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(GunVolumeKey, GunVolume);
        PlayerPrefs.Save();
    }

    public static void SetMouseSensitivity(float value)
    {
        MouseSensitivity = Mathf.Clamp(value, 0.1f, 3f);
        PlayerPrefs.SetFloat(MouseSensitivityKey, MouseSensitivity);
        PlayerPrefs.Save();
    }

    public static void ResetToDefaults()
    {
        SetMasterVolume(DefaultMasterVolume);
        SetMusicVolume(DefaultMusicVolume);
        SetGunVolume(DefaultGunVolume);
        SetMouseSensitivity(DefaultMouseSensitivity);
    }

    private static void ApplyMasterVolume()
    {
        AudioListener.volume = MasterVolume;
    }

    private static void ApplyMusicVolume()
    {
        if (MusicPlayer.Instance != null)
            MusicPlayer.Instance.SetVolume(MusicVolume);
    }
}
