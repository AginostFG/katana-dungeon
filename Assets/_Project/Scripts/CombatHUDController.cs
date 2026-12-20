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
    [Header("Slot de Curacion (Abajo-Izquierda)")]
    [SerializeField] private Text flasksText;
    [SerializeField] private Image flaskAccentBorder;
    [SerializeField] private Image flaskLiquidImage;
    [SerializeField] private RectTransform flaskCooldownOverlay;
    [SerializeField] private Text flaskCooldownText;
    [SerializeField] private Text flaskStatusLabel;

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

    [Header("Reticula de Lock-On")]
    [SerializeField] private RectTransform lockOnReticleRect;
    [SerializeField] private Image lockOnReticleImage;

    [Header("Aviso Contextual de Contraataque")]
    [SerializeField] private GameObject counterPromptRoot;
    [SerializeField] private RectTransform counterPromptFill;

    [Header("Banner de Oleadas (Opcional)")]
    [SerializeField] private GameObject waveBannerRoot;
    [SerializeField] private Text waveBannerTitleText;
    [SerializeField] private Text waveBannerSubtitleText;
    [SerializeField] private float waveBannerDuration = 2.8f;

    [Header("Colores de Estado")]
    [SerializeField] private Color parryReadyColor = new Color(0.18f, 0.80f, 0.96f, 1f);
    [SerializeField] private Color parryActiveColor = new Color(0.65f, 0.97f, 1.00f, 1f);
    [SerializeField] private Color parryCooldownColor = new Color(0.32f, 0.44f, 0.54f, 1f);
    [SerializeField] private Color counterGoldColor = new Color(1.00f, 0.80f, 0.16f, 1f);
    [SerializeField] private Color telegraphOrangeColor = new Color(1.00f, 0.36f, 0.10f, 1f);
    [SerializeField] private Color unparryableRedColor = new Color(1.00f, 0.10f, 0.18f, 1f);
    [SerializeField] private Color postureAmberColor = new Color(0.96f, 0.62f, 0.14f, 1f);
    [SerializeField] private Color flaskAvailableColor = new Color(0.28f, 0.92f, 0.58f, 1f);
    [SerializeField] private Color flaskEmptyColor = new Color(0.48f, 0.52f, 0.58f, 1f);

    [Header("Suavizado")]
    [SerializeField] private float ghostDrainSpeed = 0.45f;

    private PlayerHealth playerHealth;
    private PlayerParry playerParry;
    private PlayerHealing playerHealing;
    private PlayerLockOn playerLockOn;
    private Camera mainCam;
    private EnemyHealth[] allEnemies;
    private EnemyHealth trackedEnemyHealth;
    private ICombatEnemyHUD trackedEnemyHUD;
    private GameStateManager gameStateManager;
    private WaveManager waveManager;
    private float waveBannerTimer;

    private float playerHpRatio = 1f;
    private float playerGhostRatio = 1f;
    private float enemyHpRatio = 1f;
    private float enemyGhostRatio = 1f;

    private void Awake()
    {
        playerHealth = FindAnyObjectByType<PlayerHealth>();
        playerParry = FindAnyObjectByType<PlayerParry>();
        playerHealing = FindAnyObjectByType<PlayerHealing>();
        playerLockOn = FindAnyObjectByType<PlayerLockOn>();
        mainCam = Camera.main;
        gameStateManager = FindAnyObjectByType<GameStateManager>();
        waveManager = FindAnyObjectByType<WaveManager>();
        allEnemies = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        if (playerHealth != null)
            playerHealth.OnHealthChanged += HandlePlayerHealthChanged;

        if (playerHealing != null)
            playerHealing.OnFlasksChanged += HandleFlasksChanged;

        if (gameStateManager != null)
            gameStateManager.OnEnemiesRemainingChanged += HandleEnemiesRemainingChanged;

        if (waveManager != null)
        {
            waveManager.OnWaveStarted += HandleWaveStarted;
            waveManager.OnWaveProgressChanged += HandleWaveProgressChanged;
        }
    }

    private void OnDisable()
    {
        if (playerHealth != null)
            playerHealth.OnHealthChanged -= HandlePlayerHealthChanged;

        if (playerHealing != null)
            playerHealing.OnFlasksChanged -= HandleFlasksChanged;

        if (gameStateManager != null)
            gameStateManager.OnEnemiesRemainingChanged -= HandleEnemiesRemainingChanged;

        if (waveManager != null)
        {
            waveManager.OnWaveStarted -= HandleWaveStarted;
            waveManager.OnWaveProgressChanged -= HandleWaveProgressChanged;
        }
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

        if (playerHealing != null)
            HandleFlasksChanged(playerHealing.CurrentFlasks, playerHealing.MaxFlasks);

        if (gameStateManager != null)
            HandleEnemiesRemainingChanged(gameStateManager.AliveEnemies, gameStateManager.TotalEnemies);

        if (counterPromptRoot != null)
            counterPromptRoot.SetActive(false);

        if (lockOnReticleRect != null)
            lockOnReticleRect.gameObject.SetActive(false);

        if (waveBannerRoot != null)
            waveBannerRoot.SetActive(false);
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
        UpdateFlaskSlotVisuals();
        UpdateEnemyHUD(dt);
        UpdateLockOnReticle();
        UpdateWaveBanner(dt);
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

        if (trackedEnemyHUD != null)
        {
            if (trackedEnemyHUD.IsParryStaggered)
            {
                SetBarFill(enemyPostureFill, trackedEnemyHUD.ParryStaggerNormalized);
                if (enemyPostureImage != null)
                    enemyPostureImage.color = counterGoldColor;
                if (enemyPostureLabel != null)
                    enemyPostureLabel.text = "POSTURA ROTA — ¡CONTRAATAQUE!";
            }
            else if (trackedEnemyHUD.IsTelegraphing && trackedEnemyHUD.IsCurrentAttackUnparryable)
            {
                SetBarFill(enemyPostureFill, trackedEnemyHUD.TelegraphNormalized);
                if (enemyPostureImage != null)
                    enemyPostureImage.color = unparryableRedColor;
                if (enemyPostureLabel != null)
                    enemyPostureLabel.text = "¡ATAQUE IMPARABLE! — ¡USA DASH!";
            }
            else if (trackedEnemyHUD.IsTelegraphing)
            {
                SetBarFill(enemyPostureFill, trackedEnemyHUD.TelegraphNormalized);
                if (enemyPostureImage != null)
                    enemyPostureImage.color = telegraphOrangeColor;
                if (enemyPostureLabel != null)
                    enemyPostureLabel.text = trackedEnemyHUD.TelegraphWarningText;
            }
            else
            {
                float postureRatio = trackedEnemyHUD.PostureNormalized;
                SetBarFill(enemyPostureFill, postureRatio);
                if (enemyPostureImage != null)
                    enemyPostureImage.color = postureAmberColor;
                if (enemyPostureLabel != null)
                {
                    if (postureRatio > 0.01f)
                        enemyPostureLabel.text = $"POSTURA ACUMULADA: {Mathf.RoundToInt(postureRatio * 100f)}%";
                    else
                        enemyPostureLabel.text = trackedEnemyHUD.IdleGuardLabelText;
                }
            }
        }
    }

    private void UpdateLockOnReticle()
    {
        if (lockOnReticleRect == null)
            return;

        if (playerLockOn == null || !playerLockOn.IsLockedOn)
        {
            if (lockOnReticleRect.gameObject.activeSelf)
                lockOnReticleRect.gameObject.SetActive(false);
            return;
        }

        if (mainCam == null)
            mainCam = Camera.main;
        if (mainCam == null)
            return;

        Vector3 screenPos = mainCam.WorldToScreenPoint(playerLockOn.TargetFocusWorldPosition);
        if (screenPos.z <= 0.05f)
        {
            if (lockOnReticleRect.gameObject.activeSelf)
                lockOnReticleRect.gameObject.SetActive(false);
            return;
        }

        if (!lockOnReticleRect.gameObject.activeSelf)
            lockOnReticleRect.gameObject.SetActive(true);

        lockOnReticleRect.position = new Vector3(screenPos.x, screenPos.y, 0f);
        lockOnReticleRect.localRotation = Quaternion.Euler(0f, 0f, 45f + Time.unscaledTime * 35f);

        if (lockOnReticleImage != null)
        {
            ICombatEnemyHUD lockedHUD = playerLockOn.CurrentTargetHUD;
            if (lockedHUD != null && lockedHUD.IsParryStaggered)
                lockOnReticleImage.color = counterGoldColor;
            else if (lockedHUD != null && lockedHUD.IsTelegraphing && lockedHUD.IsCurrentAttackUnparryable)
                lockOnReticleImage.color = unparryableRedColor;
            else if (lockedHUD != null && lockedHUD.IsTelegraphing)
                lockOnReticleImage.color = telegraphOrangeColor;
            else
                lockOnReticleImage.color = Color.white;
        }
    }

    private void UpdateFlaskSlotVisuals()
    {
        if (playerHealing == null)
            return;

        float cdNorm = playerHealing.CooldownNormalized;
        bool onCooldown = playerHealing.IsOnCooldown;
        bool hasFlasks = playerHealing.CurrentFlasks > 0;

        if (flaskCooldownOverlay != null)
        {
            flaskCooldownOverlay.anchorMin = Vector2.zero;
            flaskCooldownOverlay.anchorMax = new Vector2(1f, cdNorm);
            flaskCooldownOverlay.offsetMin = Vector2.zero;
            flaskCooldownOverlay.offsetMax = Vector2.zero;
            flaskCooldownOverlay.gameObject.SetActive(onCooldown);
        }

        if (flaskCooldownText != null)
        {
            flaskCooldownText.gameObject.SetActive(onCooldown);
            if (onCooldown)
                flaskCooldownText.text = $"{playerHealing.CooldownRemaining:0.0}s";
        }

        Color activeTint = !hasFlasks
            ? flaskEmptyColor
            : (onCooldown ? Color.Lerp(flaskAvailableColor, flaskEmptyColor, 0.55f) : flaskAvailableColor);

        if (flaskAccentBorder != null)
            flaskAccentBorder.color = activeTint;

        if (flaskLiquidImage != null)
            flaskLiquidImage.color = hasFlasks ? activeTint : new Color(0.22f, 0.25f, 0.29f, 0.65f);

        if (flaskStatusLabel != null)
        {
            if (!hasFlasks)
                flaskStatusLabel.text = "AGOTADO";
            else if (onCooldown)
                flaskStatusLabel.text = "RECARGANDO";
            else
                flaskStatusLabel.text = "CURAR";

            flaskStatusLabel.color = activeTint;
        }
    }

    private void HandleFlasksChanged(int current, int max)
    {
        if (flasksText == null)
            return;

        flasksText.text = $"{current} / {max}";
        flasksText.color = current > 0 ? Color.white : flaskEmptyColor;
    }

    private void RefreshTrackedEnemy(bool forceSnapGhost)
    {
        if (allEnemies == null || allEnemies.Length == 0)
        {
            trackedEnemyHealth = null;
            trackedEnemyHUD = null;
            return;
        }

        // Prioriza siempre al enemigo fijado con Lock-On; si no hay Lock-On, elige al vivo mas cercano
        EnemyHealth best = null;
        if (playerLockOn != null && playerLockOn.IsLockedOn)
        {
            best = playerLockOn.CurrentTarget;
        }
        else
        {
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
        }

        if (best != trackedEnemyHealth)
        {
            trackedEnemyHealth = best;
            trackedEnemyHUD = best != null ? best.GetComponent<ICombatEnemyHUD>() : null;

            if (trackedEnemyHealth != null)
            {
                enemyHpRatio = SafeRatio(trackedEnemyHealth.CurrentHealth, trackedEnemyHealth.MaxHealth);
                if (forceSnapGhost || enemyGhostRatio < enemyHpRatio)
                    enemyGhostRatio = enemyHpRatio;

                if (enemyNameText != null)
                {
                    string profileName = trackedEnemyHUD != null ? trackedEnemyHUD.DisplayName : string.Empty;
                    enemyNameText.text = !string.IsNullOrEmpty(profileName)
                        ? profileName
                        : FormatEnemyDisplayName(trackedEnemyHealth.name);
                }
            }
        }
    }

    private void HandleWaveStarted(int waveNumber, int totalWaves, string title, string subtitle)
    {
        allEnemies = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
        RefreshTrackedEnemy(forceSnapGhost: true);

        if (waveBannerRoot != null)
        {
            if (waveBannerTitleText != null)
                waveBannerTitleText.text = $"{title}  ({waveNumber} / {totalWaves})";
            if (waveBannerSubtitleText != null)
                waveBannerSubtitleText.text = subtitle;

            waveBannerRoot.SetActive(true);
            waveBannerTimer = waveBannerDuration;
        }
    }

    private void HandleWaveProgressChanged(int waveNumber, int totalWaves, int alive, int total)
    {
        if (enemiesRemainingText != null)
            enemiesRemainingText.text = $"OLEADA {waveNumber}/{totalWaves}  ·  ENEMIGOS: {alive}";
    }

    private void UpdateWaveBanner(float dt)
    {
        if (waveBannerRoot == null || !waveBannerRoot.activeSelf)
            return;

        waveBannerTimer -= dt;
        if (waveBannerTimer <= 0f)
            waveBannerRoot.SetActive(false);
    }

    private void HandleEnemiesRemainingChanged(int alive, int total)
    {
        if (waveManager != null && waveManager.HasActiveWaves)
            return; // En modo oleadas lo actualiza HandleWaveProgressChanged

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
