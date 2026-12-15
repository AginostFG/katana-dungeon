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

    public bool IsDashing { get; private set; }
    public bool IsInvulnerable { get; private set; }

    public event Action OnDashStarted;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");

    private CharacterController controller;
    private Transform cameraTransform;
    private Animator animator;
    private PlayerCombat playerCombat;
    private PlayerParry playerParry;
    private PlayerLockOn playerLockOn;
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
        moveAction = InputSystem.actions?.FindAction("Move");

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
            playerCombat.CancelAttack();
        }

        if (playerParry != null && playerParry.IsInParryStance)
        {
            playerParry.CancelParry();
        }

        dashDirection = moveDir.sqrMagnitude > 0.01f ? moveDir.normalized : transform.forward;
        transform.rotation = Quaternion.LookRotation(dashDirection);

        IsDashing = true;
        IsInvulnerable = true;
        dashTimer = dashDuration;
        cooldownTimer = dashCooldown;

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