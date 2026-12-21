using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Coordinador central de Game Feel (Patron Observer):
/// Escucha los eventos de combate de Player y Enemigos y orquesta Hitstop, chispas, estela,
/// sacudida de camara (Cinemachine 3 Impulse) y audio sin acoplar la logica de combate.
/// </summary>
public class CombatFeedbackManager : MonoBehaviour
{
    [Header("Modulos de Game Feel")]
    [SerializeField] private HitstopController hitstopController;
    [SerializeField] private CombatVFXController vfxController;
    [SerializeField] private CombatAudioController audioController;
    [SerializeField] private CinemachineImpulseSource impulseSource;

    [Header("Tiempos de Hitstop (Segundos Reales)")]
    [SerializeField] private float normalHitstop = 0.042f;
    [SerializeField] private float heavyHitstop = 0.068f;
    [SerializeField] private float parryHitstop = 0.088f;
    [SerializeField] private float riposteHitstop = 0.105f;
    [SerializeField] private float playerHurtHitstop = 0.055f;
    [SerializeField] private float enemyDeathHitstop = 0.090f;

    [Header("Fuerza de Sacudida de Camara (Cinemachine Impulse)")]
    [SerializeField] private float normalHitShake = 0.14f;
    [SerializeField] private float heavyHitShake = 0.28f;
    [SerializeField] private float parryShake = 0.36f;
    [SerializeField] private float riposteShake = 0.48f;
    [SerializeField] private float playerHurtShake = 0.40f;
    [SerializeField] private float enemyDeathShake = 0.30f;

    private PlayerCombat playerCombat;
    private PlayerParry playerParry;
    private PlayerMovement playerMovement;
    private PlayerHealth playerHealth;
    private PlayerHealing playerHealing;
    private WeaponHitbox playerPrimaryHitbox;
    private WeaponHitbox playerKickHitbox;

    private void Awake()
    {
        if (hitstopController == null) hitstopController = GetComponent<HitstopController>();
        if (vfxController == null) vfxController = GetComponent<CombatVFXController>();
        if (audioController == null) audioController = GetComponent<CombatAudioController>();
        if (impulseSource == null) impulseSource = GetComponent<CinemachineImpulseSource>();

        // Permite que la sacudida de camara siga sintiendose viva incluso durante el Hitstop!
        CinemachineImpulseManager.Instance.IgnoreTimeScale = true;
    }

    private void OnEnable()
    {
        BindCombatActors();
    }

    private void OnDisable()
    {
        UnbindCombatActors();
    }

    private void BindCombatActors()
    {
        playerCombat = FindAnyObjectByType<PlayerCombat>();
        playerParry = FindAnyObjectByType<PlayerParry>();
        playerMovement = FindAnyObjectByType<PlayerMovement>();
        playerHealth = FindAnyObjectByType<PlayerHealth>();
        playerHealing = FindAnyObjectByType<PlayerHealing>();

        if (playerCombat != null)
        {
            playerCombat.OnAttackStarted += HandlePlayerAttackStarted;

            playerPrimaryHitbox = playerCombat.PrimaryWeaponHitbox;
            if (playerPrimaryHitbox != null)
            {
                playerPrimaryHitbox.OnHitConnected += HandlePlayerWeaponHit;
                playerPrimaryHitbox.OnHitboxActiveChanged += HandlePrimaryHitboxActiveChanged;
            }

            playerKickHitbox = playerCombat.KickWeaponHitbox;
            if (playerKickHitbox != null && playerKickHitbox != playerPrimaryHitbox)
            {
                playerKickHitbox.OnHitConnected += HandlePlayerWeaponHit;
            }
        }

        if (playerParry != null)
        {
            playerParry.OnParryStarted += HandleParryStarted;
            playerParry.OnParrySuccess += HandleParrySuccess;
        }

        if (playerMovement != null)
        {
            playerMovement.OnDashStarted += HandleDashStarted;
        }

        if (playerHealth != null)
        {
            playerHealth.OnDamaged += HandlePlayerDamaged;
        }

        if (playerHealing != null)
        {
            playerHealing.OnHealed += HandlePlayerHealed;
        }

        EnemyHealth.OnAnyEnemyDied += HandleAnyEnemyDied;
        EnemyAI.OnAnyUnparryableTelegraphStarted += HandleUnparryableWarning;
        EnemyAI.OnAnyPostureBroken += HandleEnemyPostureBroken;
        SkeletonArcherAI.OnAnyArrowShot += HandleArrowShot;
        ArrowProjectile.OnAnyArrowDeflected += HandleArrowDeflected;
        ArrowProjectile.OnAnyDeflectedArrowHit += HandlePlayerWeaponHit;
        DungeonGateController.OnAnyGateMoved += HandleGateMoved;
        WaveManager.OnAnyWaveStarted += HandleWaveStarted;
        DestructibleProp.OnAnyPropDestroyed += HandlePropDestroyed;
        HealFlaskPickup.OnAnyPickupCollected += HandleFlaskPickupCollected;
    }

