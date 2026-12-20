using UnityEngine;

/// <summary>
/// Puente ligero en el GameObject que tiene el Animator del enemigo (Enemy_Skeleton_Rigged)
/// para reenviar los Animation Events hacia EnemyAI en el objeto raiz.
/// </summary>
public class EnemyAnimationEvents : MonoBehaviour
{
    private EnemyAI enemyAI;
    private SkeletonArcherAI archerAI;

    private void Awake()
    {
        enemyAI = GetComponentInParent<EnemyAI>();
        archerAI = GetComponentInParent<SkeletonArcherAI>();

        if (enemyAI == null && archerAI == null)
        {
            Debug.LogWarning("[EnemyAnimationEvents] No se encontro EnemyAI ni SkeletonArcherAI en ningun objeto padre.", this);
        }
    }

    public void AE_EnableHitbox()
    {
        if (enemyAI != null)
            enemyAI.OnEnableHitboxEvent();
    }

    public void AE_DisableHitbox()
    {
        if (enemyAI != null)
            enemyAI.OnDisableHitboxEvent();
    }

    public void AE_AttackEnd()
    {
        if (enemyAI != null)
            enemyAI.OnAttackEndEvent();
    }
}
