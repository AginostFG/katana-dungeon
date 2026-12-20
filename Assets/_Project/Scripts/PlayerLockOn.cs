using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Sistema de Lock-On / Fijar Objetivo (Tab o Clic Central; Q cambia de objetivo).
/// Orienta suavemente la camara orbital sobre el hombro hacia el enemigo fijado y permite combate strafe.
/// </summary>
public class PlayerLockOn : MonoBehaviour
{
    [Header("Deteccion y Alcance")]
    [SerializeField] private float acquireRange = 17f;
    [SerializeField] private float maxBreakDistance = 22f;
    [SerializeField] private float targetChestHeight = 1.25f;

    [Header("Seguimiento de Camara (Cinemachine 3)")]
    [SerializeField] private CinemachineOrbitalFollow orbitalFollow;
    [SerializeField] private float cameraYawFollowSpeed = 9.0f;
    [SerializeField] private float lockedVerticalAngle = 11f;
    [SerializeField] private float cameraPitchFollowSpeed = 4.0f;
    [Tooltip("Angulo deseado entre el heroe (tercio izq. ~18.5°) y el enemigo fijado. 21°-24° coloca al enemigo en el centro-derecha sin que el heroe lo tape.")]
    [SerializeField] private float lockOnScreenTargetAngleDeg = 22.5f;

    public bool IsLockedOn => currentTarget != null && !currentTarget.IsDead && currentTarget.gameObject.activeInHierarchy;
    public EnemyHealth CurrentTarget => IsLockedOn ? currentTarget : null;
    public EnemyAI CurrentTargetAI => IsLockedOn ? currentTargetAI : null;
    public ICombatEnemyHUD CurrentTargetHUD => IsLockedOn ? currentTargetHUD : null;
    public Vector3 TargetFocusWorldPosition => IsLockedOn
        ? currentTarget.transform.position + Vector3.up * (targetChestHeight * currentTarget.transform.localScale.y)
        : Vector3.zero;

    public event Action<EnemyHealth> OnLockTargetChanged;

    private InputAction lockToggleAction;
    private InputAction switchTargetAction;
    private Transform mainCamTransform;
    private EnemyHealth currentTarget;
    private EnemyAI currentTargetAI;
    private ICombatEnemyHUD currentTargetHUD;

    private void Awake()
    {
        if (orbitalFollow == null)
            orbitalFollow = FindAnyObjectByType<CinemachineOrbitalFollow>();

        if (Camera.main != null)
            mainCamTransform = Camera.main.transform;

        lockToggleAction = new InputAction("LockOnToggle", InputActionType.Button);
        lockToggleAction.AddBinding("<Keyboard>/tab");
        lockToggleAction.AddBinding("<Mouse>/middleButton");

        switchTargetAction = new InputAction("SwitchLockTarget", InputActionType.Button);
        switchTargetAction.AddBinding("<Keyboard>/q");
    }

    private void OnEnable()
    {
        lockToggleAction.Enable();
        switchTargetAction.Enable();
    }

    private void OnDisable()
    {
        lockToggleAction.Disable();
        switchTargetAction.Disable();
        ClearTarget();
    }

    private void OnDestroy()
    {
        lockToggleAction.Dispose();
        switchTargetAction.Dispose();
    }

    private void Update()
    {
        if (!GameStateManager.IsGameplayActive)
            return;

        if (mainCamTransform == null && Camera.main != null)
            mainCamTransform = Camera.main.transform;

        if (lockToggleAction.WasPressedThisFrame())
        {
            if (IsLockedOn)
                ClearTarget();
            else
                AcquireBestTarget(excludeCurrent: false);
        }
        else if (IsLockedOn && switchTargetAction.WasPressedThisFrame())
        {
            AcquireBestTarget(excludeCurrent: true);
        }

        ValidateCurrentTarget();
    }

