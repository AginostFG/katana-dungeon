using UnityEngine;

/// <summary>
/// Puente ligero que vive en el mismo GameObject que el Animator (Kachujin G Rosales)
/// y reenvia los Animation Events hacia PlayerCombat en el objeto raiz Player.
/// </summary>
public class PlayerAnimationEvents : MonoBehaviour
{
    private PlayerCombat playerCombat;
    private PlayerHealing playerHealing;

    private void Awake()
    {
        playerCombat = GetComponentInParent<PlayerCombat>();
        playerHealing = GetComponentInParent<PlayerHealing>();

        if (playerCombat == null)
        {
            Debug.LogWarning("[PlayerAnimationEvents] No se encontro PlayerCombat en ningun objeto padre.", this);
        }
    }

    public void AE_EnableHitbox()
    {
        if (playerCombat != null)
            playerCombat.OnEnableHitboxEvent();
    }

    public void AE_DisableHitbox()
    {
        if (playerCombat != null)
            playerCombat.OnDisableHitboxEvent();
    }

    public void AE_OpenComboWindow()
    {
        if (playerCombat != null)
            playerCombat.OnOpenComboWindowEvent();
    }

    public void AE_AttackEnd()
    {
        if (playerCombat != null)
            playerCombat.OnAttackEndEvent();
    }

    public void AE_HealImpact()
    {
        if (playerHealing != null)
            playerHealing.OnHealImpactEvent();
    }

    public void AE_HealEnd()
    {
        if (playerHealing != null)
            playerHealing.OnHealEndEvent();
    }
}
