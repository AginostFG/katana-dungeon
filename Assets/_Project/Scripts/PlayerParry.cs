using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerParry : MonoBehaviour
{
    [Header("Ventanas de Parry (Segundos)")]
    [Tooltip("Ventana activa al pulsar Clic Derecho durante la cual cualquier golpe entrante es desviado.")]
    [SerializeField] private float parryWindowDuration = 0.28f;
    [Tooltip("Breve recuperacion si fallas el timing del parry (evita spam sin riesgo).")]
    [SerializeField] private float parryRecoveryDuration = 0.22f;
    [Tooltip("Tiempo de espera entre intentos fallidos. Se reinicia a 0 cuando haces un Parry perfecto.")]
    [SerializeField] private float parryCooldown = 0.45f;
    [Tooltip("Gracia breve de invulnerabilidad justo tras un Parry exitoso para evitar golpes residuales.")]
    [SerializeField] private float postParryInvulnerability = 0.28f;
    [Tooltip("Permite cancelar un ataque en curso con Clic Derecho para hacer Parry (estilo Sekiro).")]
    [SerializeField] private bool canParryCancelAttack = true;

    [Header("Direccion (Opcional)")]
    [Tooltip("Si esta activo, exige mirar razonablemente hacia el atacante para que el parry cuente.")]
    [SerializeField] private bool requireFacingAttacker = false;
    [SerializeField] private float maxParryAngle = 140f;

    [Header("Stagger y Contraataque")]
    [Tooltip("Segundos que el enemigo queda aturdido y expuesto tras recibir un Parry.")]
    [SerializeField] private float parryStaggerDuration = 2.2f;
    [Tooltip("Tiempo disponible tras el Parry para pulsar Clic Izquierdo y lanzar un Contraataque potenciado.")]
    [SerializeField] private float counterWindowDuration = 1.8f;

    [Header("Animacion Opcional (AC_Player)")]
    [Tooltip("Estado opcional en AC_Player (ej. 'Great Sword Blocking'). Si no existe, el parry sigue funcionando igual.")]
    [SerializeField] private string parryStateName = "Great Sword Blocking";
    [Tooltip("Estado de choque/desvio activo que se dispara al acertar un Parry (Bloque 1).")]
    [SerializeField] private string parryDeflectStateName = "Katana_Parry_Deflect";
    [SerializeField] private float parryBlendDuration = 0.04f;
    [SerializeField] private float parryDeflectBlendDuration = 0.03f;
    [SerializeField] private float parrySuccessAnimHold = 0.28f;
    [SerializeField] private string parryExitStateName = "Great Sword Idle";
    [SerializeField] private float parryExitBlendDuration = 0.10f;

    [Header("Feedback Visual (Listo para mejorar en Paso 8)")]
    [SerializeField] private Color parryStanceTint = new Color(0.30f, 0.88f, 1.0f);
    [SerializeField] private Color parrySuccessFlashColor = new Color(1.0f, 0.88f, 0.22f);
    [SerializeField] private float parrySuccessFlashDuration = 0.24f;
    [Tooltip("Indicador visual opcional que brilla durante la ventana activa del parry.")]
    [SerializeField] private GameObject parryIndicator;

    public bool IsParryWindowActive => parryWindowTimer > 0f;
    public bool IsInParryRecovery => parryRecoveryTimer > 0f;
    public bool IsInParryStance => IsParryWindowActive || IsInParryRecovery;
    public bool IsPostParryInvulnerable => postParryInvulnTimer > 0f;
    public bool HasCounterReady => counterWindowTimer > 0f;
    public Transform LastParriedTarget => lastParriedTarget;
    public float ParryCooldownNormalized => parryCooldown > 0.001f ? 1f - Mathf.Clamp01(cooldownTimer / parryCooldown) : 1f;
    public float CounterWindowNormalized => counterWindowDuration > 0.001f ? Mathf.Clamp01(counterWindowTimer / counterWindowDuration) : 0f;

    // Eventos listos para Paso 8 (Hitstop, chispas, camara, audio) y Paso 9 (UI)
    public event Action OnParryStarted;
    public event Action<DamageInfo> OnParrySuccess;
    public event Action OnParryMissed;
    public event Action<Transform> OnCounterWindowOpened;
    public event Action OnCounterConsumed;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private Animator animator;
    private PlayerMovement playerMovement;
    private PlayerCombat playerCombat;
    private PlayerHealing playerHealing;
    private InputAction parryAction;

    private Renderer[] renderers;
    private MaterialPropertyBlock propertyBlock;
    private bool isTintApplied;

    private int parryStateHash;
    private int parryDeflectStateHash;
    private int parryExitStateHash;

    private float parryWindowTimer;
    private float parryRecoveryTimer;
    private float cooldownTimer;
    private float postParryInvulnTimer;
    private float counterWindowTimer;
    private float successFlashTimer;
    private float successAnimHoldTimer;
    private bool parrySucceededInCurrentStance;
    private Transform lastParriedTarget;

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        playerMovement = GetComponent<PlayerMovement>();
        playerCombat = GetComponent<PlayerCombat>();
        playerHealing = GetComponent<PlayerHealing>();

        renderers = GetComponentsInChildren<Renderer>();
        propertyBlock = new MaterialPropertyBlock();

        parryStateHash = Animator.StringToHash(parryStateName);
        parryDeflectStateHash = Animator.StringToHash(parryDeflectStateName);
        parryExitStateHash = Animator.StringToHash(parryExitStateName);

        parryAction = new InputAction("Parry", InputActionType.Button);
        parryAction.AddBinding("<Mouse>/rightButton");
    }

    private void Start()
    {
        SetParryIndicatorActive(false);
    }

    private void OnEnable()
    {
        parryAction.Enable();
    }

    private void OnDisable()
    {
        parryAction.Disable();
        CancelParry();
        ClearTintIfNeeded();
    }

    private void OnDestroy()
    {
        parryAction.Dispose();
    }

    private void Update()
    {
        if (!GameStateManager.IsGameplayActive)
            return;

        float dt = Time.deltaTime;

        if (cooldownTimer > 0f)
            cooldownTimer -= dt;

        if (postParryInvulnTimer > 0f)
            postParryInvulnTimer -= dt;

        if (counterWindowTimer > 0f)
        {
            counterWindowTimer -= dt;
            if (counterWindowTimer <= 0f)
                lastParriedTarget = null;
        }

        if (successAnimHoldTimer > 0f)
        {
            successAnimHoldTimer -= dt;
            if (successAnimHoldTimer <= 0f)
            {
                if (playerCombat == null || !playerCombat.IsAttacking)
                    ExitOptionalParryState();
            }
        }

        if (parryAction.WasPressedThisFrame())
        {
            TryStartParry();
        }

        UpdateParryTimers(dt);
        UpdateVisualTint(dt);
    }

    private void TryStartParry()
    {
        if (IsInParryStance || cooldownTimer > 0f)
            return;

        if (playerMovement != null && playerMovement.IsDashing)
            return;

        if (playerCombat != null && playerCombat.IsAttacking)
        {
            if (!canParryCancelAttack)
                return;

            playerCombat.CancelAttack();
        }

        if (playerHealing != null && playerHealing.IsHealing)
        {
            playerHealing.CancelHealing();
        }

        // Orienta al jugador ligeramente hacia la direccion de movimiento o el enemigo cercano si no hay input
        if (playerMovement != null)
        {
            Vector3 desiredDir = playerMovement.GetMoveInputDirection();
            if (desiredDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(desiredDir.normalized);
            }
        }

        parrySucceededInCurrentStance = false;
        successAnimHoldTimer = 0f;
        parryWindowTimer = parryWindowDuration;
        parryRecoveryTimer = 0f;
        cooldownTimer = parryCooldown;

        PlayOptionalState(parryStateHash, parryBlendDuration);
        SetParryIndicatorActive(true);
        ApplyTint(parryStanceTint);

        OnParryStarted?.Invoke();
        Debug.Log($"[PlayerParry] Guardia de Parry activa ({parryWindowDuration:0.00}s).", this);
    }

    private void UpdateParryTimers(float dt)
    {
        if (parryWindowTimer > 0f)
        {
            parryWindowTimer -= dt;
            if (parryWindowTimer <= 0f)
            {
                SetParryIndicatorActive(false);

                if (!parrySucceededInCurrentStance)
                {
                    ClearTintIfNeeded();
                    parryRecoveryTimer = parryRecoveryDuration;
                    OnParryMissed?.Invoke();
                }
            }
        }
        else if (parryRecoveryTimer > 0f)
        {
            parryRecoveryTimer -= dt;
            if (parryRecoveryTimer <= 0f)
            {
                ExitOptionalParryState();
            }
        }
    }

    private void UpdateVisualTint(float dt)
    {
        if (successFlashTimer > 0f)
        {
            successFlashTimer -= dt;
            if (successFlashTimer <= 0f && !IsParryWindowActive)
            {
                ClearTintIfNeeded();
            }
        }
    }

    /// <summary>
    /// Llamado por PlayerHealth antes de aplicar daño. Devuelve true si el golpe fue desviado o absorbido por gracia post-parry.
    /// </summary>
    public bool TryParryAttack(DamageInfo damageInfo)
    {
        // Los ataques pesados rojos son IMPARABLES: solo se esquivan con Dash (i-frames)!
        if (damageInfo.isUnparryable)
        {
            if (IsParryWindowActive || IsInParryStance)
            {
                CancelParry();
                Debug.Log("[PlayerParry] ¡Ataque IMPARABLE (Rojo)! No se puede hacer Parry: usa Dash (Shift/Espacio)!", this);
            }
            return false;
        }

        if (IsPostParryInvulnerable)
            return true;

        if (!IsParryWindowActive)
            return false;

        if (requireFacingAttacker && damageInfo.attacker != null)
        {
            Vector3 toAttacker = damageInfo.attacker.transform.position - transform.position;
            toAttacker.y = 0f;
            if (toAttacker.sqrMagnitude > 0.001f)
            {
                float angle = Vector3.Angle(transform.forward, toAttacker.normalized);
                if (angle > maxParryAngle * 0.5f)
                    return false;
            }
        }

        ExecuteParrySuccess(damageInfo);
        return true;
    }

    /// <summary>
    /// Llamado por ArrowProjectile cuando una flecha llega al jugador durante la ventana de Parry.
    /// Devuelve true y calcula la direccion exacta de rebote hacia el pecho del arquero!
    /// </summary>
    public bool TryParryProjectile(Vector3 impactPoint, GameObject shooter, out Vector3 deflectDirection)
    {
        deflectDirection = transform.forward;
        if (!IsParryWindowActive)
            return false;

        parrySucceededInCurrentStance = true;
        parryWindowTimer = 0f;
        parryRecoveryTimer = 0f;
        cooldownTimer = 0f;
        postParryInvulnTimer = postParryInvulnerability;

        SetParryIndicatorActive(false);
        // Dispara la reaccion activa de choque/desvio (empuja el arma enemiga abriendo paso al Riposte)
        PlayOptionalState(parryDeflectStateHash, parryDeflectBlendDuration);
        successAnimHoldTimer = parrySuccessAnimHold;

        if (shooter != null)
        {
            Vector3 shooterChest = shooter.transform.position + Vector3.up * 1.15f;
            Vector3 toShooter = shooterChest - impactPoint;
            if (toShooter.sqrMagnitude > 0.01f)
            {
                deflectDirection = toShooter.normalized;
                Vector3 flatDir = new Vector3(toShooter.x, 0f, toShooter.z);
                if (flatDir.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.LookRotation(flatDir.normalized);
            }
        }

        ApplyTint(parrySuccessFlashColor);
        successFlashTimer = parrySuccessFlashDuration;

        DamageInfo deflectInfo = new DamageInfo(0f, impactPoint, -deflectDirection, shooter);
        OnParrySuccess?.Invoke(deflectInfo);
        return true;
    }

    private void ExecuteParrySuccess(DamageInfo damageInfo)
    {
        parrySucceededInCurrentStance = true;
        parryWindowTimer = 0f;
        parryRecoveryTimer = 0f;
        cooldownTimer = 0f; // Recompensa: un parry perfecto permite encadenar otro parry de inmediato
        postParryInvulnTimer = postParryInvulnerability;

        SetParryIndicatorActive(false);
        // Dispara reaccion activa de choque/desvio (si el jugador pulsa Riposte o Dash, se cancela al instante).
        PlayOptionalState(parryDeflectStateHash, parryDeflectBlendDuration);
        successAnimHoldTimer = parrySuccessAnimHold;

        // Identificar al atacante exacto (sin usar .transform.root ni ?? sobre UnityEngine.Object)
        EnemyAI enemyAI = null;
        if (damageInfo.attacker != null)
        {
            enemyAI = damageInfo.attacker.GetComponentInParent<EnemyAI>();
            if (enemyAI == null)
                enemyAI = damageInfo.attacker.GetComponentInChildren<EnemyAI>();
        }
        Transform attackerTransform = enemyAI != null
            ? enemyAI.transform
            : (damageInfo.attacker != null ? damageInfo.attacker.transform : null);

        bool postureBroken = true;
        if (attackerTransform != null)
        {
            Vector3 toAttacker = attackerTransform.position - transform.position;
            toAttacker.y = 0f;
            if (toAttacker.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(toAttacker.normalized);

            if (enemyAI != null)
            {
                postureBroken = enemyAI.OnParriedByPlayer(parryStaggerDuration);
            }
        }

        // Solo abrimos ventana de Contraataque (Riposte) cuando se rompio la postura del enemigo
        if (postureBroken)
        {
            lastParriedTarget = attackerTransform;
            counterWindowTimer = counterWindowDuration;
            OnCounterWindowOpened?.Invoke(lastParriedTarget);
        }

        // Flash dorado temporal hasta añadir chispas y hitstop en Paso 8
        ApplyTint(parrySuccessFlashColor);
        successFlashTimer = parrySuccessFlashDuration;

        OnParrySuccess?.Invoke(damageInfo);

        if (postureBroken)
        {
            Debug.Log(
                $"[PlayerParry] ¡POSTURA ROTA contra {attackerTransform?.name ?? "Enemigo"}! " +
                $"Aturdido {parryStaggerDuration:0.0}s — Pulsa Clic Izquierdo para CONTRAATAQUE!",
                this
            );
        }
        else if (enemyAI != null)
        {
            Debug.Log(
                $"[PlayerParry] ¡PARRY PERFECTO contra {attackerTransform?.name}! " +
                $"Daño anulado | Postura acumulada: {Mathf.RoundToInt(enemyAI.PostureNormalized * 100f)}% (sigue parreando para romper guardia!)",
                this
            );
        }
    }

    /// <summary>
    /// Consume la ventana de contraataque cuando PlayerCombat ejecuta el Riposte.
    /// </summary>
    public bool ConsumeCounter(out Transform target)
    {
        if (!HasCounterReady)
        {
            target = null;
            return false;
        }

        target = lastParriedTarget;
        counterWindowTimer = 0f;
        lastParriedTarget = null;
        OnCounterConsumed?.Invoke();
        return true;
    }

    /// <summary>
    /// Cancela la postura de parry (por ejemplo, al hacer Dash).
    /// </summary>
    public void CancelParry()
    {
        if (!IsInParryStance)
            return;

        parryWindowTimer = 0f;
        parryRecoveryTimer = 0f;
        successAnimHoldTimer = 0f;
        SetParryIndicatorActive(false);

        if (successFlashTimer <= 0f)
            ClearTintIfNeeded();

        ExitOptionalParryState();
    }

    private void PlayOptionalState(int stateHash, float blend)
    {
        if (animator != null && animator.HasState(0, stateHash))
        {
            animator.CrossFadeInFixedTime(stateHash, blend, 0, 0f);
        }
    }

    private void ExitOptionalParryState()
    {
        if (animator != null && animator.HasState(0, parryExitStateHash))
        {
            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
            if (current.shortNameHash == parryStateHash || current.shortNameHash == parryDeflectStateHash)
            {
                animator.CrossFadeInFixedTime(parryExitStateHash, parryExitBlendDuration, 0);
            }
        }
    }

    private void SetParryIndicatorActive(bool active)
    {
        if (parryIndicator != null)
            parryIndicator.SetActive(active);
    }

    private void ApplyTint(Color tint)
    {
        if (renderers == null || renderers.Length == 0)
            renderers = GetComponentsInChildren<Renderer>();

        propertyBlock.SetColor(BaseColorId, tint);
        propertyBlock.SetColor(ColorId, tint);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r != null && r.gameObject.activeInHierarchy && (parryIndicator == null || r.gameObject != parryIndicator))
            {
                r.SetPropertyBlock(propertyBlock);
            }
        }

        isTintApplied = true;
    }

    private void ClearTintIfNeeded()
    {
        if (!isTintApplied || renderers == null)
            return;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r != null && (parryIndicator == null || r.gameObject != parryIndicator))
            {
                r.SetPropertyBlock(null);
            }
        }

        isTintApplied = false;
    }
}
