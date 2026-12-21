using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
[RequireComponent(typeof(Rigidbody))]
public class WeaponHitbox : MonoBehaviour
{
    [Header("Depuracion")]
    [SerializeField] private bool drawGizmos = true;

    private Collider hitboxCollider;
    private Rigidbody hitboxBody;
    private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();
    private readonly Collider[] overlapBuffer = new Collider[16];

    public bool IsActive => isActive;
    public bool CurrentIsCounterAttack => currentIsCounterAttack;

    public event Action<DamageInfo> OnHitConnected;
    public event Action<bool> OnHitboxActiveChanged;

    private bool isActive;
    private float currentDamage;
    private int currentComboStep;
    private bool currentIsCounterAttack;
    private bool currentIsUnparryable;
    private Transform ownerTransform;

    private void Reset()
    {
        ConfigurePhysicsComponents();
    }

    private void Awake()
    {
        ConfigurePhysicsComponents();
    }

    private void FixedUpdate()
    {
        if (isActive)
            PerformOverlapCheck();
    }

    private void LateUpdate()
    {
        // Barrido sincronizado tras el Animator para eliminar tunneling en tajos rapidos
        if (isActive)
            PerformOverlapCheck();
    }

    private void ConfigurePhysicsComponents()
    {
        hitboxCollider = GetComponent<Collider>();
        if (hitboxCollider != null)
        {
            hitboxCollider.isTrigger = true;
            hitboxCollider.enabled = false;
        }

        hitboxBody = GetComponent<Rigidbody>();
        if (hitboxBody != null)
        {
            hitboxBody.isKinematic = true;
            hitboxBody.useGravity = false;
        }
    }

    public void EnableHitbox(
        float damage,
        GameObject owner,
        int comboStep,
        bool isCounterAttack = false,
        bool isUnparryable = false)
    {
        if (hitboxCollider == null)
            ConfigurePhysicsComponents();

        currentDamage = damage;
        // Guardamos el transform exacto del actor (Player o Enemy_Skeleton_X), NO transform.root,
        // porque en escenas organizadas por carpetas (ej. Enemigos_Mazmorra) transform.root apuntaria a la carpeta!
        ownerTransform = owner != null ? owner.transform : transform;
        currentComboStep = comboStep;
        currentIsCounterAttack = isCounterAttack;
        currentIsUnparryable = isUnparryable;

        hitTargets.Clear();
        isActive = true;

        if (hitboxCollider != null)
            hitboxCollider.enabled = true;

        OnHitboxActiveChanged?.Invoke(true);

        // Deteccion inmediata por si el arma ya estaba solapada al activarse la ventana
        PerformOverlapCheck();
    }

    public void DisableHitbox()
    {
        bool wasActive = isActive;
        isActive = false;
        hitTargets.Clear();

        if (hitboxCollider != null)
            hitboxCollider.enabled = false;

        if (wasActive)
            OnHitboxActiveChanged?.Invoke(false);
    }

    private void OnTriggerEnter(Collider other)
    {
        TryProcessCollider(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryProcessCollider(other);
    }

    private void PerformOverlapCheck()
    {
        if (!isActive || hitboxCollider == null)
            return;

        int hitCount = 0;
        if (hitboxCollider is BoxCollider box)
        {
            Vector3 worldCenter = transform.TransformPoint(box.center);
            Vector3 scale = transform.lossyScale;
            Vector3 halfExtents = new Vector3(
                Mathf.Abs(box.size.x * scale.x) * 0.5f,
                Mathf.Abs(box.size.y * scale.y) * 0.5f,
                Mathf.Abs(box.size.z * scale.z) * 0.5f
            );
            hitCount = Physics.OverlapBoxNonAlloc(
                worldCenter,
                halfExtents,
                overlapBuffer,
                transform.rotation,
                ~0,
                QueryTriggerInteraction.Ignore
            );
        }
        else if (hitboxCollider is SphereCollider sphere)
        {
            Vector3 worldCenter = transform.TransformPoint(sphere.center);
            Vector3 scale = transform.lossyScale;
            float maxScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            hitCount = Physics.OverlapSphereNonAlloc(
                worldCenter,
                sphere.radius * maxScale,
                overlapBuffer,
                ~0,
                QueryTriggerInteraction.Ignore
            );
        }

        for (int i = 0; i < hitCount; i++)
        {
            if (!isActive)
                break;

            Collider col = overlapBuffer[i];
            overlapBuffer[i] = null;
            if (col != null && col != hitboxCollider)
                TryProcessCollider(col);
        }
    }

    private void TryProcessCollider(Collider other)
    {
        if (!isActive || other == null)
            return;

        if (ownerTransform != null && other.transform.IsChildOf(ownerTransform))
            return;

        // Evitar fuego amigo entre enemigos sin depender de transform.root
        if (ownerTransform != null &&
            ownerTransform.GetComponentInParent<EnemyAI>() != null &&
            other.GetComponentInParent<EnemyAI>() != null)
            return;

        IDamageable damageable = other.GetComponentInParent<IDamageable>();
        if (damageable == null)
            return;

        // Evita golpear al mismo objetivo multiples veces en un mismo tajo.
        if (!hitTargets.Add(damageable))
            return;

        Vector3 bladeCenter = GetHitboxWorldCenter();
        Vector3 hitPoint = other.ClosestPoint(bladeCenter);
        Vector3 hitDirection = other.transform.position - (ownerTransform != null ? ownerTransform.position : transform.position);
        hitDirection.y = 0f;

        if (hitDirection.sqrMagnitude > 0.0001f)
            hitDirection.Normalize();
        else
            hitDirection = ownerTransform != null ? ownerTransform.forward : transform.forward;

        DamageInfo info = new DamageInfo(
            currentDamage,
            hitPoint,
            hitDirection,
            ownerTransform != null ? ownerTransform.gameObject : gameObject,
            currentComboStep,
            currentIsCounterAttack,
            currentIsUnparryable
        );

        damageable.TakeDamage(info);
        OnHitConnected?.Invoke(info);
    }

    private Vector3 GetHitboxWorldCenter()
    {
        if (hitboxCollider is BoxCollider box)
            return transform.TransformPoint(box.center);
        if (hitboxCollider is SphereCollider sphere)
            return transform.TransformPoint(sphere.center);
        return transform.position;
    }

    private void OnDrawGizmos()
    {
        if (!drawGizmos)
            return;

        Collider col = hitboxCollider != null ? hitboxCollider : GetComponent<Collider>();
        if (col == null)
            return;

        Gizmos.color = isActive ? new Color(1f, 0.15f, 0.15f, 0.45f) : new Color(1f, 0.85f, 0.2f, 0.15f);
        Gizmos.matrix = transform.localToWorldMatrix;

        if (col is BoxCollider box)
        {
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = isActive ? Color.red : Color.yellow;
            Gizmos.DrawWireCube(box.center, box.size);
        }
        else if (col is SphereCollider sphere)
        {
            Gizmos.DrawSphere(sphere.center, sphere.radius);
            Gizmos.color = isActive ? Color.red : Color.yellow;
            Gizmos.DrawWireSphere(sphere.center, sphere.radius);
        }
    }
}
