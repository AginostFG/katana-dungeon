using UnityEngine;

/// <summary>
/// Gestiona particulas de combate (chispas de Parry, cortes, impacto critico y daño al jugador)
/// y la estela (TrailRenderer) de la katana, usando tiempo sin escala para brillar durante el Hitstop.
/// </summary>
public class CombatVFXController : MonoBehaviour
{
    [Header("Sistemas de Particulas (Chispas)")]
    [SerializeField] private ParticleSystem parrySparkVfx;
    [SerializeField] private ParticleSystem hitSparkVfx;
    [SerializeField] private ParticleSystem playerHurtVfx;
    [SerializeField] private ParticleSystem healVfx;
    [SerializeField] private ParticleSystem healGroundWaveVfx;

    [Header("Cantidades por Emision")]
    [SerializeField] private int normalHitParticles = 16;
    [SerializeField] private int heavyHitParticles = 28;
    [SerializeField] private int parryParticles = 38;
    [SerializeField] private int riposteParticles = 44;
    [SerializeField] private int playerHurtParticles = 18;
    [SerializeField] private int healParticles = 26;

    [Header("Estela de la Katana (TrailRenderer)")]
    [SerializeField] private TrailRenderer katanaTrail;
    [SerializeField] private Color normalTrailStart = new Color(1.0f, 0.92f, 0.88f, 0.90f);
    [SerializeField] private Color normalTrailEnd = new Color(0.85f, 0.14f, 0.18f, 0.0f);
    [SerializeField] private Color riposteTrailStart = new Color(1.0f, 0.96f, 0.55f, 1.0f);
    [SerializeField] private Color riposteTrailEnd = new Color(1.0f, 0.62f, 0.08f, 0.0f);

    private void Awake()
    {
        ConfigureUnscaledSimulation(parrySparkVfx);
        ConfigureUnscaledSimulation(hitSparkVfx);
        ConfigureUnscaledSimulation(playerHurtVfx);
        ConfigureUnscaledSimulation(healVfx);
        ConfigureUnscaledSimulation(healGroundWaveVfx);

        if (katanaTrail != null)
        {
            katanaTrail.emitting = false;
            ApplyTrailGradient(normalTrailStart, normalTrailEnd);
        }
    }

    public void PlayParrySparks(Vector3 position, Vector3 normal)
    {
        EmitBurst(parrySparkVfx, position, normal, parryParticles);
    }

    public void PlayHitSparks(Vector3 position, Vector3 hitDirection, bool isHeavy, bool isCounterAttack)
    {
        if (isCounterAttack)
        {
            // Contraataque: mezcla chispas doradas de parry + estallido de corte para maximo impacto visual
            EmitBurst(parrySparkVfx, position, -hitDirection, riposteParticles);
            EmitBurst(hitSparkVfx, position, hitDirection, heavyHitParticles);
            return;
        }

        int count = isHeavy ? heavyHitParticles : normalHitParticles;
        EmitBurst(hitSparkVfx, position, hitDirection, count);
    }

    public void PlayPlayerHurtSparks(Vector3 position, Vector3 hitDirection)
    {
        EmitBurst(playerHurtVfx, position, -hitDirection, playerHurtParticles);
    }

    public void PlayHealBurst(Vector3 position)
    {
        EmitBurst(healVfx, position, Vector3.up, healParticles);
        EmitBurst(healGroundWaveVfx, position, Vector3.up, 34);
    }

    public void SetKatanaTrailActive(bool active, bool isCounterAttack)
    {
        if (katanaTrail == null)
            return;

        if (active)
        {
            if (isCounterAttack)
                ApplyTrailGradient(riposteTrailStart, riposteTrailEnd);
            else
                ApplyTrailGradient(normalTrailStart, normalTrailEnd);
        }

        katanaTrail.emitting = active;
    }

    private void EmitBurst(ParticleSystem ps, Vector3 position, Vector3 direction, int count)
    {
        if (ps == null || count <= 0)
            return;

        Transform t = ps.transform;
        t.position = position;
        if (direction.sqrMagnitude > 0.001f)
            t.rotation = Quaternion.LookRotation(direction.normalized);

        ps.Emit(count);
    }

    private void ApplyTrailGradient(Color startColor, Color endColor)
    {
        if (katanaTrail == null)
            return;

        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(startColor, 0.0f),
                new GradientColorKey(endColor, 1.0f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(startColor.a, 0.0f),
                new GradientAlphaKey(0.55f, 0.45f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        katanaTrail.colorGradient = g;
    }

    private static void ConfigureUnscaledSimulation(ParticleSystem ps)
    {
        if (ps == null)
            return;

        ParticleSystem.MainModule main = ps.main;
        main.useUnscaledTime = true;
        main.playOnAwake = false;
    }
}
