using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum GameState
{
    Playing,
    Paused,
    Victory,
    Defeat
}

/// <summary>
/// Administra el ciclo de vida de la partida (Jugando, Pausa, Victoria, Derrota y Reinicio),
/// el bloqueo del cursor, el control de camara en menus y las estadisticas de combate.
/// </summary>
public class GameStateManager : MonoBehaviour
{
    [Header("Referencias (Opcional: se autodetectan si estan vacias)")]
    [SerializeField] private HitstopController hitstopController;
    [SerializeField] private CinemachineInputAxisController cameraInputController;
    [SerializeField] private ScreenFader screenFader;
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("Tiempos de Transicion (Segundos Reales)")]
    [Tooltip("Breve espera antes de mostrar Victoria para ver caer al ultimo enemigo.")]
    [SerializeField] private float victoryScreenDelay = 1.0f;
    [Tooltip("Breve espera antes de mostrar Derrota para leer el golpe final.")]
    [SerializeField] private float defeatScreenDelay = 0.65f;

    public static GameStateManager Instance { get; private set; }

    /// <summary>
    /// True cuando el jugador tiene control activo. Devuelve true por defecto en escenas sin GameStateManager.
    /// </summary>
    public static bool IsGameplayActive =>
        Instance == null ||
        (Instance.CurrentState == GameState.Playing && !(Instance.pendingEndState && Instance.scheduledEndState == GameState.Defeat));

    public GameState CurrentState { get; private set; } = GameState.Playing;
    public int TotalEnemies { get; private set; }
    public int AliveEnemies { get; private set; }
    public int PerfectParriesCount { get; private set; }
    public int CounterAttacksCount { get; private set; }
    public int ArrowsDeflectedCount { get; private set; }
    public float CombatElapsedTime { get; private set; }

    public event Action<GameState> OnGameStateChanged;
    public event Action<int, int> OnEnemiesRemainingChanged;

    private PlayerHealth playerHealth;
    private PlayerParry playerParry;
    private WaveManager waveManager;
    private EnemyHealth[] enemies;
    private InputAction pauseAction;
    private InputAction quickRestartAction;

    private bool pendingEndState;
    private GameState scheduledEndState;
    private float endStateTimer;

    private void Awake()
    {
        Instance = this;

        if (hitstopController == null)
            hitstopController = FindAnyObjectByType<HitstopController>();

        if (cameraInputController == null)
            cameraInputController = FindAnyObjectByType<CinemachineInputAxisController>();

        if (screenFader == null)
            screenFader = FindAnyObjectByType<ScreenFader>();

        pauseAction = new InputAction("Pause", InputActionType.Button);
        pauseAction.AddBinding("<Keyboard>/escape");
        pauseAction.AddBinding("<Keyboard>/p");

        quickRestartAction = new InputAction("QuickRestart", InputActionType.Button);
        quickRestartAction.AddBinding("<Keyboard>/r");
    }

    private void OnEnable()
    {
        pauseAction.Enable();
        quickRestartAction.Enable();
        GameSettingsManager.OnSettingsChanged += HandleSettingsChanged;
        BindCombatLifecycle();
    }

    private void OnDisable()
    {
        pauseAction.Disable();
        quickRestartAction.Disable();
        GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
        UnbindCombatLifecycle();

        if (Instance == this)
            Instance = null;
    }

    private void OnDestroy()
    {
        pauseAction.Dispose();
        quickRestartAction.Dispose();
    }

    private void Start()
    {
        CurrentState = GameState.Playing;
        pendingEndState = false;
        CombatElapsedTime = 0f;
        PerfectParriesCount = 0;
        CounterAttacksCount = 0;
        ArrowsDeflectedCount = 0;

        ApplyStateSideEffects(GameState.Playing);
        HandleSettingsChanged();
        OnGameStateChanged?.Invoke(CurrentState);
        OnEnemiesRemainingChanged?.Invoke(AliveEnemies, TotalEnemies);
    }

    private void Update()
    {
        if (CurrentState == GameState.Playing)
        {
            if (!pendingEndState)
                CombatElapsedTime += Time.deltaTime;

            if (pauseAction.WasPressedThisFrame() && !pendingEndState)
            {
                PauseGame();
                return;
            }

            if (pendingEndState)
            {
                endStateTimer -= Time.unscaledDeltaTime;
                if (endStateTimer <= 0f)
                {
                    pendingEndState = false;
                    SetState(scheduledEndState);
                }
            }
        }
        else if (CurrentState == GameState.Paused)
        {
            if (pauseAction.WasPressedThisFrame())
            {
                ResumeGame();
            }
        }
        else if (CurrentState == GameState.Victory || CurrentState == GameState.Defeat)
        {
            if (quickRestartAction.WasPressedThisFrame())
            {
                RestartLevel();
            }
        }
    }

    public void PauseGame()
    {
        if (CurrentState != GameState.Playing || pendingEndState)
            return;

        SetState(GameState.Paused);
    }

    public void ResumeGame()
    {
        if (CurrentState != GameState.Paused)
            return;

        SetState(GameState.Playing);
    }

    public void RestartLevel()
    {
        if (hitstopController != null)
            hitstopController.SetExternalPause(false);

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        Scene activeScene = SceneManager.GetActiveScene();
        if (screenFader != null)
        {
            if (activeScene.buildIndex >= 0)
                screenFader.FadeToScene(activeScene.buildIndex);
            else
                screenFader.FadeToScene(activeScene.name);
        }
        else if (activeScene.buildIndex >= 0)
        {
            SceneManager.LoadScene(activeScene.buildIndex);
        }
        else
        {
            SceneManager.LoadScene(activeScene.name);
        }
    }

    public void ReturnToMainMenu()
    {
        if (hitstopController != null)
            hitstopController.SetExternalPause(false);

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (screenFader != null)
            screenFader.FadeToScene(mainMenuSceneName);
        else
            SceneManager.LoadScene(mainMenuSceneName);
    }

    private void HandleSettingsChanged()
    {
        GameSettingsManager.ApplySensitivityToCamera(cameraInputController);
    }

    public void QuitGame()
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SetState(GameState nextState)
    {
        if (CurrentState == nextState)
            return;

        CurrentState = nextState;
        ApplyStateSideEffects(nextState);
        OnGameStateChanged?.Invoke(CurrentState);
    }

    private void ApplyStateSideEffects(GameState state)
    {
        bool playing = state == GameState.Playing;

        if (hitstopController != null)
        {
            hitstopController.SetExternalPause(!playing);
        }
        else
        {
            Time.timeScale = playing ? 1f : 0f;
        }

        if (cameraInputController != null)
            cameraInputController.enabled = playing;

        Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !playing;
    }

    private void BindCombatLifecycle()
    {
        playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (playerHealth != null)
            playerHealth.OnDied += HandlePlayerDied;

        playerParry = FindAnyObjectByType<PlayerParry>();
        if (playerParry != null)
        {
            playerParry.OnParrySuccess += HandleParrySuccess;
            playerParry.OnCounterConsumed += HandleCounterConsumed;
        }

        ArrowProjectile.OnAnyArrowDeflected += HandleArrowDeflected;

        waveManager = FindAnyObjectByType<WaveManager>();
        if (waveManager != null && waveManager.HasActiveWaves)
        {
            // En escenas con WaveManager, las oleadas gestionan el conteo y la Victoria final
            TotalEnemies = 0;
            AliveEnemies = 0;
            enemies = null;
            return;
        }

        enemies = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
        TotalEnemies = 0;
        AliveEnemies = 0;

        for (int i = 0; i < enemies.Length; i++)
        {
            if (enemies[i] == null || !enemies[i].gameObject.activeInHierarchy)
                continue;

            TotalEnemies++;
            if (!enemies[i].IsDead)
                AliveEnemies++;

            enemies[i].OnDied += HandleEnemyDied;
        }
    }

    private void UnbindCombatLifecycle()
    {
        if (playerHealth != null)
            playerHealth.OnDied -= HandlePlayerDied;

        if (playerParry != null)
        {
            playerParry.OnParrySuccess -= HandleParrySuccess;
            playerParry.OnCounterConsumed -= HandleCounterConsumed;
        }

        ArrowProjectile.OnAnyArrowDeflected -= HandleArrowDeflected;

        if (enemies != null)
        {
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] != null)
                    enemies[i].OnDied -= HandleEnemyDied;
            }
        }
    }

    private void HandleParrySuccess(DamageInfo _)
    {
        PerfectParriesCount++;
    }

    private void HandleCounterConsumed()
    {
        CounterAttacksCount++;
    }

    private void HandleArrowDeflected(Vector3 _)
    {
        ArrowsDeflectedCount++;
    }

    public void NotifyWaveEnemyCounts(int alive, int total)
    {
        AliveEnemies = Mathf.Max(0, alive);
        TotalEnemies = Mathf.Max(0, total);
        OnEnemiesRemainingChanged?.Invoke(AliveEnemies, TotalEnemies);
    }

    public void TriggerVictoryFromWaves()
    {
        if (CurrentState == GameState.Playing && !pendingEndState)
        {
            pendingEndState = true;
            scheduledEndState = GameState.Victory;
            endStateTimer = victoryScreenDelay;
        }
    }

    private void HandlePlayerDied()
    {
        if (CurrentState != GameState.Playing || pendingEndState)
            return;

        pendingEndState = true;
        scheduledEndState = GameState.Defeat;
        endStateTimer = defeatScreenDelay;
    }

    private void HandleEnemyDied()
    {
        AliveEnemies = Mathf.Max(0, AliveEnemies - 1);
        OnEnemiesRemainingChanged?.Invoke(AliveEnemies, TotalEnemies);

        if (TotalEnemies > 0 && AliveEnemies == 0 && CurrentState == GameState.Playing && !pendingEndState)
        {
            pendingEndState = true;
            scheduledEndState = GameState.Victory;
            endStateTimer = victoryScreenDelay;
        }
    }
}
