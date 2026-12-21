using System;
using UnityEngine;
using UnityEngine.AI;

public enum EnemyState
{
    Idle,
    Chase,
    Telegraph,
    Attack,
    Recover,
    Staggered,
    Dead
}

[RequireComponent(typeof(EnemyHealth))]
public class EnemyAI : MonoBehaviour, ICombatEnemyHUD
{
    [Header("Datos (ScriptableObject Opcional)")]
    [SerializeField] private EnemyStatsSO statsProfile;

    [Header("Deteccion y Movimiento")]
    [SerializeField] private float detectionRange = 12f;
    [SerializeField] private float loseTargetRange = 18f;
    [SerializeField] private float attackRange = 2.15f;
    [SerializeField] private float moveSpeed = 3.6f;
    [SerializeField] private float turnSpeed = 8f;

    [Header("Combate y Telegrafiado")]
    [SerializeField] private WeaponHitbox attackHitbox;
    [SerializeField] private float attackDamage = 18f;
    [SerializeField] private float telegraphDuration = 0.55f;
    [SerializeField] private float recoverDuration = 0.85f;
    [SerializeField] private float hitStaggerDuration = 0.38f;
    [SerializeField] private float counterHitStaggerDuration = 0.65f;
    [SerializeField] private GameObject telegraphIndicator;
    [SerializeField] private GameObject staggerIndicator;

    [Header("Impulso de Ataque (Lunge)")]
    [Tooltip("Paso hacia adelante al iniciar el tajo para cerrar la distancia real de la espada.")]
    [SerializeField] private float attackLungeSpeed = 3.2f;
    [SerializeField] private float attackLungeDuration = 0.20f;
    [SerializeField] private float attackLungeMinDistance = 1.10f;

    [Header("Ataque Pesado Imparable (Solo Dash)")]
    [SerializeField] private bool canUseUnparryableAttack = false;
    [Range(0f, 1f)] [SerializeField] private float unparryableChance = 0.40f;
    [SerializeField] private float unparryableTelegraphDuration = 0.82f;
    [SerializeField] private float unparryableDamageMultiplier = 1.45f;
    [SerializeField] private GameObject unparryableIndicator;

    [Header("Postura (Estilo Sekiro)")]
    [SerializeField] private float maxPosture = 100f;
    [Tooltip("100 = 1 Parry rompe guardia al instante; 50 = 2 Parries para romper postura del Campeon.")]
    [SerializeField] private float postureDamagePerParry = 100f;
    [SerializeField] private float postureDamagePerHit = 12f;
    [SerializeField] private float postureRegenDelay = 3.5f;
    [SerializeField] private float postureRegenRate = 10f;
    [SerializeField] private float partialParryRecoilDuration = 0.45f;

    [Header("Estados del Animator (AC_Enemy)")]
    [SerializeField] private string idleStateName = "Idle";
    [SerializeField] private string telegraphNormalStateName = "Telegraph_Normal";
    [SerializeField] private string telegraphHeavyStateName = "Telegraph_Heavy";
    [SerializeField] private string attackStateName = "Attack";
    [SerializeField] private string attackHeavyStateName = "Attack_Heavy";
    [SerializeField] private string impactStateName = "Impact";
    [SerializeField] private string parryStaggerStateName = "Parry_Stagger";
    [SerializeField] private string deathStateName = "Death";

    [Header("Coordinacion Multi-Enemigo (Turno Justo de Parry)")]
    [Tooltip("Evita que dos enemigos ataquen exactamente en el mismo milisegundo.")]
    [SerializeField] private bool useSharedAttackToken = true;
    [SerializeField] private float waitTurnCheckInterval = 0.35f;
    [SerializeField] private float globalTokenCooldown = 0.65f;

