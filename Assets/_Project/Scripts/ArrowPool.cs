using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Patron Object Pooling para flechas:
/// Pre-instancia proyectiles al cargar la escena y los recicla en lugar de llamar
/// Instantiate/Destroy en cada disparo, evitando picos del Garbage Collector (0 GC allocs en combate).
/// </summary>
public class ArrowPool : MonoBehaviour
{
    [Header("Configuracion del Pool")]
    [SerializeField] private ArrowProjectile arrowPrefab;
    [SerializeField] private int initialPoolSize = 14;

    public static ArrowPool Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private readonly Queue<ArrowProjectile> availableArrows = new Queue<ArrowProjectile>();

    private void Awake()
    {
        Instance = this;
        WarmupPool();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void WarmupPool()
    {
        if (arrowPrefab == null)
            return;

        int count = Mathf.Max(4, initialPoolSize);
        for (int i = 0; i < count; i++)
        {
            ArrowProjectile arrow = CreatePooledInstance();
            arrow.gameObject.SetActive(false);
            availableArrows.Enqueue(arrow);
        }
    }

    public ArrowProjectile SpawnArrow(Vector3 position, Vector3 direction, float speed, float damage, GameObject shooter)
    {
        if (arrowPrefab == null)
        {
            Debug.LogWarning("[ArrowPool] Falta asignar arrowPrefab en el Inspector.", this);
            return null;
        }

        ArrowProjectile arrow = null;
        while (availableArrows.Count > 0 && arrow == null)
        {
            arrow = availableArrows.Dequeue();
        }

        if (arrow == null)
            arrow = CreatePooledInstance();

        arrow.Initialize(this, position, direction, speed, damage, shooter);
        return arrow;
    }

    public void ReturnToPool(ArrowProjectile arrow)
    {
        if (arrow == null)
            return;

        arrow.gameObject.SetActive(false);
        availableArrows.Enqueue(arrow);
    }

    private ArrowProjectile CreatePooledInstance()
    {
        ArrowProjectile instance = Instantiate(arrowPrefab, transform);
        instance.name = $"PooledArrow_{transform.childCount:00}";
        return instance;
    }
}
