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
public class EnemyAI : MonoBehaviour
{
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

    [Header("Estados del Animator (AC_Enemy)")]
    [SerializeField] private string idleStateName = "Idle";
    [SerializeField] private string attackStateName = "Attack";
    [SerializeField] private string impactStateName = "Impact";
    [SerializeField] private string deathStateName = "Death";

    [Header("Coordinacion Multi-Enemigo (Turno Justo de Parry)")]
    [Tooltip("Evita que dos enemigos ataquen exactamente en el mismo milisegundo.")]
    [SerializeField] private bool useSharedAttackToken = true;
    [SerializeField] private float waitTurnCheckInterval = 0.35f;
    [SerializeField] private float globalTokenCooldown = 0.65f;

    public EnemyState CurrentState => currentState;
    public bool IsTelegraphing => currentState == EnemyState.Telegraph;
    public bool IsAttacking => currentState == EnemyState.Attack;
    public bool IsParryStaggered { get; private set; }
    public float ParryStaggerNormalized =>
        (currentState == EnemyState.Staggered && IsParryStaggered && currentStaggerTotal > 0.01f)
            ? Mathf.Clamp01(stateTimer / currentStaggerTotal)
            : 0f;
    public float TelegraphNormalized =>
        (currentState == EnemyState.Telegraph && telegraphDuration > 0.01f)
            ? 1f - Mathf.Clamp01(stateTimer / telegraphDuration)
            : 0f;

    public event Action<float> OnParryStaggered;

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
    private float turnWaitTimer;
    private bool warnedNoNavMesh;

    private int idleStateHash;
    private int attackStateHash;
    private int impactStateHash;
    private int deathStateHash;

    private void Awake()
    {
        enemyHealth = GetComponent<EnemyHealth>();
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();

        idleStateHash = Animator.StringToHash(idleStateName);
        attackStateHash = Animator.StringToHash(attackStateName);
        impactStateHash = Animator.StringToHash(impactStateName);
        deathStateHash = Animator.StringToHash(deathStateName);

        if (agent != null)
        {
            agent.speed = moveSpeed;
            agent.stoppingDistance = Mathf.Max(1.4f, attackRange - 0.35f);
        }

        SetTelegraphVisual(false);
        SetStaggerVisual(false);
        DisableHitbox();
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
        SetStaggerVisual(false);
        ReleaseAttackToken();
    }

    private void Update()
    {
        if (!GameStateManager.IsGameplayActive)
            return;

        if (currentState == EnemyState.Dead)
            return;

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

        // Pulso visual claro del indicador para leer el momento exacto del ataque (base del Parry)
        if (telegraphIndicator != null)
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
        if (nextState != EnemyState.Telegraph && nextState != EnemyState.Attack)
        {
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
                break;

            case EnemyState.Chase:
                ResumeMovement();
                break;

            case EnemyState.Telegraph:
                StopMovement();
                SetAnimatorSpeed(0f);
                stateTimer = telegraphDuration;
                SetTelegraphVisual(true);
                break;

            case EnemyState.Attack:
                StopMovement();
                SetAnimatorSpeed(0f);
                FacePlayer(999f);
                stateTimer = 1.8f;
                CrossFadeIfExists(attackStateHash, 0.08f);
                break;

            case EnemyState.Recover:
                StopMovement();
                SetAnimatorSpeed(0f);
                stateTimer = recoverDuration;
                break;

            case EnemyState.Staggered:
                StopMovement();
                SetAnimatorSpeed(0f);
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
    /// Aturde al enemigo tras un Parry perfecto: corta inmediatamente su ataque y lo deja expuesto a Contraataque.
    /// </summary>
    public void ApplyParryStagger(float duration)
    {
        if (currentState == EnemyState.Dead)
            return;

        DisableHitbox();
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
            IsParryStaggered = false;
            SetStaggerVisual(false);
            ApplyStagger(counterHitStaggerDuration);
            return;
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
            attackHitbox.EnableHitbox(attackDamage, gameObject, 1);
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

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
