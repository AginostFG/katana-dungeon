using System;
using UnityEngine;

/// <summary>
/// Proyectil de flecha gestionado por ArrowPool (Object Pooling).
/// Usa SphereCast continuo para evitar atravesar objetivos a alta velocidad y permite
/// hacer PARRY con Clic Derecho para devolver la flecha directo al arquero con daño critico.
/// </summary>
public class ArrowProjectile : MonoBehaviour
{
    [Header("Colision y Desvio (Parry)")]
    [SerializeField] private float hitRadius = 0.22f;
    [SerializeField] private float parryAssistRadius = 0.42f;
    [SerializeField] private float maxLifetime = 4.5f;
    [SerializeField] private float deflectedSpeed = 26f;
    [SerializeField] private float deflectedDamage = 48f;

    [Header("Estela Visual")]
    [SerializeField] private TrailRenderer trailRenderer;
    [SerializeField] private Color normalTrailStart = new Color(1.00f, 0.38f, 0.12f, 0.95f);
    [SerializeField] private Color normalTrailEnd = new Color(0.85f, 0.12f, 0.08f, 0.0f);
    [SerializeField] private Color deflectedTrailStart = new Color(1.00f, 0.92f, 0.35f, 1.0f);
    [SerializeField] private Color deflectedTrailEnd = new Color(1.00f, 0.65f, 0.08f, 0.0f);

    public static event Action<Vector3> OnAnyArrowDeflected;
    public static event Action<DamageInfo> OnAnyDeflectedArrowHit;

    private ArrowPool ownerPool;
    private GameObject shooter;
    private Vector3 direction;
    private float speed;
    private float damage;
    private float lifetimeTimer;
    private bool isDeflected;
    private bool isActiveProjectile;
    private PlayerParry cachedPlayerParry;
    private PlayerHealth cachedPlayerHealth;
    private PlayerMovement cachedPlayerMovement;

    private void Awake()
    {
        if (trailRenderer == null)
            trailRenderer = GetComponentInChildren<TrailRenderer>();
    }

    public void Initialize(
        ArrowPool pool,
        Vector3 spawnPosition,
        Vector3 launchDirection,
        float launchSpeed,
        float arrowDamage,
        GameObject arrowShooter)
    {
        ownerPool = pool;
        shooter = arrowShooter;
        direction = launchDirection.sqrMagnitude > 0.0001f ? launchDirection.normalized : Vector3.forward;
        speed = Mathf.Max(2f, launchSpeed);
        damage = Mathf.Max(1f, arrowDamage);
        lifetimeTimer = maxLifetime;
        isDeflected = false;
        isActiveProjectile = true;

        if (cachedPlayerParry == null)
            cachedPlayerParry = FindAnyObjectByType<PlayerParry>();
        if (cachedPlayerHealth == null)
            cachedPlayerHealth = FindAnyObjectByType<PlayerHealth>();
        if (cachedPlayerMovement == null)
            cachedPlayerMovement = FindAnyObjectByType<PlayerMovement>();

        transform.position = spawnPosition;
        transform.rotation = Quaternion.LookRotation(direction);
        gameObject.SetActive(true);

        ConfigureTrail(deflected: false);
    }

    private void OnDisable()
    {
        isActiveProjectile = false;
        if (trailRenderer != null)
            trailRenderer.Clear();
    }

    private void Update()
    {
        if (!isActiveProjectile || !GameStateManager.IsGameplayActive)
            return;

        float dt = Time.deltaTime;
        lifetimeTimer -= dt;
        if (lifetimeTimer <= 0f)
        {
            ReturnSelf();
            return;
        }

        float stepDist = speed * dt;
        Vector3 startPos = transform.position;

        // 1. Ventana generosa de Parry contra flechas cuando el jugador tiene guardia activa
        if (!isDeflected && TryCheckPlayerParryAssist(startPos, stepDist))
            return;

        // 2. Barrido continuo SphereCast para detectar jugador, enemigos, barriles o muros
        RaycastHit[] hits = Physics.SphereCastAll(startPos, hitRadius, direction, stepDist, ~0, QueryTriggerInteraction.Ignore);
        if (hits != null && hits.Length > 0)
        {
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                if (ProcessHit(hits[i]))
                    return;
            }
        }