    public EnemyState CurrentState => currentState;
    public string DisplayName => statsProfile != null && !string.IsNullOrEmpty(statsProfile.displayName)
        ? statsProfile.displayName
        : string.Empty;
    public bool IsTelegraphing => currentState == EnemyState.Telegraph;
    public bool IsAttacking => currentState == EnemyState.Attack;
    public bool IsCurrentAttackUnparryable => isCurrentAttackUnparryable;
    public bool IsParryStaggered { get; private set; }
    public float CurrentPosture => currentPosture;
    public float MaxPosture => maxPosture;
    public float PostureNormalized => maxPosture > 0.01f ? Mathf.Clamp01(currentPosture / maxPosture) : 0f;
    public bool UsesMultiParryPosture => maxPosture > 0.01f && postureDamagePerParry < maxPosture - 1f;
    public float ParryStaggerNormalized =>
        (currentState == EnemyState.Staggered && IsParryStaggered && currentStaggerTotal > 0.01f)
            ? Mathf.Clamp01(stateTimer / currentStaggerTotal)
            : 0f;
    public float TelegraphNormalized =>
        (currentState == EnemyState.Telegraph && currentTelegraphTotal > 0.01f)
            ? 1f - Mathf.Clamp01(stateTimer / currentTelegraphTotal)
            : 0f;
    public string TelegraphWarningText => "¡ATAQUE ENTRANTE! (PREPARA PARRY)";
    public string IdleGuardLabelText => UsesMultiParryPosture
        ? "POSTURA DE JEFE (2 PARRIES PARA ROMPER)"
        : "GUARDIA ENEMIGA";

    public event Action<float> OnParryStaggered;
    public event Action OnUnparryableTelegraphStarted;
    public event Action<float> OnPostureBroken;
    public static event Action OnAnyUnparryableTelegraphStarted;
    public static event Action<float> OnAnyPostureBroken;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static EnemyAI activeAttackerToken;
    private static float nextGlobalAttackAllowedTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticToken()
    {
        activeAttackerToken = null;
        nextGlobalAttackAllowedTime = 0f;
    }

    private EnemyHealth enemyHealth;
    private NavMeshAgent agent;
    private Animator animator;
    private Transform playerTransform;

    private EnemyState currentState = EnemyState.Idle;
    private float stateTimer;
    private float currentStaggerTotal;
    private float currentTelegraphTotal;
    private float turnWaitTimer;
    private bool isCurrentAttackUnparryable;
    private float currentPosture;
    private float postureRegenDelayTimer;
    private float attackLungeTimer;
    private Vector3 attackLungeDirection;
    private bool warnedNoNavMesh;

    private int idleStateHash;
    private int telegraphNormalStateHash;
    private int telegraphHeavyStateHash;
    private int attackStateHash;
    private int attackHeavyStateHash;
    private int impactStateHash;
    private int parryStaggerStateHash;
    private int deathStateHash;

    private void Awake()
    {
        ApplyStatsProfile();

        enemyHealth = GetComponent<EnemyHealth>();
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();

        idleStateHash = Animator.StringToHash(idleStateName);
        telegraphNormalStateHash = Animator.StringToHash(telegraphNormalStateName);
        telegraphHeavyStateHash = Animator.StringToHash(telegraphHeavyStateName);
        attackStateHash = Animator.StringToHash(attackStateName);
        attackHeavyStateHash = Animator.StringToHash(attackHeavyStateName);
        impactStateHash = Animator.StringToHash(impactStateName);
        parryStaggerStateHash = Animator.StringToHash(parryStaggerStateName);
        deathStateHash = Animator.StringToHash(deathStateName);

        if (agent != null)
        {
            agent.speed = moveSpeed;
            agent.stoppingDistance = Mathf.Max(1.15f, attackRange - 0.35f);
        }

        SetTelegraphVisual(false);
        SetUnparryableVisual(false);
        SetStaggerVisual(false);
        DisableHitbox();
    }

    private void ApplyStatsProfile()
    {
        if (statsProfile == null)
            return;

        detectionRange = statsProfile.detectionRange;
        loseTargetRange = statsProfile.loseTargetRange;
        attackRange = statsProfile.attackRange;
        moveSpeed = statsProfile.moveSpeed;
        attackDamage = statsProfile.attackDamage;
        telegraphDuration = statsProfile.telegraphDuration;
        recoverDuration = statsProfile.recoverDuration;

        canUseUnparryableAttack = statsProfile.canUseUnparryableAttack;
        unparryableChance = statsProfile.unparryableChance;
        unparryableTelegraphDuration = statsProfile.unparryableTelegraphDuration;
        unparryableDamageMultiplier = statsProfile.unparryableDamageMultiplier;

        maxPosture = statsProfile.maxPosture;
        postureDamagePerParry = statsProfile.postureDamagePerParry;
        postureDamagePerHit = statsProfile.postureDamagePerHit;
        postureRegenDelay = statsProfile.postureRegenDelay;
        postureRegenRate = statsProfile.postureRegenRate;

        if (statsProfile.modelScale > 0.1f)
            transform.localScale = Vector3.one * statsProfile.modelScale;
    }

