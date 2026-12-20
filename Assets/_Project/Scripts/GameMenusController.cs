using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Vista de los paneles de estado del juego (Pausa, Victoria y Derrota).
/// Escucha GameStateManager y delega todas las acciones de botones sin mezclar logica de juego.
/// </summary>
public class GameMenusController : MonoBehaviour
{
    [Header("Paneles Principales")]
    [SerializeField] private GameObject hudRoot;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject victoryPanel;
    [SerializeField] private GameObject defeatPanel;

    [Header("Botones de Pausa")]
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button pauseRestartButton;
    [SerializeField] private Button pauseMainMenuButton;
    [SerializeField] private Button pauseQuitButton;

    [Header("Opciones Rapidas en Pausa")]
    [SerializeField] private Slider masterVolumeSlider;
    [SerializeField] private Text masterVolumeValueText;
    [SerializeField] private Slider musicVolumeSlider;
    [SerializeField] private Text musicVolumeValueText;
    [SerializeField] private Slider sensitivitySlider;
    [SerializeField] private Text sensitivityValueText;

    [Header("Panel de Victoria")]
    [SerializeField] private Text victoryStatsText;
    [SerializeField] private Button victoryRestartButton;
    [SerializeField] private Button victoryMainMenuButton;
    [SerializeField] private Button victoryQuitButton;

    [Header("Panel de Derrota")]
    [SerializeField] private Text defeatStatsText;
    [SerializeField] private Button defeatRestartButton;
    [SerializeField] private Button defeatMainMenuButton;
    [SerializeField] private Button defeatQuitButton;

    private GameStateManager gameStateManager;

    private void Awake()
    {
        gameStateManager = FindAnyObjectByType<GameStateManager>();
        WireButtons();
        WireSettingsSliders();
    }

    private void OnEnable()
    {
        if (gameStateManager == null)
            gameStateManager = FindAnyObjectByType<GameStateManager>();

        if (gameStateManager != null)
            gameStateManager.OnGameStateChanged += HandleGameStateChanged;
    }

    private void OnDisable()
    {
        if (gameStateManager != null)
            gameStateManager.OnGameStateChanged -= HandleGameStateChanged;
    }

    private void Start()
    {
        GameState initial = gameStateManager != null ? gameStateManager.CurrentState : GameState.Playing;
        HandleGameStateChanged(initial);
    }

    private void WireButtons()
    {
        BindButton(resumeButton, () => gameStateManager?.ResumeGame());
        BindButton(pauseRestartButton, () => gameStateManager?.RestartLevel());
        BindButton(pauseMainMenuButton, () => gameStateManager?.ReturnToMainMenu());
        BindButton(pauseQuitButton, () => gameStateManager?.QuitGame());

        BindButton(victoryRestartButton, () => gameStateManager?.RestartLevel());
        BindButton(victoryMainMenuButton, () => gameStateManager?.ReturnToMainMenu());
        BindButton(victoryQuitButton, () => gameStateManager?.QuitGame());

        BindButton(defeatRestartButton, () => gameStateManager?.RestartLevel());
        BindButton(defeatMainMenuButton, () => gameStateManager?.ReturnToMainMenu());
        BindButton(defeatQuitButton, () => gameStateManager?.QuitGame());
    }

    private void WireSettingsSliders()
    {
        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.minValue = 0f;
            masterVolumeSlider.maxValue = 1f;
            masterVolumeSlider.onValueChanged.RemoveAllListeners();
            masterVolumeSlider.onValueChanged.AddListener(v =>
            {
                GameSettingsManager.MasterVolume = v;
                UpdateSettingsLabels();
            });
        }

        if (musicVolumeSlider != null)
        {
            musicVolumeSlider.minValue = 0f;
            musicVolumeSlider.maxValue = 1f;
            musicVolumeSlider.onValueChanged.RemoveAllListeners();
            musicVolumeSlider.onValueChanged.AddListener(v =>
            {
                GameSettingsManager.MusicVolume = v;
                UpdateSettingsLabels();
            });
        }

        if (sensitivitySlider != null)
        {
            sensitivitySlider.minValue = 0.25f;
            sensitivitySlider.maxValue = 2.50f;
            sensitivitySlider.onValueChanged.RemoveAllListeners();
            sensitivitySlider.onValueChanged.AddListener(v =>
            {
                GameSettingsManager.MouseSensitivity = v;
                UpdateSettingsLabels();
            });
        }

        RefreshSettingsSliders();
    }

    private void RefreshSettingsSliders()
    {
        if (masterVolumeSlider != null) masterVolumeSlider.SetValueWithoutNotify(GameSettingsManager.MasterVolume);
        if (musicVolumeSlider != null) musicVolumeSlider.SetValueWithoutNotify(GameSettingsManager.MusicVolume);
        if (sensitivitySlider != null) sensitivitySlider.SetValueWithoutNotify(GameSettingsManager.MouseSensitivity);
        UpdateSettingsLabels();
    }

    private void UpdateSettingsLabels()
    {
        if (masterVolumeValueText != null)
            masterVolumeValueText.text = $"{Mathf.RoundToInt(GameSettingsManager.MasterVolume * 100f)}%";

        if (musicVolumeValueText != null)
            musicVolumeValueText.text = $"{Mathf.RoundToInt(GameSettingsManager.MusicVolume * 100f)}%";

        if (sensitivityValueText != null)
            sensitivityValueText.text = $"{GameSettingsManager.MouseSensitivity:0.00}x";
    }

    private static void BindButton(Button btn, UnityEngine.Events.UnityAction action)
    {
        if (btn == null)
            return;

        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(action);
    }

    private void HandleGameStateChanged(GameState state)
    {
        SetActiveSafe(hudRoot, state == GameState.Playing);
        SetActiveSafe(pausePanel, state == GameState.Paused);
        SetActiveSafe(victoryPanel, state == GameState.Victory);
        SetActiveSafe(defeatPanel, state == GameState.Defeat);

        if (state == GameState.Paused)
            RefreshSettingsSliders();

        if (state == GameState.Victory && victoryStatsText != null)
            victoryStatsText.text = BuildStatsSummary();

        if (state == GameState.Defeat && defeatStatsText != null)
            defeatStatsText.text = BuildStatsSummary();
    }

    private string BuildStatsSummary()
    {
        if (gameStateManager == null)
            return string.Empty;

        int secs = Mathf.FloorToInt(gameStateManager.CombatElapsedTime);
        int mins = secs / 60;
        int remSecs = secs % 60;

        string extra = gameStateManager.ArrowsDeflectedCount > 0
            ? $"\nFLECHAS DESVIADAS: {gameStateManager.ArrowsDeflectedCount}"
            : string.Empty;

        return
            $"TIEMPO DE COMBATE: {mins:00}:{remSecs:00}\n" +
            $"PARRIES PERFECTOS: {gameStateManager.PerfectParriesCount}\n" +
            $"CONTRAATAQUES: {gameStateManager.CounterAttacksCount}{extra}";
    }

    private static void SetActiveSafe(GameObject go, bool active)
    {
        if (go != null && go.activeSelf != active)
            go.SetActive(active);
    }
}
