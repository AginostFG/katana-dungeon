using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Vista del HUD de combate (Patron Observer / MVC):
/// Muestra vida y barra fantasma del jugador, postura/parry, barra del enemigo activo
/// (vida + telegrafiado/aturdimiento) y aviso contextual de Contraataque.
/// </summary>
public class CombatHUDController : MonoBehaviour
{
    [Header("HUD Jugador (Arriba-Izquierda)")]
    [SerializeField] private RectTransform playerHealthFill;
    [SerializeField] private RectTransform playerHealthGhostFill;
    [SerializeField] private Text playerHealthText;
    [SerializeField] private RectTransform playerPostureFill;
    [SerializeField] private Image playerPostureImage;
    [SerializeField] private Text playerPostureLabel;

    [Header("HUD Enemigo (Arriba-Centro)")]
    [SerializeField] private GameObject enemyPanelRoot;
    [SerializeField] private Text enemyNameText;
    [SerializeField] private RectTransform enemyHealthFill;
    [SerializeField] private RectTransform enemyHealthGhostFill;
    [SerializeField] private Text enemyHealthText;
    [SerializeField] private RectTransform enemyPostureFill;
    [SerializeField] private Image enemyPostureImage;
    [SerializeField] private Text enemyPostureLabel;
    [SerializeField] private Text enemiesRemainingText;

    [Header("Aviso Contextual de Contraataque")]
    [SerializeField] private GameObject counterPromptRoot;
    [SerializeField] private RectTransform counterPromptFill;

    [Header("Colores de Estado")]
    [SerializeField] private Color parryReadyColor = new Color(0.18f, 0.80f, 0.96f, 1f);
    [SerializeField] private Color parryActiveColor = new Color(0.65f, 0.97f, 1.00f, 1f);
    [SerializeField] private Color parryCooldownColor = new Color(0.32f, 0.44f, 0.54f, 1f);
    [SerializeField] private Color counterGoldColor = new Color(1.00f, 0.80f, 0.16f, 1f);
    [SerializeField] private Color telegraphOrangeColor = new Color(1.00f, 0.36f, 0.10f, 1f);

    [Header("Suavizado")]
    [SerializeField] private float ghostDrainSpeed = 0.45f;

    private PlayerHealth playerHealth;
    private PlayerParry playerParry;
    private EnemyHealth[] allEnemies;
    private EnemyHealth trackedEnemyHealth;
    private EnemyAI trackedEnemyAI;
    private GameStateManager gameStateManager;

    private float playerHpRatio = 1f;
    private float playerGhostRatio = 1f;
    private float enemyHpRatio = 1f;
    private float enemyGhostRatio = 1f;

    private void Awake()
    {
        playerHealth = FindAnyObjectByType<PlayerHealth>();
        playerParry = FindAnyObjectByType<PlayerParry>();
        gameStateManager = FindAnyObjectByType<GameStateManager>();
        allEnemies = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        if (playerHealth != null)
            playerHealth.OnHealthChanged += HandlePlayerHealthChanged;

        if (gameStateManager != null)
            gameStateManager.OnEnemiesRemainingChanged += HandleEnemiesRemainingChanged;
    }

    private void OnDisable()
    {
        if (playerHealth != null)
            playerHealth.OnHealthChanged -= HandlePlayerHealthChanged;

        if (gameStateManager != null)
            gameStateManager.OnEnemiesRemainingChanged -= HandleEnemiesRemainingChanged;
    }

