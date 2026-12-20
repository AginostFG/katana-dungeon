using UnityEngine;

/// <summary>
/// Reproduce los efectos de sonido de combate usando un pequeño pool de AudioSources
/// para variar el pitch de forma independiente en cada golpe sin alterar un Parry que siga resonando.
/// </summary>
public class CombatAudioController : MonoBehaviour
{
    [Header("Clips de Combate")]
    [SerializeField] private AudioClip katanaWhooshClip;
    [SerializeField] private AudioClip riposteWhooshClip;
    [SerializeField] private AudioClip hitSlashClip;
    [SerializeField] private AudioClip hitHeavyClip;
    [SerializeField] private AudioClip parryClangClip;
    [SerializeField] private AudioClip parryStanceClip;
    [SerializeField] private AudioClip dashWhooshClip;
    [SerializeField] private AudioClip playerHurtClip;
    [SerializeField] private AudioClip enemyDeathClip;
    [SerializeField] private AudioClip unparryableWarnClip;
    [SerializeField] private AudioClip postureBreakClip;
    [SerializeField] private AudioClip healFlaskClip;
    [SerializeField] private AudioClip woodBreakClip;
    [SerializeField] private AudioClip ceramicBreakClip;
    [SerializeField] private AudioClip flaskPickupClip;
    [SerializeField] private AudioClip bowShootClip;
    [SerializeField] private AudioClip arrowDeflectClip;
    [SerializeField] private AudioClip gateChainsClip;
    [SerializeField] private AudioClip waveHornClip;

    [Header("Volumen y Variacion")]
    [Range(0f, 1f)] [SerializeField] private float masterVolume = 0.85f;
    [SerializeField] private float pitchRandomRange = 0.07f;
    [SerializeField] private int voicePoolSize = 5;

    private AudioSource[] voices;
    private int nextVoiceIndex;

    private void Awake()
    {
        int count = Mathf.Max(2, voicePoolSize);
        voices = new AudioSource[count];
        for (int i = 0; i < count; i++)
        {
            AudioSource src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f; // 2D nitido para combate en tercera persona cercano
            voices[i] = src;
        }
    }

    public void PlayAttackSwing(int comboStep, bool isCounterAttack)
    {
        if (isCounterAttack)
        {
            PlayClip(riposteWhooshClip != null ? riposteWhooshClip : katanaWhooshClip, 0.95f, 1.0f, 0.03f);
            return;
        }

        // Ligera progresion de tono en los 3 golpes del combo para mayor musicalidad
        float basePitch = comboStep == 1 ? 1.02f : (comboStep == 2 ? 0.96f : 0.86f);
        PlayClip(katanaWhooshClip, 0.65f, basePitch, pitchRandomRange);
    }

    public void PlayHitImpact(bool isHeavy, bool isCounterAttack)
    {
        if (isCounterAttack)
        {
            PlayClip(hitHeavyClip, 1.0f, 0.98f, 0.03f);
            PlayClip(parryClangClip, 0.45f, 1.18f, 0.03f);
            return;
        }

        if (isHeavy)
            PlayClip(hitHeavyClip, 0.92f, 0.96f, pitchRandomRange);
        else
            PlayClip(hitSlashClip, 0.82f, 1.0f, pitchRandomRange);
    }

    public void PlayParryStance()
    {
        PlayClip(parryStanceClip, 0.55f, 1.02f, 0.05f);
    }

    public void PlayParrySuccess()
    {
        PlayClip(parryClangClip, 1.0f, 1.0f, 0.04f);
    }

    public void PlayDash()
    {
        PlayClip(dashWhooshClip, 0.62f, 1.0f, 0.06f);
    }

    public void PlayPlayerHurt()
    {
        PlayClip(playerHurtClip, 0.92f, 0.96f, 0.05f);
    }

    public void PlayEnemyDeath()
    {
        PlayClip(enemyDeathClip, 0.85f, 1.0f, 0.05f);
    }

    public void PlayUnparryableWarning()
    {
        PlayClip(unparryableWarnClip, 0.95f, 1.0f, 0.03f);
    }

    public void PlayPostureBreak()
    {
        PlayClip(postureBreakClip, 1.0f, 1.0f, 0.03f);
    }

    public void PlayHealFlask()
    {
        PlayClip(healFlaskClip, 0.88f, 1.0f, 0.03f);
    }

    public void PlayPropBreak(DestructibleMaterialType type)
    {
        AudioClip clip = type == DestructibleMaterialType.Ceramic ? ceramicBreakClip : woodBreakClip;
        PlayClip(clip, 0.82f, 1.0f, 0.08f);
    }

    public void PlayFlaskPickup()
    {
        PlayClip(flaskPickupClip, 0.85f, 1.02f, 0.03f);
    }

    public void PlayBowShoot()
    {
        PlayClip(bowShootClip, 0.78f, 1.0f, 0.06f);
    }

    public void PlayArrowDeflect()
    {
        PlayClip(arrowDeflectClip, 0.96f, 1.04f, 0.03f);
    }

    public void PlayGateChains()
    {
        PlayClip(gateChainsClip, 0.85f, 1.0f, 0.02f);
    }

    public void PlayWaveHorn()
    {
        PlayClip(waveHornClip, 0.90f, 1.0f, 0.02f);
    }

    private void PlayClip(AudioClip clip, float volumeScale, float basePitch, float pitchJitter)
    {
        if (clip == null || voices == null || voices.Length == 0)
            return;

        AudioSource src = voices[nextVoiceIndex];
        nextVoiceIndex = (nextVoiceIndex + 1) % voices.Length;

        src.pitch = basePitch + Random.Range(-pitchJitter, pitchJitter);
        src.PlayOneShot(clip, Mathf.Clamp01(volumeScale * masterVolume));
    }
}
