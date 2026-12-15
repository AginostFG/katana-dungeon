using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Controlador del Menu Principal (Jugar, Opciones con sliders persistentes y Salir).
/// </summary>
public class MainMenuController : MonoBehaviour
{
    [Header("Escena de Juego")]
    [SerializeField] private string gameplaySceneName = "Arena_Mazmorra";
    [SerializeField] private ScreenFader screenFader;

    [Header("Botones Principales")]
    [SerializeField] private Button playButton;
    [SerializeField] private Button optionsButton;
    [SerializeField] private Button quitButton;

    [Header("Panel de Opciones")]
    [SerializeField] private GameObject optionsPanel;
    [SerializeField] private Button closeOptionsButton;
    [SerializeField] private Slider masterVolumeSlider;
    [SerializeField] private Text masterVolumeValueText;
    [SerializeField] private Slider musicVolumeSlider;
    [SerializeField] private Text musicVolumeValueText;
    [SerializeField] private Slider sensitivitySlider;
    [SerializeField] private Text sensitivityValueText;

    private void Awake()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (screenFader == null)
            screenFader = FindAnyObjectByType<ScreenFader>();

        WireButtons();
        WireSliders();
    }

    private void Start()
    {
        if (optionsPanel != null)
            optionsPanel.SetActive(false);

        RefreshSlidersFromSettings();
    }

    private void WireButtons()
    {
        if (playButton != null)
        {
            playButton.onClick.RemoveAllListeners();
            playButton.onClick.AddListener(StartGame);
        }

        if (optionsButton != null)
        {
            optionsButton.onClick.RemoveAllListeners();
            optionsButton.onClick.AddListener(ToggleOptions);
        }

        if (closeOptionsButton != null)
        {
            closeOptionsButton.onClick.RemoveAllListeners();
            closeOptionsButton.onClick.AddListener(() =>
            {
                if (optionsPanel != null) optionsPanel.SetActive(false);
            });
        }

        if (quitButton != null)
        {
            quitButton.onClick.RemoveAllListeners();
            quitButton.onClick.AddListener(QuitGame);
        }
    }

    private void WireSliders()
    {
        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.minValue = 0f;
            masterVolumeSlider.maxValue = 1f;
            masterVolumeSlider.onValueChanged.RemoveAllListeners();
            masterVolumeSlider.onValueChanged.AddListener(val =>
            {
                GameSettingsManager.MasterVolume = val;
                UpdateLabels();
            });
        }

        if (musicVolumeSlider != null)
        {
            musicVolumeSlider.minValue = 0f;
            musicVolumeSlider.maxValue = 1f;
            musicVolumeSlider.onValueChanged.RemoveAllListeners();
            musicVolumeSlider.onValueChanged.AddListener(val =>
            {
                GameSettingsManager.MusicVolume = val;
                UpdateLabels();
            });
        }

        if (sensitivitySlider != null)
        {
            sensitivitySlider.minValue = 0.25f;
            sensitivitySlider.maxValue = 2.50f;
            sensitivitySlider.onValueChanged.RemoveAllListeners();
            sensitivitySlider.onValueChanged.AddListener(val =>
            {
                GameSettingsManager.MouseSensitivity = val;
                UpdateLabels();
            });
        }
    }

    private void RefreshSlidersFromSettings()
    {
        if (masterVolumeSlider != null) masterVolumeSlider.SetValueWithoutNotify(GameSettingsManager.MasterVolume);
        if (musicVolumeSlider != null) musicVolumeSlider.SetValueWithoutNotify(GameSettingsManager.MusicVolume);
        if (sensitivitySlider != null) sensitivitySlider.SetValueWithoutNotify(GameSettingsManager.MouseSensitivity);
        UpdateLabels();
    }

    private void UpdateLabels()
    {
        if (masterVolumeValueText != null)
            masterVolumeValueText.text = $"{Mathf.RoundToInt(GameSettingsManager.MasterVolume * 100f)}%";

        if (musicVolumeValueText != null)
            musicVolumeValueText.text = $"{Mathf.RoundToInt(GameSettingsManager.MusicVolume * 100f)}%";

        if (sensitivityValueText != null)
            sensitivityValueText.text = $"{GameSettingsManager.MouseSensitivity:0.00}x";
    }

    private void StartGame()
    {
        if (screenFader != null)
            screenFader.FadeToScene(gameplaySceneName);
        else
            SceneManager.LoadScene(gameplaySceneName);
    }

    private void ToggleOptions()
    {
        if (optionsPanel == null)
            return;

        bool show = !optionsPanel.activeSelf;
        optionsPanel.SetActive(show);
        if (show)
            RefreshSlidersFromSettings();
    }

    private void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
