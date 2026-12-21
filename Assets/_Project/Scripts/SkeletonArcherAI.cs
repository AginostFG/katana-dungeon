using System;
using UnityEngine;
using UnityEngine.AI;

public enum ArcherState
{
    Idle,
    Positioning,
    AimTelegraph,
    Shoot,
    Recover,
    Staggered,
    Dead
}

/// <summary>
/// IA del arquetipo Arquero Esqueleto (distancia media):
/// Mantiene separacion tactica usando NavMesh, busca linea de vision alrededor de pilares,
/// telegrafia claramente su disparo con un pulso naranja y dispara flechas recicladas del ArrowPool.
/// </summary>
[RequireComponent(typeof(EnemyHealth))]
public class SkeletonArcherAI : MonoBehaviour, ICombatEnemyHUD
{
    [Header("Datos (ScriptableObject Opcional)")]
    [SerializeField] private EnemyStatsSO statsProfile;

    [Header("Rango y Posicionamiento Tactico")]
    [SerializeField] private float detectionRange = 22f;
    [SerializeField] private float preferredMinRange = 5.2f;
    [SerializeField] private float maxShootRange = 15.5f;
    [SerializeField] private float moveSpeed = 3.25f;
    [SerializeField] private float turnSpeed = 9.0f;
    [SerializeField] private float maxRetreatTimeBeforeShot = 1.25f;

    [Header("Disparo y Telegrafiado")]
    [SerializeField] private Transform bowMuzzlePoint;
    [SerializeField] private float arrowSpeed = 16.5f;
    [SerializeField] private float arrowDamage = 14f;
    [SerializeField] private float aimTelegraphDuration = 0.78f;
    [SerializeField] private float shootFollowThroughDuration = 0.40f;
    [SerializeField] private float recoverDuration = 1.45f;
    [SerializeField] private float hitStaggerDuration = 0.42f;
    [SerializeField] private float counterHitStaggerDuration = 0.90f;
    [SerializeField] private GameObject telegraphIndicator;

    [Header("Estados del Animator (AC_Enemy)")]
    [SerializeField] private string idleStateName = "Idle";
    [SerializeField] private string aimDrawStateName = "Archer_Aim_Draw";
    [SerializeField] private string shootReleaseStateName = "Archer_Shoot_Release";
    [SerializeField] private string attackStateName = "Attack";
    [SerializeField] private string impactStateName = "Impact";
    [SerializeField] private string deathStateName = "Death";

    public static event Action<Vector3> OnAnyArrowShot;

    // Implementacion de ICombatEnemyHUD (SOLID: desacoplado de la UI y Lock-On)
    public string DisplayName => statsProfile != null && !string.IsNullOrEmpty(statsProfile.displayName)
        ? statsProfile.displayName
        : "ARQUERO ESQUELETO";
    public bool IsTelegraphing => currentState == ArcherState.AimTelegraph;
    public bool IsCurrentAttackUnparryable => false;
    public bool IsParryStaggered => false;
    public float TelegraphNormalized =>
        (currentState == ArcherState.AimTelegraph && aimTelegraphDuration > 0.01f)
            ? 1f - Mathf.Clamp01(stateTimer / aimTelegraphDuration)
            : 0f;
    public float PostureNormalized => 0f;
    public float ParryStaggerNormalized => 0f;
    public bool UsesMultiParryPosture => false;
    public string TelegraphWarningText => "¡FLECHA ENTRANTE! — HAZ PARRY PARA DEVOLVERLA";
    public string IdleGuardLabelText => "ARQUERO A DISTANCIA (USA PILARES O PARRY)";

    private static readonly int SpeedHash = Animator.StringToHash("Speed");

    private EnemyHealth enemyHealth;
    private NavMeshAgent agent;
    private Animator animator;
    private Transform playerTransform;

    private ArcherState currentState = ArcherState.Idle;
    private float stateTimer;
    private float retreatTimer;

    private int idleStateHash;
    private int aimDrawStateHash;
    private int shootReleaseStateHash;
    private int attackStateHash;
    private int impactStateHash;
    private int deathStateHash;

    private void Awake()
    {
        ApplyStatsProfile();

        enemyHealth = GetComponent<EnemyHealth>();
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();

        idleStateHash = Animator.StringToHash(idleStateName);
        aimDrawStateHash = Animator.StringToHash(aimDrawStateName);
        shootReleaseStateHash = Animator.StringToHash(shootReleaseStateName);
        attackStateHash = Animator.StringToHash(attackStateName);
        impactStateHash = Animator.StringToHash(impactStateName);
        deathStateHash = Animator.StringToHash(deathStateName);

        if (agent != null)
        {
            agent.speed = moveSpeed;
            agent.stoppingDistance = 0.4f;
        }

        SetTelegraphVisual(false);
    }