    private void UnbindCombatActors()
    {
        if (playerCombat != null)
            playerCombat.OnAttackStarted -= HandlePlayerAttackStarted;

        if (playerPrimaryHitbox != null)
        {
            playerPrimaryHitbox.OnHitConnected -= HandlePlayerWeaponHit;
            playerPrimaryHitbox.OnHitboxActiveChanged -= HandlePrimaryHitboxActiveChanged;
        }

        if (playerKickHitbox != null && playerKickHitbox != playerPrimaryHitbox)
            playerKickHitbox.OnHitConnected -= HandlePlayerWeaponHit;

        if (playerParry != null)
        {
            playerParry.OnParryStarted -= HandleParryStarted;
            playerParry.OnParrySuccess -= HandleParrySuccess;
        }

        if (playerMovement != null)
            playerMovement.OnDashStarted -= HandleDashStarted;

        if (playerHealth != null)
            playerHealth.OnDamaged -= HandlePlayerDamaged;

        if (playerHealing != null)
            playerHealing.OnHealed -= HandlePlayerHealed;

        EnemyHealth.OnAnyEnemyDied -= HandleAnyEnemyDied;
        EnemyAI.OnAnyUnparryableTelegraphStarted -= HandleUnparryableWarning;
        EnemyAI.OnAnyPostureBroken -= HandleEnemyPostureBroken;
        SkeletonArcherAI.OnAnyArrowShot -= HandleArrowShot;
        ArrowProjectile.OnAnyArrowDeflected -= HandleArrowDeflected;
        ArrowProjectile.OnAnyDeflectedArrowHit -= HandlePlayerWeaponHit;
        DungeonGateController.OnAnyGateMoved -= HandleGateMoved;
        WaveManager.OnAnyWaveStarted -= HandleWaveStarted;
        DestructibleProp.OnAnyPropDestroyed -= HandlePropDestroyed;
        HealFlaskPickup.OnAnyPickupCollected -= HandleFlaskPickupCollected;
    }

    private void HandlePlayerAttackStarted(int comboStep, bool isCounterAttack)
    {
        if (audioController != null)
            audioController.PlayAttackSwing(comboStep, isCounterAttack);
    }

    private void HandlePrimaryHitboxActiveChanged(bool active)
    {
        if (vfxController != null)
        {
            bool isCounter = playerPrimaryHitbox != null && playerPrimaryHitbox.CurrentIsCounterAttack;
            vfxController.SetKatanaTrailActive(active, isCounter);
        }
    }

    private void HandlePlayerWeaponHit(DamageInfo info)
    {
        bool isCounter = info.isCounterAttack;
        bool isHeavy = isCounter || info.comboStep >= 3;

        if (hitstopController != null)
        {
            float freeze = isCounter ? riposteHitstop : (isHeavy ? heavyHitstop : normalHitstop);
            hitstopController.TriggerHitstop(freeze);
        }

        if (vfxController != null)
            vfxController.PlayHitSparks(info.hitPoint, info.hitDirection, isHeavy, isCounter);

        if (audioController != null)
            audioController.PlayHitImpact(isHeavy, isCounter);

        float shake = isCounter ? riposteShake : (isHeavy ? heavyHitShake : normalHitShake);
        TriggerDirectionalShake(info.hitPoint, info.hitDirection, shake);
    }

    private void HandleParryStarted()
    {
        if (audioController != null)
            audioController.PlayParryStance();
    }

