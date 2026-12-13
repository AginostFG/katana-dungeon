using UnityEngine;

/// <summary>
/// Puente ligero en el GameObject que tiene el Animator del enemigo (Enemy_Skeleton_Rigged)
/// para reenviar los Animation Events hacia EnemyAI en el objeto raiz.
/// </summary>
public class EnemyAnimationEvents : MonoBehaviour
{
    private EnemyAI enemyAI;

    private void Awake()
    {
        enemyAI = GetComponentInParent<EnemyAI>();

        if (enemyAI == null)
        {
            Debug.LogWarning("[EnemyAnimationEvents] No se encontro EnemyAI en ningun objeto padre.", this);
        }
    }

    public void AE_EnableHitbox()
    {
        enemyAI?.OnEnableHitboxEvent();
    }

    public void AE_DisableHitbox()
    {
        enemyAI?.OnDisableHitboxEvent();
    }

    public void AE_AttackEnd()
    {
        enemyAI?.OnAttackEndEvent();
    }
}
