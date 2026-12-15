using System;
using UnityEngine;

/// <summary>
/// Objeto recolectable que cae al romper barriles/vasijas:
/// recarga +1 Frasco Curativo [E] (o restaura +20 HP si ya llevas frascos al maximo y estas herido).
/// </summary>
[RequireComponent(typeof(SphereCollider))]
public class HealFlaskPickup : MonoBehaviour
{
    [Header("Comportamiento")]
    [SerializeField] private int flaskCharges = 1;
    [SerializeField] private float fallbackHealIfFlasksFull = 20f;
    [SerializeField] private float bobHeight = 0.14f;
    [SerializeField] private float bobSpeed = 2.8f;
    [SerializeField] private float spinSpeed = 95f;

    public static event Action<Vector3> OnAnyPickupCollected;

    private Vector3 basePosition;
    private bool collected;

    private void Awake()
    {
        SphereCollider col = GetComponent<SphereCollider>();
        if (col != null)
        {
            col.isTrigger = true;
            if (col.radius < 0.85f)
                col.radius = 1.05f;
        }
    }

    private void Start()
    {
        basePosition = transform.position;
    }

    private void Update()
    {
        if (collected)
            return;

        float yOffset = Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        transform.position = basePosition + Vector3.up * yOffset;
        transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
    }

    private void OnTriggerStay(Collider other)
    {
        if (collected || other == null)
            return;

        PlayerHealing healing = other.GetComponentInParent<PlayerHealing>();
        PlayerHealth health = other.GetComponentInParent<PlayerHealth>();
        if (healing == null && health == null)
            return;

        bool used = false;
        if (healing != null && healing.AddFlask(flaskCharges))
        {
            used = true;
            Debug.Log($"[HealFlaskPickup] ¡Recogiste +{flaskCharges} Frasco Curativo! ({healing.CurrentFlasks}/{healing.MaxFlasks})", this);
        }
        else if (health != null && health.Heal(fallbackHealIfFlasksFull))
        {
            used = true;
            Debug.Log($"[HealFlaskPickup] Frascos llenos: restauraste +{fallbackHealIfFlasksFull:0} HP directamente!", this);
        }

        if (used)
        {
            collected = true;
            OnAnyPickupCollected?.Invoke(transform.position);
            Destroy(gameObject);
        }
    }
}