    public void ApplyStatsProfileOverride(EnemyStatsSO profile)
    {
        if (profile == null)
            return;

        statsProfile = profile;
        ApplyStatsProfile();

        if (agent != null)
        {
            agent.speed = moveSpeed;
            agent.stoppingDistance = Mathf.Max(1.15f, attackRange - 0.35f);
        }
    }

    public void AlertToPlayer()
    {
        detectionRange = Mathf.Max(detectionRange, 36f);
        loseTargetRange = Mathf.Max(loseTargetRange, 48f);
        if (currentState == EnemyState.Idle)
            EnterState(EnemyState.Chase);
    }

    private void Start()
    {
        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        if (player != null)
            playerTransform = player.transform;
    }

    private void OnEnable()
    {
        if (enemyHealth != null)
        {
            enemyHealth.OnDamaged += HandleDamaged;
            enemyHealth.OnDied += HandleDied;
        }
    }

    private void OnDisable()
    {
        if (enemyHealth != null)
        {
            enemyHealth.OnDamaged -= HandleDamaged;
            enemyHealth.OnDied -= HandleDied;
        }

        DisableHitbox();
        SetTelegraphVisual(false);
        SetUnparryableVisual(false);
        SetStaggerVisual(false);
        ReleaseAttackToken();
    }

    private void Update()
    {
        if (!GameStateManager.IsGameplayActive)
            return;

        if (currentState == EnemyState.Dead)
            return;

        UpdatePostureRegen();

        if (playerTransform == null)
        {
            PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
            if (player != null)
                playerTransform = player.transform;
            else
                return;
        }

        switch (currentState)
        {
            case EnemyState.Idle:
                UpdateIdle();
                break;
            case EnemyState.Chase:
                UpdateChase();
                break;
            case EnemyState.Telegraph:
                UpdateTelegraph();
                break;
            case EnemyState.Attack:
                UpdateAttack();
                break;
            case EnemyState.Recover:
                UpdateRecover();
                break;
            case EnemyState.Staggered:
                UpdateStaggered();
                break;
        }
    }

    private void UpdateIdle()
    {
        StopMovement();
        SetAnimatorSpeed(0f);

        if (GetHorizontalDistanceToPlayer() <= detectionRange)
        {
            EnterState(EnemyState.Chase);
        }
    }

    private void UpdateChase()
    {
        float dist = GetHorizontalDistanceToPlayer();

        if (dist > loseTargetRange)
        {
            EnterState(EnemyState.Idle);
            return;
        }

        if (dist <= attackRange)
        {
            if (turnWaitTimer > 0f)
            {
                turnWaitTimer -= Time.deltaTime;
                StopMovement();
                SetAnimatorSpeed(0f);
                FacePlayer(turnSpeed);
                return;
            }

            if (TryClaimAttackToken())
            {
                EnterState(EnemyState.Telegraph);
            }
            else
            {
                // Otro enemigo ya esta telegrafiando/atacando: mantenemos presion visual sin solapar golpes
                turnWaitTimer = waitTurnCheckInterval;
                StopMovement();
                SetAnimatorSpeed(0f);
                FacePlayer(turnSpeed);
            }
            return;
        }

        MoveTowardPlayer();
    }

