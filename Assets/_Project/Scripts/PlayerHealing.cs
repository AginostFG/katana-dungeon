using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Sistema de curacion limitada (Frasco Carmesi con tecla E, estilo Estus / Calabaza Curativa).
/// </summary>
public class PlayerHealing : MonoBehaviour
{
    [Header("Frascos Curativos")]
    [SerializeField] private int maxFlasks = 2;
    [SerializeField] private float healAmount = 45f;
    [SerializeField] private float healCooldown = 1.15f;

    [Header("Feedback Visual")]
    [SerializeField] private Color healFlashColor = new Color(0.24f, 0.96f, 0.56f);
    [SerializeField] private float healFlashDuration = 0.25f;

    [Header("Animacion Estrellar Frasco (Bloque 3)")]
    [SerializeField] private string healStateName = "Katana_Heal_Smash";
    [SerializeField] private float healBlendDuration = 0.05f;
    [SerializeField] private float healFailsafeDuration = 0.90f;
    [Tooltip("Prop visual del frasco en la mano izquierda que aparece al alzar y desaparece al estrellarse.")]
    [SerializeField] private GameObject handFlaskVisual;

    public int CurrentFlasks => currentFlasks;
    public int MaxFlasks => maxFlasks;
    public bool IsHealing { get; private set; }
    public float CooldownRemaining => Mathf.Max(0f, cooldownTimer);
    public float CooldownDuration => healCooldown;
    public float CooldownNormalized => healCooldown > 0.001f ? Mathf.Clamp01(cooldownTimer / healCooldown) : 0f;
    public bool IsOnCooldown => cooldownTimer > 0f;
    public bool CanHeal =>
        !IsHealing &&
        currentFlasks > 0 &&
        cooldownTimer <= 0f &&
        playerHealth != null &&
        !playerHealth.IsDead &&
        playerHealth.CurrentHealth < playerHealth.MaxHealth - 0.5f;

    public event Action<int, int> OnFlasksChanged;
    public event Action<Vector3> OnHealed;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private PlayerHealth playerHealth;
    private PlayerMovement playerMovement;
    private PlayerCombat playerCombat;
    private PlayerParry playerParry;
    private Animator animator;
    private InputAction healAction;

    private Renderer[] renderers;
    private MaterialPropertyBlock propertyBlock;
    private int healStateHash;
    private int currentFlasks;
    private float cooldownTimer;
    private float flashTimer;
    private float healFailsafeTimer;
    private bool hasAppliedHealThisAction;
    private bool isFlashing;

    private void Awake()
    {
        playerHealth = GetComponent<PlayerHealth>();
        playerMovement = GetComponent<PlayerMovement>();
        playerCombat = GetComponent<PlayerCombat>();
        playerParry = GetComponent<PlayerParry>();
        animator = GetComponentInChildren<Animator>();
        healStateHash = Animator.StringToHash(healStateName);

        renderers = GetComponentsInChildren<Renderer>();
        propertyBlock = new MaterialPropertyBlock();
        currentFlasks = maxFlasks;

        SetHandFlaskVisible(false);

        healAction = new InputAction("Heal", InputActionType.Button);
        healAction.AddBinding("<Keyboard>/e");
    }

    private void OnEnable()
    {
        healAction.Enable();
    }

    private void OnDisable()
    {
        healAction.Disable();
        CancelHealing();
        ClearFlashIfNeeded();
    }

    private void OnDestroy()
    {
        healAction.Dispose();
    }

    private void Start()
    {
        OnFlasksChanged?.Invoke(currentFlasks, maxFlasks);
    }

    private void Update()
    {
        if (!GameStateManager.IsGameplayActive)
            return;

        if (cooldownTimer > 0f)
            cooldownTimer -= Time.deltaTime;

        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            if (flashTimer <= 0f)
                ClearFlashIfNeeded();
        }

        if (IsHealing)
        {
            healFailsafeTimer -= Time.deltaTime;
            if (healFailsafeTimer <= 0f)
            {
                if (!hasAppliedHealThisAction)
                    ExecuteHealEffect();
                EndHealingState();
            }
        }

