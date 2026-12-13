using UnityEngine;
using UnityEngine.InputSystem;

public enum AttackHitboxType
{
    Weapon,
    Kick
}

[System.Serializable]
public struct AttackData
{
    public string stateName;
    public float damage;
    public float lungeSpeed;
    public float lungeDuration;
    public float transitionDuration;
    public AttackHitboxType hitboxType;
}

public class PlayerCombat : MonoBehaviour
{
    [Header("Hitboxes")]
    [SerializeField] private WeaponHitbox weaponHitbox;
    [Tooltip("Opcional: hitbox para el golpe 3 (patada). Si se deja vacio, usa weaponHitbox como respaldo.")]
    [SerializeField] private WeaponHitbox kickHitbox;

    [Header("Combo de 3 golpes")]
    [SerializeField] private AttackData[] comboAttacks = new AttackData[]
    {
        new AttackData
        {
            stateName = "Great Sword Slash",
            damage = 20f,
            lungeSpeed = 4.5f,
            lungeDuration = 0.16f,
            transitionDuration = 0.06f,
            hitboxType = AttackHitboxType.Weapon
        },
        new AttackData
        {
            stateName = "Great Sword Slash2",
            damage = 25f,
            lungeSpeed = 5.5f,
            lungeDuration = 0.18f,
            transitionDuration = 0.08f,
            hitboxType = AttackHitboxType.Weapon
        },
        new AttackData
        {
            stateName = "Great Sword Kick",
            damage = 35f,
            lungeSpeed = 6.5f,
            lungeDuration = 0.20f,
            transitionDuration = 0.08f,
            hitboxType = AttackHitboxType.Kick
        }
    };

    [Header("Timing y Cancelacion")]
    [SerializeField] private float inputBufferTime = 0.25f;
    [SerializeField] private string dashCancelStateName = "Great Sword Run";
    [SerializeField] private float dashCancelBlendDuration = 0.08f;

    public bool IsAttacking { get; private set; }
    public Vector3 AttackMoveVelocity { get; private set; }
    public int CurrentComboStep => currentComboIndex + 1;

    private Animator animator;
    private PlayerMovement playerMovement;
    private InputAction attackAction;

    private int dashCancelStateHash;
    private int currentComboIndex = -1;
    private int currentAttackStateHash;
    private bool canAcceptCombo;
    private float attackBufferTimer;
    private float attackElapsedTime;

    private float lungeTimer;
    private float currentLungeSpeed;
    private float currentLungeDuration;
    private Vector3 lungeDirection;

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        playerMovement = GetComponent<PlayerMovement>();
        dashCancelStateHash = Animator.StringToHash(dashCancelStateName);