    private void UpdateTelegraph()
    {
        StopMovement();
        SetAnimatorSpeed(0f);
        FacePlayer(turnSpeed * 1.4f);

        // Pulso visual claro del indicador (naranja = Parry, rojo intenso = Imparable -> Dash!)
        if (isCurrentAttackUnparryable && unparryableIndicator != null)
        {
            float pulse = 1f + 0.35f * Mathf.Sin(Time.time * 34f);
            unparryableIndicator.transform.localScale = Vector3.one * (0.34f * pulse);
        }
        else if (telegraphIndicator != null)
        {
            float pulse = 1f + 0.25f * Mathf.Sin(Time.time * 28f);
            telegraphIndicator.transform.localScale = Vector3.one * (0.28f * pulse);
        }

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            EnterState(EnemyState.Attack);
        }
    }

    private void UpdateAttack()
    {
        StopMovement();
        SetAnimatorSpeed(0f);

        // Impulso frontal controlado sincronizado con el paso del tajo (respeta NavMesh y no atraviesa al jugador)
        if (attackLungeTimer > 0f && playerTransform != null)
        {
            attackLungeTimer -= Time.deltaTime;
            float dist = GetHorizontalDistanceToPlayer();
            if (dist > attackLungeMinDistance)
            {
                float maxStep = Mathf.Min(attackLungeSpeed * Time.deltaTime, dist - attackLungeMinDistance);
                Vector3 step = attackLungeDirection * Mathf.Max(0f, maxStep);
                if (CanUseNavMesh)
                    agent.Move(step);
                else
                    transform.position += step;
            }
        }

        stateTimer -= Time.deltaTime;
        // Respaldo de seguridad por si el evento AE_AttackEnd no se dispara
        if (stateTimer <= 0f)
        {
            EnterState(EnemyState.Recover);
        }
    }

    private void UpdateRecover()
    {
        StopMovement();
        SetAnimatorSpeed(0f);
        FacePlayer(turnSpeed * 0.5f);

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            EnterState(EnemyState.Chase);
        }
    }

    private void UpdateStaggered()
    {
        StopMovement();
        SetAnimatorSpeed(0f);

        if (IsParryStaggered && staggerIndicator != null)
        {
            float pulse = 1f + 0.2f * Mathf.Sin(Time.time * 18f);
            staggerIndicator.transform.localScale = Vector3.one * (0.26f * pulse);
        }

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            if (IsParryStaggered)
                currentPosture = 0f;

            IsParryStaggered = false;
            SetStaggerVisual(false);
            EnterState(EnemyState.Chase);
        }
    }

    private void EnterState(EnemyState nextState)
    {
        if (currentState == EnemyState.Dead)
            return;

        DisableHitbox();
        SetTelegraphVisual(false);
        SetUnparryableVisual(false);
        if (nextState != EnemyState.Telegraph && nextState != EnemyState.Attack)
        {
            isCurrentAttackUnparryable = false;
            ReleaseAttackToken();
        }
        if (nextState != EnemyState.Staggered)
        {
            IsParryStaggered = false;
            SetStaggerVisual(false);
        }
        currentState = nextState;

        switch (nextState)
        {
            case EnemyState.Idle:
                StopMovement();
                SetAnimatorSpeed(0f);
                ExitLoopingSpecialState();
                break;

            case EnemyState.Chase:
                ResumeMovement();
                ExitLoopingSpecialState();
                break;

            case EnemyState.Telegraph:
                StopMovement();
                SetAnimatorSpeed(0f);
                isCurrentAttackUnparryable = canUseUnparryableAttack && UnityEngine.Random.value < unparryableChance;
                currentTelegraphTotal = isCurrentAttackUnparryable ? unparryableTelegraphDuration : telegraphDuration;
                stateTimer = currentTelegraphTotal;
                if (isCurrentAttackUnparryable)
                {
                    SetUnparryableVisual(true);
                    OnUnparryableTelegraphStarted?.Invoke();
                    OnAnyUnparryableTelegraphStarted?.Invoke();
                    CrossFadeIfExists(telegraphHeavyStateHash, 0.08f);
                }
                else
                {
                    SetTelegraphVisual(true);
                    CrossFadeIfExists(telegraphNormalStateHash, 0.08f);
                }
                break;

            case EnemyState.Attack:
                StopMovement();
                SetAnimatorSpeed(0f);
                FacePlayer(999f);
                attackLungeTimer = attackLungeDuration;
                attackLungeDirection = transform.forward;
                if (playerTransform != null)
                {
                    Vector3 toP = playerTransform.position - transform.position;
                    toP.y = 0f;
                    if (toP.sqrMagnitude > 0.001f)
                        attackLungeDirection = toP.normalized;
                }
                stateTimer = 1.8f;
                if (isCurrentAttackUnparryable && animator != null && animator.HasState(0, attackHeavyStateHash))
                    CrossFadeIfExists(attackHeavyStateHash, 0.04f);
                else
                    CrossFadeIfExists(attackStateHash, 0.04f);
                break;

            case EnemyState.Recover:
                StopMovement();
                SetAnimatorSpeed(0f);
                stateTimer = recoverDuration;
                break;

            case EnemyState.Staggered:
                StopMovement();
                SetAnimatorSpeed(0f);
                if (IsParryStaggered && animator != null && animator.HasState(0, parryStaggerStateHash))
                    CrossFadeIfExists(parryStaggerStateHash, 0.05f);
                else
                    CrossFadeIfExists(impactStateHash, 0.06f);
                break;

            case EnemyState.Dead:
                StopMovement();
                SetAnimatorSpeed(0f);
                if (agent != null)
                    agent.enabled = false;

                Collider col = GetComponent<Collider>();
                if (col != null)
                    col.enabled = false;

                CrossFadeIfExists(deathStateHash, 0.1f);
                break;
        }
    }

    /// <summary>
    /// Aturde al enemigo durante una duracion especifica (al recibir golpe normal).
    /// </summary>
    public void ApplyStagger(float duration)
    {
        if (currentState == EnemyState.Dead)
            return;

        stateTimer = Mathf.Max(0.1f, duration);
        EnterState(EnemyState.Staggered);
    }

    /// <summary>
    /// Procesa un Parry del jugador contra este enemigo segun su barra de postura.
    /// Devuelve true si la postura se rompio (habilitando Contraataque/Riposte) o false si solo acumulo postura.
    /// </summary>
    public bool OnParriedByPlayer(float postureBreakStaggerDuration)
    {
        if (currentState == EnemyState.Dead)
            return false;

        DisableHitbox();
        isCurrentAttackUnparryable = false;
        postureRegenDelayTimer = postureRegenDelay;
        currentPosture = Mathf.Min(maxPosture, currentPosture + postureDamagePerParry);

        if (currentPosture >= maxPosture - 0.01f)
        {
            ApplyParryStagger(postureBreakStaggerDuration);
            OnPostureBroken?.Invoke(postureBreakStaggerDuration);
            OnAnyPostureBroken?.Invoke(postureBreakStaggerDuration);
            return true;
        }

        // Parry exitoso parcial (ej. 1er Parry contra el Campeon): cancela el ataque con breve retroceso
        ApplyStagger(partialParryRecoilDuration);
        return false;
    }

    /// <summary>
    /// Aturde al enemigo tras romper su postura con Parry: corta su ataque y lo deja expuesto a Contraataque.
    /// </summary>
    public void ApplyParryStagger(float duration)
    {
        if (currentState == EnemyState.Dead)
            return;

        DisableHitbox();
        currentPosture = maxPosture;
        IsParryStaggered = true;
        currentStaggerTotal = Mathf.Max(0.25f, duration);
        stateTimer = currentStaggerTotal;
        EnterState(EnemyState.Staggered);
        SetStaggerVisual(true);
        OnParryStaggered?.Invoke(stateTimer);
    }

    private void HandleDamaged(DamageInfo damageInfo)
    {
        if (enemyHealth != null && enemyHealth.IsDead)
            return;

        if (damageInfo.isCounterAttack)
        {
            currentPosture = 0f;
            IsParryStaggered = false;
            SetStaggerVisual(false);
            ApplyStagger(counterHitStaggerDuration);
            return;
        }

        // Los golpes normales tambien acumulan postura gradualmente (sin romperla por si solos antes de un Parry)
        if (!IsParryStaggered && postureDamagePerHit > 0f)
        {
            postureRegenDelayTimer = postureRegenDelay;
            currentPosture = Mathf.Min(maxPosture * 0.90f, currentPosture + postureDamagePerHit);
        }

        // Si ya esta aturdido por Parry, un golpe normal no acorta el tiempo restante de aturdimiento
        if (currentState == EnemyState.Staggered && IsParryStaggered)
        {
            stateTimer = Mathf.Max(stateTimer, hitStaggerDuration);
            CrossFadeIfExists(impactStateHash, 0.05f);
            return;
        }

        ApplyStagger(hitStaggerDuration);
    }

    private void HandleDied()
    {
        EnterState(EnemyState.Dead);
    }

    // --- Callbacks llamados por EnemyAnimationEvents ---

    public void OnEnableHitboxEvent()
    {
        if (currentState != EnemyState.Attack)
            return;

        if (attackHitbox != null)
        {
            float dmg = isCurrentAttackUnparryable ? attackDamage * unparryableDamageMultiplier : attackDamage;
            attackHitbox.EnableHitbox(dmg, gameObject, 1, isCounterAttack: false, isUnparryable: isCurrentAttackUnparryable);
        }
    }

    public void OnDisableHitboxEvent()
    {
        DisableHitbox();
    }

    public void OnAttackEndEvent()
    {
        if (currentState == EnemyState.Attack)
            EnterState(EnemyState.Recover);
    }

    private void DisableHitbox()
    {
        if (attackHitbox != null)
            attackHitbox.DisableHitbox();
    }

    private void SetTelegraphVisual(bool active)
    {
        if (telegraphIndicator != null)
            telegraphIndicator.SetActive(active);
    }

    private void SetUnparryableVisual(bool active)
    {
        if (unparryableIndicator != null)
            unparryableIndicator.SetActive(active);
    }

    private void UpdatePostureRegen()
    {
        if (IsParryStaggered || currentPosture <= 0f)
            return;

        if (postureRegenDelayTimer > 0f)
        {
            postureRegenDelayTimer -= Time.deltaTime;
            return;
        }

        currentPosture = Mathf.Max(0f, currentPosture - postureRegenRate * Time.deltaTime);
    }

    private void SetStaggerVisual(bool active)
    {
        if (staggerIndicator != null)
            staggerIndicator.SetActive(active);
    }

    private bool TryClaimAttackToken()
    {
        if (!useSharedAttackToken)
            return true;

        if (Time.time < nextGlobalAttackAllowedTime && activeAttackerToken != this)
            return false;

        if (activeAttackerToken == null || !activeAttackerToken.isActiveAndEnabled || activeAttackerToken.currentState == EnemyState.Dead)
        {
            activeAttackerToken = this;
            return true;
        }

        return activeAttackerToken == this;
    }

    private void ReleaseAttackToken()
    {
        if (activeAttackerToken == this)
        {
            activeAttackerToken = null;
            nextGlobalAttackAllowedTime = Time.time + globalTokenCooldown;
        }
    }

    private bool CanUseNavMesh => agent != null && agent.enabled && agent.isOnNavMesh;

    private void MoveTowardPlayer()
    {
        if (CanUseNavMesh)
        {
            agent.isStopped = false;
            agent.speed = moveSpeed;
            agent.SetDestination(playerTransform.position);
            float normalizedSpeed = moveSpeed > 0.01f ? Mathf.Clamp01(agent.velocity.magnitude / moveSpeed) : 0f;
            SetAnimatorSpeed(normalizedSpeed);
            return;
        }

        // Respaldo si el NavMesh aun no se ha horneado en la escena
        if (!warnedNoNavMesh)
        {
            warnedNoNavMesh = true;
            Debug.LogWarning("[EnemyAI] No hay NavMesh horneado en la escena todavia. Usando movimiento directo de respaldo hasta hornear NavMesh.", this);
        }

        Vector3 toPlayer = playerTransform.position - transform.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude > 0.01f)
        {
            Vector3 dir = toPlayer.normalized;
            transform.position += dir * (moveSpeed * Time.deltaTime);
            FaceDirection(dir, turnSpeed);
            SetAnimatorSpeed(1f);
        }
    }

    private void StopMovement()
    {
        if (CanUseNavMesh)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }
    }

    private void ResumeMovement()
    {
        if (CanUseNavMesh)
            agent.isStopped = false;
    }

    private float GetHorizontalDistanceToPlayer()
    {
        Vector3 delta = playerTransform.position - transform.position;
        delta.y = 0f;
        return delta.magnitude;
    }

    private void FacePlayer(float speed)
    {
        if (playerTransform == null)
            return;

        Vector3 dir = playerTransform.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
            FaceDirection(dir.normalized, speed);
    }

    private void FaceDirection(Vector3 dir, float speed)
    {
        Quaternion targetRot = Quaternion.LookRotation(dir);
        if (speed >= 500f)
            transform.rotation = targetRot;
        else
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, speed * Time.deltaTime);
    }

    private void SetAnimatorSpeed(float value)
    {
        if (animator != null)
            animator.SetFloat(SpeedHash, value);
    }

    private void CrossFadeIfExists(int stateHash, float blend)
    {
        if (animator != null && animator.HasState(0, stateHash))
            animator.CrossFadeInFixedTime(stateHash, blend, 0, 0f);
    }

    private void ExitLoopingSpecialState()
    {
        if (animator == null || !animator.HasState(0, idleStateHash))
            return;

        AnimatorStateInfo cur = animator.GetCurrentAnimatorStateInfo(0);
        if (cur.shortNameHash == parryStaggerStateHash ||
            cur.shortNameHash == telegraphNormalStateHash ||
            cur.shortNameHash == telegraphHeavyStateHash)
        {
            animator.CrossFadeInFixedTime(idleStateHash, 0.14f, 0);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