    private void HandleParrySuccess(DamageInfo info)
    {
        Vector3 sparkPos = info.hitPoint;
        if (playerParry != null && sparkPos == Vector3.zero)
            sparkPos = playerParry.transform.position + Vector3.up * 1.25f + playerParry.transform.forward * 0.5f;

        if (hitstopController != null)
            hitstopController.TriggerHitstop(parryHitstop);

        if (vfxController != null)
            vfxController.PlayParrySparks(sparkPos, -info.hitDirection);

        if (audioController != null)
            audioController.PlayParrySuccess();

        // Sacudida seca de choque metalico
        TriggerDirectionalShake(sparkPos, -info.hitDirection + Vector3.up * 0.4f, parryShake);
    }

    private void HandleDashStarted()
    {
        if (audioController != null)
            audioController.PlayDash();
    }

    private void HandlePlayerDamaged(DamageInfo info)
    {
        if (hitstopController != null)
            hitstopController.TriggerHitstop(playerHurtHitstop);

        if (vfxController != null)
            vfxController.PlayPlayerHurtSparks(info.hitPoint, info.hitDirection);

        if (audioController != null)
            audioController.PlayPlayerHurt();

        TriggerDirectionalShake(info.hitPoint, info.hitDirection + Vector3.down * 0.35f, playerHurtShake);
    }

    private void HandleAnyEnemyDied(EnemyHealth _)
    {
        if (hitstopController != null)
            hitstopController.TriggerHitstop(enemyDeathHitstop);

        if (audioController != null)
            audioController.PlayEnemyDeath();

        TriggerDirectionalShake(transform.position, Vector3.down, enemyDeathShake);
    }

    private void HandleArrowShot(Vector3 pos)
    {
        if (audioController != null)
            audioController.PlayBowShoot();
    }

    private void HandleArrowDeflected(Vector3 impactPos)
    {
        // Las chispas, hitstop y clang base ya los dispara HandleParrySuccess; aqui añadimos el zumbido metalico de desvio!
        if (audioController != null)
            audioController.PlayArrowDeflect();
    }

    private void HandleGateMoved(bool opening)
    {
        if (audioController != null)
            audioController.PlayGateChains();

        TriggerDirectionalShake(transform.position, Vector3.down, opening ? 0.22f : 0.14f);
    }

    private void HandleWaveStarted(int waveNumber, string _)
    {
        if (waveNumber > 1 && audioController != null)
            audioController.PlayWaveHorn();
    }

    private void HandlePlayerHealed(Vector3 pos)
    {
        if (vfxController != null)
            vfxController.PlayHealBurst(pos);

        if (audioController != null)
            audioController.PlayHealFlask();

        // Micro-sacudida seca al estrellar el frasco contra las losas de piedra
        TriggerDirectionalShake(pos, Vector3.down, 0.20f);
    }

    private void HandleUnparryableWarning()
    {
        if (audioController != null)
            audioController.PlayUnparryableWarning();
    }

    private void HandleEnemyPostureBroken(float _)
    {
        if (audioController != null)
            audioController.PlayPostureBreak();

        TriggerDirectionalShake(transform.position, Vector3.down, parryShake * 1.15f);
    }

    private void HandlePropDestroyed(Vector3 position, DestructibleMaterialType type)
    {
        if (audioController != null)
            audioController.PlayPropBreak(type);

        if (vfxController != null)
            vfxController.PlayHitSparks(position, Vector3.up, isHeavy: false, isCounterAttack: false);

        TriggerDirectionalShake(position, Vector3.down, normalHitShake * 0.65f);
    }

    private void HandleFlaskPickupCollected(Vector3 position)
    {
        if (audioController != null)
            audioController.PlayFlaskPickup();

        if (vfxController != null)
            vfxController.PlayHealBurst(position);
    }

    private void TriggerDirectionalShake(Vector3 position, Vector3 direction, float force)
    {
        if (impulseSource == null || force <= 0f)
            return;

        Vector3 dir = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.down;
        // Mezcla direccion del golpe con una pequeña componente aleatoria para evitar sacudidas identicas
        Vector3 jitter = new Vector3(
            Random.Range(-0.25f, 0.25f),
            Random.Range(-0.25f, 0.15f),
            Random.Range(-0.15f, 0.15f)
        );
        Vector3 velocity = (dir + jitter).normalized * force;
        impulseSource.GenerateImpulseAtPositionWithVelocity(position, velocity);
    }
}
