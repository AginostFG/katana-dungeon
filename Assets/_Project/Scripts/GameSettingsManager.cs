using System;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Almacen central de preferencias del jugador persistidas con PlayerPrefs
/// (Volumen General, Volumen Musica y Sensibilidad de Raton).
/// </summary>
public static class GameSettingsManager
{
    private const string KeyMasterVol = "KD_MasterVolume";
    private const string KeyMusicVol = "KD_MusicVolume";
    private const string KeyMouseSens = "KD_MouseSensitivity";

    public const float DefaultMasterVolume = 0.85f;
    public const float DefaultMusicVolume = 0.50f;
    public const float DefaultMouseSensitivity = 1.00f;

    public static event Action OnSettingsChanged;

    private static bool loaded;
    private static float masterVolume = DefaultMasterVolume;
    private static float musicVolume = DefaultMusicVolume;
    private static float mouseSensitivity = DefaultMouseSensitivity;

    public static float MasterVolume
    {
        get
        {
            EnsureLoaded();
            return masterVolume;
        }
        set
        {
            EnsureLoaded();
            masterVolume = Mathf.Clamp01(value);
            AudioListener.volume = masterVolume;
            PlayerPrefs.SetFloat(KeyMasterVol, masterVolume);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }
    }

    public static float MusicVolume
    {
        get
        {
            EnsureLoaded();
            return musicVolume;
        }
        set
        {
            EnsureLoaded();
            musicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(KeyMusicVol, musicVolume);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }
    }

    public static float MouseSensitivity
    {
        get
        {
            EnsureLoaded();
            return mouseSensitivity;
        }
        set
        {
            EnsureLoaded();
            mouseSensitivity = Mathf.Clamp(value, 0.25f, 2.50f);
            PlayerPrefs.SetFloat(KeyMouseSens, mouseSensitivity);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitializeOnLaunch()
    {
        loaded = false;
        EnsureLoaded();
        AudioListener.volume = masterVolume;
    }

    private static void EnsureLoaded()
    {
        if (loaded)
            return;

        masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMasterVol, DefaultMasterVolume));
        musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusicVol, DefaultMusicVolume));
        mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(KeyMouseSens, DefaultMouseSensitivity), 0.25f, 2.50f);
        loaded = true;
    }

    /// <summary>
    /// Aplica la sensibilidad de raton actual directamente a los ejes de Cinemachine 3.
    /// </summary>
    public static void ApplySensitivityToCamera(CinemachineInputAxisController camInput)
    {
        if (camInput == null || camInput.Controllers == null)
            return;

        EnsureLoaded();
        for (int i = 0; i < camInput.Controllers.Count; i++)
        {
            var ctrl = camInput.Controllers[i];
            if (ctrl == null || ctrl.Input == null)
                continue;

            if (ctrl.Name == "Look Orbit X")
                ctrl.Input.Gain = mouseSensitivity;
            else if (ctrl.Name == "Look Orbit Y")
                ctrl.Input.Gain = -mouseSensitivity;
        }
    }
}
