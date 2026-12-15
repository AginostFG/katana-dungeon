using UnityEngine;

/// <summary>
/// Controla pausas breves de impacto (Hitstop / Freeze-Frames) usando tiempo real sin escala
/// para que golpes pesados, Parries y Contraataques se sientan con peso y precision.
/// </summary>
public class HitstopController : MonoBehaviour
{
    [Header("Configuracion")]
    [Tooltip("Escala de tiempo durante el Hitstop (0.02 mantiene animacion y fisica congeladas casi al 100% sin romper deltas).")]
    [SerializeField] private float defaultFreezeScale = 0.02f;

    public bool IsHitstopActive => isHitstopActive;

    private float defaultFixedDeltaTime;
    private float hitstopTimer;
    private bool isHitstopActive;
    private bool isExternallyPaused;

    private void Awake()
    {
        defaultFixedDeltaTime = Time.fixedDeltaTime;
    }

    private void Update()
    {
        if (!isHitstopActive || isExternallyPaused)
            return;

        hitstopTimer -= Time.unscaledDeltaTime;
        if (hitstopTimer <= 0f)
        {
            EndHitstop();
        }
    }

    /// <summary>
    /// Dispara o extiende un Hitstop. Si ya hay uno activo, conserva la duracion mas larga.
    /// </summary>
    public void TriggerHitstop(float duration, float freezeScaleOverride = -1f)
    {
        if (duration <= 0f || isExternallyPaused)
            return;

        float targetScale = freezeScaleOverride >= 0f ? freezeScaleOverride : defaultFreezeScale;
        targetScale = Mathf.Clamp(targetScale, 0f, 1f);

        hitstopTimer = Mathf.Max(hitstopTimer, duration);
        isHitstopActive = true;

        Time.timeScale = targetScale;
        if (targetScale > 0.001f)
            Time.fixedDeltaTime = defaultFixedDeltaTime * targetScale;
    }

    /// <summary>
    /// Preparado para el Paso 9 (Menu de Pausa): evita que Hitstop y Pausa peleen por Time.timeScale.
    /// </summary>
    public void SetExternalPause(bool paused)
    {
        isExternallyPaused = paused;
        if (paused)
        {
            isHitstopActive = false;
            hitstopTimer = 0f;
            Time.timeScale = 0f;
        }
        else
        {
            RestoreNormalTime();
        }
    }

    private void EndHitstop()
    {
        isHitstopActive = false;
        hitstopTimer = 0f;
        RestoreNormalTime();
    }

    private void RestoreNormalTime()
    {
        Time.timeScale = 1f;
        if (defaultFixedDeltaTime > 0f)
            Time.fixedDeltaTime = defaultFixedDeltaTime;
    }

    private void OnDisable()
    {
        if (isHitstopActive)
            EndHitstop();
    }

    private void OnDestroy()
    {
        if (isHitstopActive)
            EndHitstop();
    }
}