        transform.position = startPos + direction * stepDist;
    }

    private bool TryCheckPlayerParryAssist(Vector3 startPos, float stepDist)
    {
        if (cachedPlayerParry == null || !cachedPlayerParry.IsParryWindowActive)
            return false;

        Vector3 playerChest = cachedPlayerParry.transform.position + Vector3.up * 1.15f;
        Vector3 toChest = playerChest - startPos;
        float proj = Mathf.Clamp(Vector3.Dot(toChest, direction), 0f, stepDist + 0.55f);
        Vector3 closestOnRay = startPos + direction * proj;

        float distToChest = Vector3.Distance(closestOnRay, playerChest);
        if (distToChest <= parryAssistRadius + 0.45f)
        {
            if (cachedPlayerParry.TryParryProjectile(closestOnRay, shooter, out Vector3 deflectDir))
            {
                DeflectArrow(closestOnRay, deflectDir);
                return true;
            }
        }

        return false;
    }

    private bool ProcessHit(RaycastHit hit)
    {
        Collider col = hit.collider;
        if (col == null)
            return false;

        // Evita golpear al propio arquero antes de ser desviada
        if (!isDeflected && shooter != null && col.transform.IsChildOf(shooter.transform))
            return false;

        // Flecha enemiga -> solo daña al Jugador, props destructibles o geometria solida
        if (!isDeflected)
        {
            EnemyHealth enemy = col.GetComponentInParent<EnemyHealth>();
            if (enemy != null)
                return false; // No fuego amigo entre esqueletos

            PlayerHealth player = col.GetComponentInParent<PlayerHealth>();
            if (player != null)
            {
                PlayerParry parry = player.GetComponent<PlayerParry>();
                if (parry != null && parry.TryParryProjectile(hit.point, shooter, out Vector3 deflectDir))
                {
                    DeflectArrow(hit.point, deflectDir);
                    return true;
                }

                PlayerMovement move = player.GetComponent<PlayerMovement>();
                if (move != null && move.IsInvulnerable)
                    return false; // Esquivada limpiamente con i-frames del Dash!

                DamageInfo info = new DamageInfo(damage, hit.point, direction, shooter, 1, false, false);
                player.TakeDamage(info);
                ReturnSelf();
                return true;
            }
        }
        else
        {
            // Flecha DESVIADA con Parry -> ignora al jugador y golpea criticamente a cualquier enemigo!
            PlayerHealth player = col.GetComponentInParent<PlayerHealth>();
            if (player != null)
                return false;

            EnemyHealth enemy = col.GetComponentInParent<EnemyHealth>();
            if (enemy != null && !enemy.IsDead)
            {
                DamageInfo info = new DamageInfo(
                    damage,
                    hit.point,
                    direction,
                    cachedPlayerHealth != null ? cachedPlayerHealth.gameObject : gameObject,
                    comboStep: 3,
                    isCounterAttack: true,
                    isUnparryable: false
                );
                enemy.TakeDamage(info);
                OnAnyDeflectedArrowHit?.Invoke(info);
                ReturnSelf();
                return true;
            }
        }

        // Puede romper barriles y vasijas del escenario
        DestructibleProp prop = col.GetComponentInParent<DestructibleProp>();
        if (prop != null)
        {
            prop.TakeDamage(new DamageInfo(damage, hit.point, direction, shooter, 1, isDeflected, false));
            ReturnSelf();
            return true;
        }

        // Impacto contra pilares, murallas o suelo -> devuelve la flecha al pool
        ReturnSelf();
        return true;
    }

    private void DeflectArrow(Vector3 impactPoint, Vector3 newDirection)
    {
        isDeflected = true;
        direction = newDirection.sqrMagnitude > 0.0001f ? newDirection.normalized : -direction;
        speed = deflectedSpeed;
        damage = deflectedDamage;
        lifetimeTimer = 3.2f;

        transform.position = impactPoint + direction * 0.25f;
        transform.rotation = Quaternion.LookRotation(direction);
        ConfigureTrail(deflected: true);

        OnAnyArrowDeflected?.Invoke(impactPoint);
        Debug.Log("[ArrowProjectile] ¡FLECHA DESVIADA CON PARRY! De vuelta hacia el arquero!", this);
    }

    private void ConfigureTrail(bool deflected)
    {
        if (trailRenderer == null)
            return;

        trailRenderer.Clear();
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(deflected ? deflectedTrailStart : normalTrailStart, 0f),
                new GradientColorKey(deflected ? deflectedTrailEnd : normalTrailEnd, 1f)
            },
            new[]
            {
                new GradientAlphaKey(deflected ? 1.0f : 0.90f, 0f),
                new GradientAlphaKey(0.0f, 1f)
            }
        );
        trailRenderer.colorGradient = grad;
        trailRenderer.startWidth = deflected ? 0.14f : 0.08f;
        trailRenderer.time = deflected ? 0.28f : 0.18f;
    }

    private void ReturnSelf()
    {
        isActiveProjectile = false;
        if (ownerPool != null)
            ownerPool.ReturnToPool(this);
        else
            gameObject.SetActive(false);
    }
}