        if (healAction.WasPressedThisFrame())
        {
            TryUseFlask();
        }
    }

    public void TryUseFlask()
    {
        if (!CanHeal)
            return;

        if ((playerMovement != null && playerMovement.IsDashing) ||
            (playerCombat != null && playerCombat.IsAttacking) ||
            (playerParry != null && playerParry.IsInParryStance))
            return;

        if (animator != null && animator.HasState(0, healStateHash))
        {
            IsHealing = true;
            hasAppliedHealThisAction = false;
            healFailsafeTimer = healFailsafeDuration;
            SetHandFlaskVisible(true);
            animator.CrossFadeInFixedTime(healStateHash, healBlendDuration, 0, 0f);
            return;
        }

        // Respaldo instantaneo en escenas sin el estado Katana_Heal_Smash
        ExecuteHealEffect();
    }

    /// <summary>
    /// Llamado por PlayerAnimationEvents (AE_HealImpact) justo cuando el frasco estalla contra el suelo.
    /// </summary>
    public void OnHealImpactEvent()
    {
        if (!IsHealing || hasAppliedHealThisAction)
            return;

        SetHandFlaskVisible(false);
        ExecuteHealEffect();
    }

    /// <summary>
    /// Llamado por PlayerAnimationEvents (AE_HealEnd) al recuperarse tras la onda curativa.
    /// </summary>
    public void OnHealEndEvent()
    {
        if (!IsHealing)
            return;

        if (!hasAppliedHealThisAction)
            ExecuteHealEffect();

        EndHealingState();
    }

    /// <summary>
    /// Permite cancelar la curacion al instante con Dash o Parry (si aun no estallo, no pierdes el frasco!).
    /// </summary>
    public void CancelHealing()
    {
        if (!IsHealing)
            return;

        EndHealingState();
    }

    private void ExecuteHealEffect()
    {
        hasAppliedHealThisAction = true;

        if (currentFlasks <= 0 || playerHealth == null || !playerHealth.Heal(healAmount))
            return;

        currentFlasks = Mathf.Max(0, currentFlasks - 1);
        cooldownTimer = healCooldown;

        TriggerHealFlash();
        OnFlasksChanged?.Invoke(currentFlasks, maxFlasks);

        // Posicion exacta frente a los pies donde el frasco se estrella contra el suelo!
        Vector3 smashWorldPos = transform.position + transform.forward * 0.45f + Vector3.up * 0.12f;
        OnHealed?.Invoke(smashWorldPos);

        Debug.Log($"[PlayerHealing] ¡Frasco estrellado! (+{healAmount:0} HP). Frascos restantes: {currentFlasks}/{maxFlasks}", this);
    }

    private void EndHealingState()
    {
        IsHealing = false;
        healFailsafeTimer = 0f;
        SetHandFlaskVisible(false);
    }

    private void SetHandFlaskVisible(bool visible)
    {
        if (handFlaskVisual != null && handFlaskVisual.activeSelf != visible)
            handFlaskVisual.SetActive(visible);
    }

    /// <summary>
    /// Añade cargas de frasco hasta maxFlasks (usado por pickups de barriles/vasijas).
    /// </summary>
    public bool AddFlask(int amount = 1)
    {
        if (amount <= 0 || currentFlasks >= maxFlasks)
            return false;

        currentFlasks = Mathf.Min(maxFlasks, currentFlasks + amount);
        OnFlasksChanged?.Invoke(currentFlasks, maxFlasks);
        return true;
    }

    private void TriggerHealFlash()
    {
        if (renderers == null || renderers.Length == 0)
            renderers = GetComponentsInChildren<Renderer>();

        propertyBlock.SetColor(BaseColorId, healFlashColor);
        propertyBlock.SetColor(ColorId, healFlashColor);

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && renderers[i].gameObject.activeInHierarchy)
                renderers[i].SetPropertyBlock(propertyBlock);
        }

        isFlashing = true;
        flashTimer = healFlashDuration;
    }

    private void ClearFlashIfNeeded()
    {
        if (!isFlashing || renderers == null)
            return;

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
                renderers[i].SetPropertyBlock(null);
        }

        isFlashing = false;
    }
}