    private void LateUpdate()
    {
        if (!GameStateManager.IsGameplayActive || !IsLockedOn || orbitalFollow == null)
            return;

        Vector3 toTarget = currentTarget.transform.position - transform.position;
        toTarget.y = 0f;
        float dist = toTarget.magnitude;
        if (dist < 0.2f)
            return;

        float baseYawToEnemy = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;

        // Compensacion exacta de paralaje para camara sobre el hombro derecho (ScreenPosition.x = -0.20):
        // Coloca al heroe a la izquierda y al enemigo fijado en el CENTRO / CENTRO-DERECHA de pantalla!
        float camRadius = orbitalFollow.Orbits.Center.Radius > 0.1f ? orbitalFollow.Orbits.Center.Radius : 1.85f;
        float phiDeg = lockOnScreenTargetAngleDeg;
        for (int i = 0; i < 4; i++)
        {
            float phiRad = phiDeg * Mathf.Deg2Rad;
            float parallaxDeg = Mathf.Atan2(camRadius * Mathf.Sin(phiRad), dist + camRadius * Mathf.Cos(phiRad)) * Mathf.Rad2Deg;
            phiDeg = Mathf.Clamp(lockOnScreenTargetAngleDeg + parallaxDeg, 16f, 46f);
        }

        float desiredYaw = baseYawToEnemy - phiDeg;
        float currentYaw = orbitalFollow.HorizontalAxis.Value;
        float nextYaw = Mathf.LerpAngle(currentYaw, desiredYaw, cameraYawFollowSpeed * Time.deltaTime);

        var hAxis = orbitalFollow.HorizontalAxis;
        hAxis.Value = nextYaw;
        orbitalFollow.HorizontalAxis = hAxis;

        var vAxis = orbitalFollow.VerticalAxis;
        vAxis.Value = Mathf.Lerp(vAxis.Value, lockedVerticalAngle, cameraPitchFollowSpeed * Time.deltaTime);
        orbitalFollow.VerticalAxis = vAxis;
    }

    public Vector3 GetHorizontalDirectionToTarget()
    {
        if (!IsLockedOn)
            return Vector3.zero;

        Vector3 dir = currentTarget.transform.position - transform.position;
        dir.y = 0f;
        return dir.sqrMagnitude > 0.001f ? dir.normalized : transform.forward;
    }

    private void ValidateCurrentTarget()
    {
        if (currentTarget == null)
            return;

        bool invalid = !currentTarget.gameObject.activeInHierarchy || currentTarget.IsDead;
        if (!invalid)
        {
            float dist = Vector3.Distance(transform.position, currentTarget.transform.position);
            if (dist > maxBreakDistance)
                invalid = true;
        }

        if (invalid)
        {
            // Al derrotar al objetivo fijado, intenta pasar automaticamente al siguiente enemigo vivo cercano
            EnemyHealth previous = currentTarget;
            currentTarget = null;
            currentTargetAI = null;
            currentTargetHUD = null;

            if (!AcquireBestTarget(excludeCurrent: false, ignored: previous))
            {
                OnLockTargetChanged?.Invoke(null);
            }
        }
    }

    private bool AcquireBestTarget(bool excludeCurrent, EnemyHealth ignored = null)
    {
        EnemyHealth[] candidates = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
        EnemyHealth best = null;
        float bestScore = float.MaxValue;

        Vector3 camFwd = mainCamTransform != null ? mainCamTransform.forward : transform.forward;
        camFwd.y = 0f;
        if (camFwd.sqrMagnitude > 0.001f) camFwd.Normalize();

        for (int i = 0; i < candidates.Length; i++)
        {
            EnemyHealth c = candidates[i];
            if (c == null || !c.gameObject.activeInHierarchy || c.IsDead)
                continue;
            if (excludeCurrent && c == currentTarget)
                continue;
            if (ignored != null && c == ignored)
                continue;

            Vector3 toEnemy = c.transform.position - transform.position;
            toEnemy.y = 0f;
            float dist = toEnemy.magnitude;
            if (dist > acquireRange || dist < 0.05f)
                continue;

            float angle = Vector3.Angle(camFwd, toEnemy / dist);
            // Pondera distancia y alineacion con el centro de pantalla
            float score = dist + angle * 0.12f;
            if (score < bestScore)
            {
                bestScore = score;
                best = c;
            }
        }

        if (best != null)
        {
            SetTarget(best);
            return true;
        }

        return false;
    }

    private void SetTarget(EnemyHealth target)
    {
        if (currentTarget == target)
            return;

        currentTarget = target;
        currentTargetAI = target != null ? target.GetComponent<EnemyAI>() : null;
        currentTargetHUD = target != null ? target.GetComponent<ICombatEnemyHUD>() : null;
        OnLockTargetChanged?.Invoke(currentTarget);
    }

    public void ClearTarget()
    {
        if (currentTarget == null)
            return;

        currentTarget = null;
        currentTargetAI = null;
        currentTargetHUD = null;
        OnLockTargetChanged?.Invoke(null);
    }
}
