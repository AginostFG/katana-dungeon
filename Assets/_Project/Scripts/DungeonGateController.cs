using System;
using UnityEngine;

/// <summary>
/// Controlador de la Reja Levadiza del Portal Norte:
/// Eleva y baja suavemente los barrotes de hierro dentro del arco de piedra
/// (ajustando la escala vertical para que los barrotes se oculten dentro del dintel sin sobresalir).
/// </summary>
public class DungeonGateController : MonoBehaviour
{
    [Header("Referencias de la Reja")]
    [SerializeField] private Transform portcullisTransform;
    [SerializeField] private Collider gateBlockerCollider;

    [Header("Animacion Vertical")]
    [SerializeField] private float closedLocalY = 0f;
    [SerializeField] private float openLocalY = 3.45f;
    [SerializeField] private float lintelCeilingY = 4.65f;
    [SerializeField] private float portcullisFullHeight = 4.28f;
    [SerializeField] private float openDuration = 1.45f;

    public bool IsOpen => targetProgress >= 0.5f;

    public static event Action<bool> OnAnyGateMoved;

    private float currentProgress;
    private float targetProgress;
    private float autoCloseTimer;
    private bool pendingAutoClose;
    private Vector3 initialLocalPos;
    private Vector3 initialLocalScale = Vector3.one;

    private void Awake()
    {
        if (portcullisTransform != null)
        {
            initialLocalPos = portcullisTransform.localPosition;
            initialLocalScale = portcullisTransform.localScale;
        }
        ApplyGateTransform(0f);
    }

    private void Update()
    {
        if (!GameStateManager.IsGameplayActive)
            return;

        if (pendingAutoClose)
        {
            autoCloseTimer -= Time.deltaTime;
            if (autoCloseTimer <= 0f)
            {
                pendingAutoClose = false;
                CloseGate();
            }
        }

        if (!Mathf.Approximately(currentProgress, targetProgress))
        {
            float step = openDuration > 0.05f ? Time.deltaTime / openDuration : 1f;
            currentProgress = Mathf.MoveTowards(currentProgress, targetProgress, step);
            ApplyGateTransform(currentProgress);
        }
    }

    public void OpenGate()
    {
        pendingAutoClose = false;
        if (targetProgress < 0.5f)
            OnAnyGateMoved?.Invoke(true);

        targetProgress = 1f;
        if (gateBlockerCollider != null)
            gateBlockerCollider.enabled = false;
    }

    public void CloseGate()
    {
        pendingAutoClose = false;
        if (targetProgress > 0.5f)
            OnAnyGateMoved?.Invoke(false);

        targetProgress = 0f;
        if (gateBlockerCollider != null)
            gateBlockerCollider.enabled = true;
    }

    /// <summary>
    /// Abre la reja con sonido de cadenas para dar paso a una oleada y la vuelve a bajar despues.
    /// </summary>
    public void OpenForWaveRelease(float holdOpenSeconds = 3.2f)
    {
        OpenGate();
        pendingAutoClose = true;
        autoCloseTimer = Mathf.Max(1.0f, holdOpenSeconds);
    }

    private void ApplyGateTransform(float progress)
    {
        if (portcullisTransform == null)
            return;

        float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress));
        float yPos = Mathf.Lerp(closedLocalY, openLocalY, eased);

        Vector3 pos = initialLocalPos;
        pos.y = yPos;
        portcullisTransform.localPosition = pos;

        // Oculta la parte superior de los barrotes dentro del dintel de piedra al subir
        float remainingSpace = Mathf.Max(0.4f, lintelCeilingY - yPos);
        float scaleY = Mathf.Clamp(remainingSpace / Mathf.Max(0.5f, portcullisFullHeight), 0.26f, 1.0f);
        portcullisTransform.localScale = new Vector3(initialLocalScale.x, initialLocalScale.y * scaleY, initialLocalScale.z);
    }
}
