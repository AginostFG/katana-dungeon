using UnityEngine;

/// <summary>
/// Puente ligero que vive en el mismo GameObject que el Animator (Kachujin G Rosales)
/// y reenvia los Animation Events hacia PlayerCombat en el objeto raiz Player.
/// </summary>
public class PlayerAnimationEvents : MonoBehaviour
{
    private PlayerCombat playerCombat;

    private void Awake()
    {
        playerCombat = GetComponentInParent<PlayerCombat>();

        if (playerCombat == null)
        {
            Debug.LogWarning("[PlayerAnimationEvents] No se encontro PlayerCombat en ningun objeto padre.", this);
        }
    }

    public void AE_EnableHitbox()
    {
        playerCombat?.OnEnableHitboxEvent();
    }

    public void AE_DisableHitbox()
    {
        playerCombat?.OnDisableHitboxEvent();
    }

    public void AE_OpenComboWindow()
    {
        playerCombat?.OnOpenComboWindowEvent();
    }

    public void AE_AttackEnd()
    {
        playerCombat?.OnAttackEndEvent();
    }
}