    public void ApplyStatsProfileOverride(EnemyStatsSO profile)
    {
        if (profile == null)
            return;

        statsProfile = profile;
        ApplyStatsProfile();
        if (agent != null)
            agent.speed = moveSpeed;
    }

    public void AlertToPlayer()
    {
        detectionRange = Mathf.Max(detectionRange, 36f);
        if (currentState == ArcherState.Idle)
            EnterState(ArcherState.Positioning);
    }

    private void ApplyStatsProfile()
    {
        if (statsProfile == null)
            return;

        detectionRange = Mathf.Max(14f, statsProfile.detectionRange);
        moveSpeed = statsProfile.moveSpeed;
        arrowDamage = statsProfile.attackDamage;
        aimTelegraphDuration = Mathf.Max(0.45f, statsProfile.telegraphDuration);
        recoverDuration = Mathf.Max(0.85f, statsProfile.recoverDuration);

        if (statsProfile.modelScale > 0.1f)
            transform.localScale = Vector3.one * statsProfile.modelScale;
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
        SetTelegraphVisual(false);
    }

    private void Update()
    {
        if (!GameStateManager.IsGameplayActive || currentState == ArcherState.Dead)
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
            case ArcherState.Idle:
                UpdateIdle();
                break;
            case ArcherState.Positioning:
                UpdatePositioning();
                break;
            case ArcherState.AimTelegraph:
                UpdateAimTelegraph();
                break;
            case ArcherState.Shoot:
                UpdateShoot();
                break;
            case ArcherState.Recover:
                UpdateRecover();
                break;
            case ArcherState.Staggered:
                UpdateStaggered();
                break;
        }
    }

    private void UpdateIdle()
    {
        StopMovement();
        SetAnimatorSpeed(0f);

        if (GetHorizontalDistanceToPlayer() <= detectionRange)
            EnterState(ArcherState.Positioning);
    }

    private void UpdatePositioning()
    {
        float dist = GetHorizontalDistanceToPlayer();
        bool hasLOS = HasLineOfSightToPlayer();

        // 1. Demasiado lejos o tapado por un pilar -> acercarse para conseguir angulo limpio
        if (dist > maxShootRange || !hasLOS)
        {
            retreatTimer = 0f;
            MoveToPoint(playerTransform.position);
            return;
        }

        // 2. Jugador demasiado cerca -> retrocede brevemente (pero no se queda atascado en esquinas)
        if (dist < preferredMinRange && retreatTimer < maxRetreatTimeBeforeShot)
        {
            retreatTimer += Time.deltaTime;
            Vector3 away = transform.position - playerTransform.position;
            away.y = 0f;
            Vector3 retreatDir = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
            Vector3 desiredPoint = transform.position + retreatDir * 4.5f;

            if (NavMesh.SamplePosition(desiredPoint, out NavMeshHit navHit, 3.0f, NavMesh.AllAreas))
            {
                MoveToPoint(navHit.position);
                return;
            }
        }

        // 3. En rango ideal con linea de vision -> tensar arco y telegrafiar!
        retreatTimer = 0f;
        EnterState(ArcherState.AimTelegraph);
    }

    private void UpdateAimTelegraph()
    {
        StopMovement();
        SetAnimatorSpeed(0f);
        FacePlayer(turnSpeed * 1.35f);

        if (telegraphIndicator != null)
        {
            float pulse = 1f + 0.28f * Mathf.Sin(Time.time * 30f);
            telegraphIndicator.transform.localScale = Vector3.one * (0.28f * pulse);
        }

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            EnterState(ArcherState.Shoot);
        }
    }

    private void UpdateShoot()
    {
        StopMovement();
        SetAnimatorSpeed(0f);
        FacePlayer(turnSpeed * 0.6f);

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            EnterState(ArcherState.Recover);
        }
    }

    private void UpdateRecover()
    {
        StopMovement();
        SetAnimatorSpeed(0f);
        FacePlayer(turnSpeed * 0.7f);

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            EnterState(ArcherState.Positioning);
        }
    }

    private void UpdateStaggered()
    {
        StopMovement();
        SetAnimatorSpeed(0f);

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            EnterState(ArcherState.Positioning);
        }
    }

    private void EnterState(ArcherState next)
    {
        if (currentState == ArcherState.Dead)
            return;

        SetTelegraphVisual(false);
        currentState = next;

        switch (next)
        {
            case ArcherState.Idle:
                StopMovement();
                SetAnimatorSpeed(0f);
                break;

            case ArcherState.Positioning:
                ResumeMovement();
                ExitAimDrawIfNeeded();
                break;

            case ArcherState.AimTelegraph:
                StopMovement();
                SetAnimatorSpeed(0f);
                stateTimer = aimTelegraphDuration;
                SetTelegraphVisual(true);
                CrossFadeIfExists(aimDrawStateHash, 0.08f);
                break;

            case ArcherState.Shoot:
                StopMovement();
                SetAnimatorSpeed(0f);
                FacePlayer(999f);
                stateTimer = shootFollowThroughDuration;
                if (animator != null && animator.HasState(0, shootReleaseStateHash))
                    CrossFadeIfExists(shootReleaseStateHash, 0.03f);
                else
                    CrossFadeIfExists(attackStateHash, 0.08f);
                FireArrowAtPlayer();
                break;

            case ArcherState.Recover:
                StopMovement();
                SetAnimatorSpeed(0f);
                stateTimer = recoverDuration;
                break;

            case ArcherState.Staggered:
                StopMovement();
                SetAnimatorSpeed(0f);
                CrossFadeIfExists(impactStateHash, 0.06f);
                break;

            case ArcherState.Dead:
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

    private void FireArrowAtPlayer()
    {
        if (ArrowPool.Instance == null || playerTransform == null)
            return;

        Vector3 spawnPos = bowMuzzlePoint != null
            ? bowMuzzlePoint.position
            : transform.position + Vector3.up * 1.35f + transform.forward * 0.55f;

        Vector3 targetChest = playerTransform.position + Vector3.up * 1.15f;
        Vector3 aimDir = (targetChest - spawnPos).normalized;

        ArrowPool.Instance.SpawnArrow(spawnPos, aimDir, arrowSpeed, arrowDamage, gameObject);
        OnAnyArrowShot?.Invoke(spawnPos);
    }

    private bool HasLineOfSightToPlayer()
    {
        if (playerTransform == null)
            return false;

        Vector3 origin = transform.position + Vector3.up * 1.35f;
        Vector3 target = playerTransform.position + Vector3.up * 1.15f;
        Vector3 delta = target - origin;
        float dist = delta.magnitude;
        if (dist < 0.2f)
            return true;

        RaycastHit[] hits = Physics.RaycastAll(origin, delta / dist, dist, ~0, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null)
                continue;
            if (c.transform.IsChildOf(transform))
                continue;
            if (c.GetComponentInParent<PlayerHealth>() != null)
                return true;
            if (c.GetComponentInParent<EnemyHealth>() != null)
                continue; // No bloquea vision por otros esqueletos

            // Un pilar o muro bloquea la linea de tiro
            return false;
        }

        return true;
    }

    private void HandleDamaged(DamageInfo info)
    {
        if (enemyHealth != null && enemyHealth.IsDead)
            return;

        stateTimer = info.isCounterAttack ? counterHitStaggerDuration : hitStaggerDuration;
        EnterState(ArcherState.Staggered);
    }

    private void HandleDied()
    {
        EnterState(ArcherState.Dead);
    }

    private bool CanUseNavMesh => agent != null && agent.enabled && agent.isOnNavMesh;

    private void MoveToPoint(Vector3 destination)
    {
        if (CanUseNavMesh)
        {
            agent.isStopped = false;
            agent.speed = moveSpeed;
            agent.SetDestination(destination);
            float norm = moveSpeed > 0.01f ? Mathf.Clamp01(agent.velocity.magnitude / moveSpeed) : 0f;
            SetAnimatorSpeed(norm);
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
        if (dir.sqrMagnitude <= 0.001f)
            return;

        Quaternion targetRot = Quaternion.LookRotation(dir.normalized);
        transform.rotation = speed >= 500f
            ? targetRot
            : Quaternion.Slerp(transform.rotation, targetRot, speed * Time.deltaTime);
    }

    private void SetTelegraphVisual(bool active)
    {
        if (telegraphIndicator != null)
            telegraphIndicator.SetActive(active);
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

    private void ExitAimDrawIfNeeded()
    {
        if (animator == null || !animator.HasState(0, idleStateHash))
            return;

        AnimatorStateInfo cur = animator.GetCurrentAnimatorStateInfo(0);
        if (cur.shortNameHash == aimDrawStateHash)
            animator.CrossFadeInFixedTime(idleStateHash, 0.12f, 0);
    }
}
