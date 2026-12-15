using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Controla efectos dinamicos de Post-Processing URP sobre Global Volume en tiempo real:
/// - Vignette carmesi pulsante cuando el jugador tiene poca vida (< 40%) o recibe daño.
/// - Destello breve de Bloom + Chromatic Aberration al clavar un Parry perfecto.
/// </summary>
public class DungeonPostProcessController : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Volume globalVolume;

    [Header("Vignette Base y Salud Baja")]
    [SerializeField] private Color baseVignetteColor = new Color(0.03f, 0.04f, 0.07f, 1f);
    [SerializeField] private float baseVignetteIntensity = 0.28f;
    [SerializeField] private Color dangerVignetteColor = new Color(0.55f, 0.04f, 0.06f, 1f);
    [SerializeField] private float lowHealthThreshold = 0.40f;
    [SerializeField] private float lowHealthExtraVignette = 0.18f;
    [SerializeField] private float hitVignetteKick = 0.22f;

    [Header("Destello de Parry")]
    [SerializeField] private float parryBloomKick = 0.42f;
    [SerializeField] private float parryChromaticKick = 0.34f;
    [SerializeField] private float kickDecaySpeed = 2.6f;

    private PlayerHealth playerHealth;
    private PlayerParry playerParry;

    private Bloom bloom;
    private Vignette vignette;
    private ChromaticAberration chromaticAberration;

    private float baseBloomIntensity = 0.55f;
    private float currentHealthRatio = 1f;
    private float hitKickValue;
    private float parryBloomValue;
    private float parryChromaticValue;

    private void Awake()
    {
        if (globalVolume == null)
        {
            globalVolume = GetComponent<Volume>();
            if (globalVolume == null)
                globalVolume = FindAnyObjectByType<Volume>();
        }

        playerHealth = FindAnyObjectByType<PlayerHealth>();
        playerParry = FindAnyObjectByType<PlayerParry>();

        if (globalVolume != null && globalVolume.profile != null)
        {
            globalVolume.profile.TryGet(out bloom);
            globalVolume.profile.TryGet(out vignette);
            globalVolume.profile.TryGet(out chromaticAberration);

            if (bloom != null)
                baseBloomIntensity = bloom.intensity.value;

            if (vignette != null)
                baseVignetteIntensity = vignette.intensity.value;
        }
    }

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged += HandleHealthChanged;
            playerHealth.OnDamaged += HandlePlayerDamaged;
            currentHealthRatio = playerHealth.MaxHealth > 0.01f
                ? Mathf.Clamp01(playerHealth.CurrentHealth / playerHealth.MaxHealth)
                : 1f;
        }

        if (playerParry != null)
            playerParry.OnParrySuccess += HandleParrySuccess;
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged -= HandleHealthChanged;
            playerHealth.OnDamaged -= HandlePlayerDamaged;
        }

        if (playerParry != null)
            playerParry.OnParrySuccess -= HandleParrySuccess;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (hitKickValue > 0f)
            hitKickValue = Mathf.MoveTowards(hitKickValue, 0f, kickDecaySpeed * dt);

        if (parryBloomValue > 0f)
            parryBloomValue = Mathf.MoveTowards(parryBloomValue, 0f, kickDecaySpeed * 1.4f * dt);

        if (parryChromaticValue > 0f)
            parryChromaticValue = Mathf.MoveTowards(parryChromaticValue, 0f, kickDecaySpeed * 1.5f * dt);

        if (vignette != null)
        {
            float dangerFactor = currentHealthRatio < lowHealthThreshold
                ? 1f - (currentHealthRatio / Mathf.Max(0.01f, lowHealthThreshold))
                : 0f;

            float pulse = dangerFactor > 0.01f
                ? (0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 5.2f)) * dangerFactor
                : 0f;

            float colorBlend = Mathf.Clamp01(dangerFactor * 0.85f + hitKickValue * 3.5f);
            vignette.color.Override(Color.Lerp(baseVignetteColor, dangerVignetteColor, colorBlend));
            vignette.intensity.Override(Mathf.Clamp01(baseVignetteIntensity + pulse * lowHealthExtraVignette + hitKickValue));
        }

        if (bloom != null)
        {
            bloom.intensity.Override(baseBloomIntensity + parryBloomValue);
        }

        if (chromaticAberration != null)
        {
            chromaticAberration.intensity.Override(parryChromaticValue);
        }
    }

    private void HandleHealthChanged(float current, float max)
    {
        currentHealthRatio = max > 0.01f ? Mathf.Clamp01(current / max) : 0f;
    }

    private void HandlePlayerDamaged(DamageInfo _)
    {
        hitKickValue = hitVignetteKick;
    }

    private void HandleParrySuccess(DamageInfo _)
    {
        parryBloomValue = parryBloomKick;
        parryChromaticValue = parryChromaticKick;
    }
}