    private void Start()
    {
        if (playerHealth != null)
        {
            playerHpRatio = SafeRatio(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            playerGhostRatio = playerHpRatio;
            UpdatePlayerHealthVisuals(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        }

        RefreshTrackedEnemy(forceSnapGhost: true);

        if (gameStateManager != null)
            HandleEnemiesRemainingChanged(gameStateManager.AliveEnemies, gameStateManager.TotalEnemies);

        if (counterPromptRoot != null)
            counterPromptRoot.SetActive(false);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        // Drenado suave de la barra fantasma de daño del jugador
        if (playerGhostRatio > playerHpRatio)
        {
            playerGhostRatio = Mathf.MoveTowards(playerGhostRatio, playerHpRatio, ghostDrainSpeed * dt);
            SetBarFill(playerHealthGhostFill, playerGhostRatio);
        }

        UpdateParryAndCounterVisuals();
        UpdateEnemyHUD(dt);
    }

    private void HandlePlayerHealthChanged(float current, float max)
    {
        playerHpRatio = SafeRatio(current, max);
        if (playerHpRatio > playerGhostRatio)
            playerGhostRatio = playerHpRatio;

        UpdatePlayerHealthVisuals(current, max);
    }

    private void UpdatePlayerHealthVisuals(float current, float max)
    {
        SetBarFill(playerHealthFill, playerHpRatio);
        SetBarFill(playerHealthGhostFill, playerGhostRatio);

        if (playerHealthText != null)
            playerHealthText.text = $"{Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
    }

    private void UpdateParryAndCounterVisuals()
    {
        if (playerParry == null)
            return;

        if (playerParry.HasCounterReady)
        {
            float ratio = playerParry.CounterWindowNormalized;
            SetBarFill(playerPostureFill, ratio);
            if (playerPostureImage != null)
                playerPostureImage.color = counterGoldColor;
            if (playerPostureLabel != null)
                playerPostureLabel.text = "CONTRAATAQUE LISTO";

            if (counterPromptRoot != null && !counterPromptRoot.activeSelf)
                counterPromptRoot.SetActive(true);
            SetBarFill(counterPromptFill, ratio);
        }
        else
        {
            if (counterPromptRoot != null && counterPromptRoot.activeSelf)
                counterPromptRoot.SetActive(false);

            float cdRatio = playerParry.ParryCooldownNormalized;
            bool activeWindow = playerParry.IsParryWindowActive;

            SetBarFill(playerPostureFill, activeWindow ? 1f : cdRatio);

            if (playerPostureImage != null)
            {
                if (activeWindow)
                    playerPostureImage.color = parryActiveColor;
                else if (cdRatio >= 0.99f)
                    playerPostureImage.color = parryReadyColor;
                else
                    playerPostureImage.color = parryCooldownColor;
            }

            if (playerPostureLabel != null)
            {
                if (activeWindow)
                    playerPostureLabel.text = "GUARDIA ACTIVA";
                else if (cdRatio >= 0.99f)
                    playerPostureLabel.text = "PARRY LISTO [CLIC DER.]";
                else
                    playerPostureLabel.text = "RECUPERANDO POSTURA...";
            }
        }
    }

    private void UpdateEnemyHUD(float dt)
    {
        RefreshTrackedEnemy(forceSnapGhost: false);

        if (trackedEnemyHealth == null)
        {
            if (enemyPanelRoot != null && enemyPanelRoot.activeSelf)
                enemyPanelRoot.SetActive(false);
            return;
        }

        if (enemyPanelRoot != null && !enemyPanelRoot.activeSelf)
            enemyPanelRoot.SetActive(true);

        float hpRatio = SafeRatio(trackedEnemyHealth.CurrentHealth, trackedEnemyHealth.MaxHealth);
        enemyHpRatio = hpRatio;
        if (enemyHpRatio > enemyGhostRatio)
            enemyGhostRatio = enemyHpRatio;
        else if (enemyGhostRatio > enemyHpRatio)
            enemyGhostRatio = Mathf.MoveTowards(enemyGhostRatio, enemyHpRatio, ghostDrainSpeed * dt);

        SetBarFill(enemyHealthFill, enemyHpRatio);
        SetBarFill(enemyHealthGhostFill, enemyGhostRatio);

        if (enemyHealthText != null)
            enemyHealthText.text = $"{Mathf.CeilToInt(trackedEnemyHealth.CurrentHealth)} / {Mathf.CeilToInt(trackedEnemyHealth.MaxHealth)}";

        if (trackedEnemyAI != null)
        {
            if (trackedEnemyAI.IsParryStaggered)
            {
                SetBarFill(enemyPostureFill, trackedEnemyAI.ParryStaggerNormalized);
                if (enemyPostureImage != null)
                    enemyPostureImage.color = counterGoldColor;
                if (enemyPostureLabel != null)
                    enemyPostureLabel.text = "POSTURA ROTA — ¡ATURDIDO!";
            }
            else if (trackedEnemyAI.IsTelegraphing)
            {
                SetBarFill(enemyPostureFill, trackedEnemyAI.TelegraphNormalized);
                if (enemyPostureImage != null)
                    enemyPostureImage.color = telegraphOrangeColor;
                if (enemyPostureLabel != null)
                    enemyPostureLabel.text = "¡ATAQUE ENTRANTE! (PREPARA PARRY)";
            }
            else
            {
                SetBarFill(enemyPostureFill, 0f);
                if (enemyPostureLabel != null)
                    enemyPostureLabel.text = "GUARDIA ENEMIGA";
            }
        }
    }

    private void RefreshTrackedEnemy(bool forceSnapGhost)
    {
        if (allEnemies == null || allEnemies.Length == 0)
        {
            trackedEnemyHealth = null;
            trackedEnemyAI = null;
            return;
        }

        // Selecciona automaticamente el enemigo vivo mas cercano al jugador (escala directo al Paso 10!)
        EnemyHealth best = null;
        float bestDistSq = float.MaxValue;
        Vector3 refPos = playerHealth != null ? playerHealth.transform.position : Vector3.zero;

        for (int i = 0; i < allEnemies.Length; i++)
        {
            EnemyHealth eh = allEnemies[i];
            if (eh == null || !eh.gameObject.activeInHierarchy || eh.IsDead)
                continue;

            float dSq = (eh.transform.position - refPos).sqrMagnitude;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = eh;
            }
        }

        if (best != trackedEnemyHealth)
        {
            trackedEnemyHealth = best;
            trackedEnemyAI = best != null ? best.GetComponent<EnemyAI>() : null;

            if (trackedEnemyHealth != null)
            {
                enemyHpRatio = SafeRatio(trackedEnemyHealth.CurrentHealth, trackedEnemyHealth.MaxHealth);
                if (forceSnapGhost || enemyGhostRatio < enemyHpRatio)
                    enemyGhostRatio = enemyHpRatio;

                if (enemyNameText != null)
                    enemyNameText.text = FormatEnemyDisplayName(trackedEnemyHealth.name);
            }
        }
    }

    private void HandleEnemiesRemainingChanged(int alive, int total)
    {
        if (enemiesRemainingText != null)
            enemiesRemainingText.text = $"ENEMIGOS: {alive} / {total}";
    }

    private static string FormatEnemyDisplayName(string rawName)
    {
        if (string.IsNullOrEmpty(rawName))
            return "ENEMIGO";

        if (rawName.Contains("Champion") || rawName.Contains("Campeon"))
            return "CAMPEON ESQUELETO";

        if (rawName.Contains("Skeleton"))
            return "GUERRERO ESQUELETO";

        return rawName.Replace("_", " ").ToUpperInvariant();
    }

    private static float SafeRatio(float current, float max)
    {
        return max > 0.001f ? Mathf.Clamp01(current / max) : 0f;
    }

    private static void SetBarFill(RectTransform fillRect, float normalized)
    {
        if (fillRect == null)
            return;

        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(Mathf.Clamp01(normalized), 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
    }
}
