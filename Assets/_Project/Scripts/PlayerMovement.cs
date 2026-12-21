using System;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movimiento")]
    [SerializeField] private float moveSpeed = 6f;
    [SerializeField] private float rotationSpeed = 12f;
    [SerializeField] private float gravity = -20f;

    [Header("Dash (Esquive)")]
    [SerializeField] private float dashSpeed = 18f;
    [SerializeField] private float dashDuration = 0.18f;
    [SerializeField] private float dashCooldown = 0.8f;
    [SerializeField] private TrailRenderer dashTrail;

    [Header("Animacion Locomocion y Dash (Bloque 2)")]
    [SerializeField] private string dashStateName = "Katana_Dash";
    [SerializeField] private float dashAnimBlendDuration = 0.03f;
    [SerializeField] private float locomotionDampTime = 0.07f;

    public bool IsDashing { get; private set; }
    public bool IsInvulnerable { get; private set; }

    public event Action OnDashStarted;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveYHash = Animator.StringToHash("MoveY");

    private int dashStateHash;
    private bool hasMoveXParam;
    private bool hasMoveYParam;

    private CharacterController controller;
    private Transform cameraTransform;
    private Animator animator;
    private PlayerCombat playerCombat;
    private PlayerParry playerParry;
    private PlayerLockOn playerLockOn;
    private PlayerHealing playerHealing;
    private InputAction moveAction;
    private InputAction dashAction;

    private float verticalVelocity;
    private float dashTimer;
    private float cooldownTimer;
    private Vector3 dashDirection;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        cameraTransform = Camera.main.transform;
        animator = GetComponentInChildren<Animator>();
        playerCombat = GetComponent<PlayerCombat>();
        playerParry = GetComponent<PlayerParry>();
        playerLockOn = GetComponent<PlayerLockOn>();
        playerHealing = GetComponent<PlayerHealing>();
        moveAction = InputSystem.actions?.FindAction("Move");

        dashStateHash = Animator.StringToHash(dashStateName);
        CacheAnimatorParams();

        dashAction = new InputAction("Dash", InputActionType.Button);
        dashAction.AddBinding("<Keyboard>/leftShift");
        dashAction.AddBinding("<Keyboard>/space");
    }

    private void OnEnable()
    {
        if (moveAction != null && !moveAction.enabled)
            moveAction.Enable();

        dashAction.Enable();
    }

    private void OnDisable()
    {
        dashAction.Disable();
    }

    private void OnDestroy()
    {
        dashAction.Dispose();
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (dashTrail != null)
            dashTrail.emitting = false;
    }

    private void Update()
    {
        if (!GameStateManager.IsGameplayActive)
            return;

        if (cooldownTimer > 0f)
            cooldownTimer -= Time.deltaTime;

        Vector3 moveDir = GetCameraRelativeMoveDirection();

        if (!IsDashing && cooldownTimer <= 0f && dashAction.WasPressedThisFrame())
        {
            StartDash(moveDir);
        }

        Vector3 horizontalVelocity;

        if (IsDashing)
        {
            dashTimer -= Time.deltaTime;
            horizontalVelocity = dashDirection * dashSpeed;

            if (dashTimer <= 0f)
                EndDash();
        }
        else if (playerParry != null && playerParry.IsInParryStance)
        {
            horizontalVelocity = Vector3.zero;
        }
        else if (playerHealing != null && playerHealing.IsHealing)
        {
            // Paso lento/plantado al estrellar el frasco para sentir peso (cancelable al instante con Dash/Parry)
            horizontalVelocity = moveDir * (moveSpeed * 0.22f);
        }
        else if (playerCombat != null && playerCombat.IsAttacking)
        {
            horizontalVelocity = playerCombat.AttackMoveVelocity;
        }
        else
        {
            if (playerLockOn != null && playerLockOn.IsLockedOn)
            {
                // En modo Lock-On el heroe encara siempre al objetivo fijado (movimiento strafe)
                Vector3 toTarget = playerLockOn.GetHorizontalDirectionToTarget();
                if (toTarget.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(toTarget);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * 1.4f * Time.deltaTime);
                }
            }
            else if (moveDir.sqrMagnitude > 0.01f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(moveDir);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
            }

            horizontalVelocity = moveDir * moveSpeed;
        }

        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 finalVelocity = horizontalVelocity + (Vector3.up * verticalVelocity);
        controller.Move(finalVelocity * Time.deltaTime);

        if (animator != null)
        {
            bool lockedInParry = playerParry != null && playerParry.IsInParryStance;
            float animSpeed = IsDashing ? 1f : (lockedInParry ? 0f : moveDir.magnitude);
            animator.SetFloat(SpeedHash, animSpeed);

            if (hasMoveXParam && hasMoveYParam)
            {
                float targetX = 0f;
                float targetY = 0f;
                if (!lockedInParry && !IsDashing && moveDir.sqrMagnitude > 0.001f)
                {
                    if (playerLockOn != null && playerLockOn.IsLockedOn)
                    {
                        Vector3 localMove = transform.InverseTransformDirection(moveDir);
                        targetX = Mathf.Clamp(localMove.x, -1f, 1f);
                        targetY = Mathf.Clamp(localMove.z, -1f, 1f);
                    }
                    else
                    {
                        targetX = 0f;
                        targetY = Mathf.Clamp01(moveDir.magnitude);
                    }
                }

                animator.SetFloat(MoveXHash, targetX, locomotionDampTime, Time.deltaTime);
                animator.SetFloat(MoveYHash, targetY, locomotionDampTime, Time.deltaTime);
            }
        }
    }

    private void CacheAnimatorParams()
    {
        hasMoveXParam = false;
        hasMoveYParam = false;
        if (animator == null)
            return;

        AnimatorControllerParameter[] parameters = animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].nameHash == MoveXHash) hasMoveXParam = true;
            else if (parameters[i].nameHash == MoveYHash) hasMoveYParam = true;
        }
    }

    public Vector3 GetMoveInputDirection()
    {
        return GetCameraRelativeMoveDirection();
    }

    private Vector3 GetCameraRelativeMoveDirection()
    {
        Vector2 input = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;

        Vector3 camForward = cameraTransform.forward;
        Vector3 camRight = cameraTransform.right;
        camForward.y = 0f;
        camRight.y = 0f;
        camForward.Normalize();
        camRight.Normalize();

        Vector3 moveDir = camForward * input.y + camRight * input.x;
        if (moveDir.sqrMagnitude > 1f)
            moveDir.Normalize();

        return moveDir;
    }

    private void StartDash(Vector3 moveDir)
    {
        if (playerCombat != null && playerCombat.IsAttacking)
        {
            playerCombat.CancelAttack(playCancelAnim: false);
        }

        if (playerParry != null && playerParry.IsInParryStance)
        {
            playerParry.CancelParry();
        }

        if (playerHealing != null && playerHealing.IsHealing)
        {
            playerHealing.CancelHealing();
        }

        dashDirection = moveDir.sqrMagnitude > 0.01f ? moveDir.normalized : transform.forward;
        transform.rotation = Quaternion.LookRotation(dashDirection);

        IsDashing = true;
        IsInvulnerable = true;
        dashTimer = dashDuration;
        cooldownTimer = dashCooldown;

        if (animator != null && animator.HasState(0, dashStateHash))
        {
            animator.CrossFadeInFixedTime(dashStateHash, dashAnimBlendDuration, 0, 0f);
        }

        if (dashTrail != null)
            dashTrail.emitting = true;

        OnDashStarted?.Invoke();
    }

    private void EndDash()
    {
        IsDashing = false;
        IsInvulnerable = false;

        if (dashTrail != null)
            dashTrail.emitting = false;
    }
}