        attackAction = new InputAction("Attack", InputActionType.Button);
        attackAction.AddBinding("<Mouse>/leftButton");
    }

    private void Start()
    {
        ValidateAnimatorStates();
        DisableAllHitboxes();
    }

    private void OnEnable()
    {
        attackAction.Enable();
    }

    private void OnDisable()
    {
        attackAction.Disable();
        DisableAllHitboxes();
    }

    private void OnDestroy()
    {
        attackAction.Dispose();
    }

    private void Update()
    {
        if (animator == null || comboAttacks == null || comboAttacks.Length == 0)
            return;

        if (attackBufferTimer > 0f)
            attackBufferTimer -= Time.deltaTime;

        if (attackAction.WasPressedThisFrame())
            attackBufferTimer = inputBufferTime;

        UpdateAttackLunge();
        TryConsumeBufferedAttack();
        UpdateAttackFailsafe();
    }

    private void UpdateAttackLunge()
    {
        if (lungeTimer > 0f)
        {
            lungeTimer -= Time.deltaTime;
            float normalizedRemaining = Mathf.Clamp01(lungeTimer / Mathf.Max(0.01f, currentLungeDuration));
            AttackMoveVelocity = lungeDirection * (currentLungeSpeed * normalizedRemaining);
        }
        else
        {
            AttackMoveVelocity = Vector3.zero;
        }
    }

    private void TryConsumeBufferedAttack()
    {
        if (attackBufferTimer <= 0f)
            return;

        if (playerMovement != null && playerMovement.IsDashing)
            return;

        if (!IsAttacking)
        {
            attackBufferTimer = 0f;
            StartAttack(0);
        }
        else if (canAcceptCombo && currentComboIndex + 1 < comboAttacks.Length)
        {
            attackBufferTimer = 0f;
            StartAttack(currentComboIndex + 1);
        }
    }

    private void UpdateAttackFailsafe()
    {
        if (!IsAttacking)
            return;

        attackElapsedTime += Time.deltaTime;

        // Respaldo: si la animacion salio del estado de ataque sin evento AE_AttackEnd,
        // devolvemos el control para nunca quedar bloqueados.
        if (attackElapsedTime > 0.15f && !IsAnimatorInCurrentAttackState())
        {
            EndAttack();
            return;
        }

        if (attackElapsedTime > 2.5f)
        {
            EndAttack();
        }
    }

    private void StartAttack(int comboIndex)
    {
        DisableAllHitboxes();

        currentComboIndex = comboIndex;
        AttackData attack = comboAttacks[comboIndex];
        currentAttackStateHash = Animator.StringToHash(attack.stateName);

        IsAttacking = true;
        canAcceptCombo = false;
        attackElapsedTime = 0f;

        // Permite reorientar al personaje hacia WASD al iniciar cada golpe del combo.
        if (playerMovement != null)
        {
            Vector3 desiredDir = playerMovement.GetMoveInputDirection();
            if (desiredDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(desiredDir.normalized);
            }
        }

        lungeDirection = transform.forward;
        currentLungeSpeed = attack.lungeSpeed;
        currentLungeDuration = attack.lungeDuration;
        lungeTimer = attack.lungeDuration;

        animator.CrossFadeInFixedTime(currentAttackStateHash, attack.transitionDuration, 0, 0f);
    }

    /// <summary>
    /// Cancela el ataque inmediatamente (por ejemplo, al hacer Dash).
    /// </summary>
    public void CancelAttack()
    {
        if (!IsAttacking)
            return;

        EndAttack();

        if (animator != null && animator.HasState(0, dashCancelStateHash))
        {
            animator.CrossFadeInFixedTime(dashCancelStateHash, dashCancelBlendDuration, 0);
        }
    }

    // --- Callbacks llamados por PlayerAnimationEvents ---

    public void OnEnableHitboxEvent()
    {
        if (!IsAttacking || IsTransitioningIntoCurrentAttack() || currentComboIndex < 0 || currentComboIndex >= comboAttacks.Length)
            return;

        AttackData attack = comboAttacks[currentComboIndex];
        WeaponHitbox activeHitbox = ResolveHitbox(attack.hitboxType);

        if (activeHitbox != null)
        {
            activeHitbox.EnableHitbox(attack.damage, gameObject, CurrentComboStep);
        }
        else
        {
            Debug.LogWarning("[PlayerCombat] Se disparo AE_EnableHitbox pero no hay WeaponHitbox asignado.", this);
        }
    }

    public void OnDisableHitboxEvent()
    {
        if (IsTransitioningIntoCurrentAttack())
            return;

        DisableAllHitboxes();
    }

    public void OnOpenComboWindowEvent()
    {
        if (!IsAttacking || IsTransitioningIntoCurrentAttack())
            return;

        canAcceptCombo = true;

        // Si el jugador ya habia hecho clic dentro del buffer, encadena en este mismo frame.
        TryConsumeBufferedAttack();
    }

    public void OnAttackEndEvent()
    {
        if (!IsAttacking || IsTransitioningIntoCurrentAttack())
            return;

        EndAttack();
    }

    private void EndAttack()
    {
        DisableAllHitboxes();
        IsAttacking = false;
        canAcceptCombo = false;
        currentComboIndex = -1;
        currentAttackStateHash = 0;
        attackBufferTimer = 0f;
        lungeTimer = 0f;
        AttackMoveVelocity = Vector3.zero;
    }

    private WeaponHitbox ResolveHitbox(AttackHitboxType type)
    {
        if (type == AttackHitboxType.Kick && kickHitbox != null)
            return kickHitbox;

        return weaponHitbox;
    }

    private void DisableAllHitboxes()
    {
        if (weaponHitbox != null)
            weaponHitbox.DisableHitbox();

        if (kickHitbox != null)
            kickHitbox.DisableHitbox();
    }

    private bool IsTransitioningIntoCurrentAttack()
    {
        if (animator == null || !animator.IsInTransition(0))
            return false;

        AnimatorStateInfo nextState = animator.GetNextAnimatorStateInfo(0);
        return nextState.shortNameHash == currentAttackStateHash;
    }

    private bool IsAnimatorInCurrentAttackState()
    {
        AnimatorStateInfo currentState = animator.GetCurrentAnimatorStateInfo(0);
        if (currentState.shortNameHash == currentAttackStateHash || currentState.IsTag("Attack"))
            return true;

        if (animator.IsInTransition(0))
        {
            AnimatorStateInfo nextState = animator.GetNextAnimatorStateInfo(0);
            if (nextState.shortNameHash == currentAttackStateHash || nextState.IsTag("Attack"))
                return true;
        }

        return false;
    }

    private void ValidateAnimatorStates()
    {
        if (animator == null || comboAttacks == null)
            return;

        for (int i = 0; i < comboAttacks.Length; i++)
        {
            int hash = Animator.StringToHash(comboAttacks[i].stateName);
            if (!animator.HasState(0, hash))
            {
                Debug.LogWarning(
                    $"[PlayerCombat] El estado '{comboAttacks[i].stateName}' (golpe #{i + 1}) " +
                    "no existe en Base Layer del Animator Controller.",
                    this
                );
            }
        }
    }
}
