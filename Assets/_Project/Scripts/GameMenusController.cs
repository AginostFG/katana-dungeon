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
    [SerializeField] private Button pauseQuitButton;

    [Header("Panel de Victoria")]
    [SerializeField] private Text victoryStatsText;
    [SerializeField] private Button victoryRestartButton;
    [SerializeField] private Button victoryQuitButton;

    [Header("Panel de Derrota")]
    [SerializeField] private Text defeatStatsText;
    [SerializeField] private Button defeatRestartButton;
    [SerializeField] private Button defeatQuitButton;

    private GameStateManager gameStateManager;

    private void Awake()
    {
        gameStateManager = FindAnyObjectByType<GameStateManager>();
        WireButtons();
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
        BindButton(pauseQuitButton, () => gameStateManager?.QuitGame());

        BindButton(victoryRestartButton, () => gameStateManager?.RestartLevel());
        BindButton(victoryQuitButton, () => gameStateManager?.QuitGame());

        BindButton(defeatRestartButton, () => gameStateManager?.RestartLevel());
        BindButton(defeatQuitButton, () => gameStateManager?.QuitGame());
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

        return
            $"TIEMPO DE COMBATE: {mins:00}:{remSecs:00}\n" +
            $"PARRIES PERFECTOS: {gameStateManager.PerfectParriesCount}\n" +
            $"CONTRAATAQUES: {gameStateManager.CounterAttacksCount}";
    }

    private static void SetActiveSafe(GameObject go, bool active)
    {
        if (go != null && go.activeSelf != active)
            go.SetActive(active);
    }
}
