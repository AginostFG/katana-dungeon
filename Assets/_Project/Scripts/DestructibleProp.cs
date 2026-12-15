using System;
using UnityEngine;

public enum DestructibleMaterialType
{
    Wood,
    Ceramic
}

/// <summary>
/// Prop destructible de mazmorra (barril, vasija) que reutiliza la interfaz IDamageable:
/// al recibir un corte de katana estalla en fragmentos fisicos temporales y puede soltar un Frasco Curativo.
/// </summary>
public class DestructibleProp : MonoBehaviour, IDamageable
{
    [Header("Propiedades")]
    [SerializeField] private DestructibleMaterialType materialType = DestructibleMaterialType.Wood;
    [SerializeField] private float maxHealth = 15f;

    [Header("Fragmentos al Romperse")]
    [SerializeField] private int debrisPieceCount = 7;
    [SerializeField] private float debrisExplosionForce = 4.2f;
    [SerializeField] private float debrisLifetime = 2.4f;
    [SerializeField] private Material debrisMaterialPrimary;
    [SerializeField] private Material debrisMaterialSecondary;

    [Header("Recompensa Opcional")]
    [SerializeField] private bool dropHealPickup = false;
    [SerializeField] private GameObject healPickupPrefab;

    public static event Action<Vector3, DestructibleMaterialType> OnAnyPropDestroyed;

    private float currentHealth;
    private bool isBroken;

    private void Awake()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (isBroken)
            return;

        // Ignorar golpes accidentales de enemigos si prefieres que solo el jugador los rompa
        if (damageInfo.attacker != null && damageInfo.attacker.GetComponentInParent<EnemyAI>() != null)
            return;

        currentHealth -= damageInfo.amount;
        if (currentHealth <= 0f)
        {
            Break(damageInfo);
        }
    }

    private void Break(DamageInfo damageInfo)
    {
        isBroken = true;

        Vector3 center = transform.position + Vector3.up * 0.45f;
        Vector3 impulseDir = damageInfo.hitDirection.sqrMagnitude > 0.01f
            ? damageInfo.hitDirection.normalized
            : Vector3.forward;

        SpawnDebris(center, impulseDir);

        if (dropHealPickup && healPickupPrefab != null)
        {
            GameObject drop = Instantiate(healPickupPrefab, transform.position + Vector3.up * 0.48f, Quaternion.identity);
            drop.name = "Pickup_HealFlask";
        }

        OnAnyPropDestroyed?.Invoke(center, materialType);
        Destroy(gameObject);
    }

    private void SpawnDebris(Vector3 center, Vector3 hitDir)
    {
        Collider playerCol = null;
        PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
        if (pm != null)
            playerCol = pm.GetComponent<Collider>();

        for (int i = 0; i < debrisPieceCount; i++)
        {
            GameObject chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chunk.name = "PropDebris";
            chunk.transform.position = center + UnityEngine.Random.insideUnitSphere * 0.28f;
            chunk.transform.rotation = UnityEngine.Random.rotation;

            Vector3 scale = materialType == DestructibleMaterialType.Wood
                ? new Vector3(UnityEngine.Random.Range(0.08f, 0.14f), UnityEngine.Random.Range(0.24f, 0.42f), UnityEngine.Random.Range(0.05f, 0.09f))
                : new Vector3(UnityEngine.Random.Range(0.10f, 0.22f), UnityEngine.Random.Range(0.08f, 0.18f), UnityEngine.Random.Range(0.05f, 0.09f));
            chunk.transform.localScale = scale;

            Renderer rend = chunk.GetComponent<Renderer>();
            if (rend != null)
            {
                Material chosen = (i % 2 == 0 || debrisMaterialSecondary == null) ? debrisMaterialPrimary : debrisMaterialSecondary;
                if (chosen != null)
                    rend.sharedMaterial = chosen;
            }

            Collider chunkCol = chunk.GetComponent<Collider>();
            if (chunkCol != null && playerCol != null)
            {
                // El jugador nunca tropieza con astillas o trozos de barro en el suelo
                Physics.IgnoreCollision(chunkCol, playerCol, true);
            }

            Rigidbody rb = chunk.AddComponent<Rigidbody>();
            rb.mass = 0.25f;
            Vector3 velocity = (hitDir * 0.75f + UnityEngine.Random.insideUnitSphere * 0.75f + Vector3.up * 0.85f).normalized;
            rb.AddForce(velocity * UnityEngine.Random.Range(debrisExplosionForce * 0.7f, debrisExplosionForce * 1.25f), ForceMode.Impulse);
            rb.AddTorque(UnityEngine.Random.insideUnitSphere * 8f, ForceMode.Impulse);

            DebrisAutoShrink shrink = chunk.AddComponent<DebrisAutoShrink>();
            shrink.Initialize(debrisLifetime);
        }
    }
}

/// <summary>
/// Encoge suavemente los fragmentos de un prop destruido antes de eliminarlos.
/// </summary>
public class DebrisAutoShrink : MonoBehaviour
{
    private float lifetime = 2.4f;
    private float elapsed;
    private Vector3 initialScale;

    public void Initialize(float totalLifetime)
    {
        lifetime = Mathf.Max(0.5f, totalLifetime);
        initialScale = transform.localScale;
    }

    private void Start()
    {
        if (initialScale == Vector3.zero)
            initialScale = transform.localScale;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float shrinkStart = lifetime * 0.65f;
        if (elapsed >= shrinkStart)
        {
            float t = Mathf.Clamp01((elapsed - shrinkStart) / Mathf.Max(0.05f, lifetime - shrinkStart));
            transform.localScale = Vector3.Lerp(initialScale, Vector3.zero, t);
        }

        if (elapsed >= lifetime)
            Destroy(gameObject);
    }
}
