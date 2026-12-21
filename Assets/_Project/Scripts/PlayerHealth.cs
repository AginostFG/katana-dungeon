using System;
using UnityEngine;

public class PlayerHealth : MonoBehaviour, IDamageable
{
    [Header("Salud")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private bool resetOnZeroInGym = true;

    [Header("Feedback Visual")]
    [SerializeField] private Color hitFlashColor = new Color(1f, 0.2f, 0.2f);
    [SerializeField] private float flashDuration = 0.14f;

    [Header("Animacion Hit React (Capa UpperBody)")]
    [SerializeField] private string hitReactStateName = "Katana_HitReact";
    [SerializeField] private int hitReactLayerIndex = 1;
    [SerializeField] private float hitReactBlendDuration = 0.03f;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public bool IsDead => currentHealth <= 0f;

    public event Action<float, float> OnHealthChanged;
    public event Action<DamageInfo> OnDamaged;
    public event Action OnDied;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private PlayerMovement playerMovement;
    private PlayerParry playerParry;
    private PlayerCombat playerCombat;
    private Animator animator;
    private int hitReactStateHash;
    private int hitReactEmptyHash;
    private Renderer[] renderers;
    private MaterialPropertyBlock propertyBlock;
    private float currentHealth;
    private float flashTimer;

    private void Awake()
    {
        currentHealth = maxHealth;
        playerMovement = GetComponent<PlayerMovement>();
        playerParry = GetComponent<PlayerParry>();
        playerCombat = GetComponent<PlayerCombat>();
        animator = GetComponentInChildren<Animator>();
        hitReactStateHash = Animator.StringToHash(hitReactStateName);
        hitReactEmptyHash = Animator.StringToHash("Empty");
        renderers = GetComponentsInChildren<Renderer>();
        propertyBlock = new MaterialPropertyBlock();
    }

    private void Update()
    {
        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            if (flashTimer <= 0f)
            {
                ClearFlash();
            }
        }

        // Si el jugador responde al instante con Parry, Ataque o Dash, liberamos la capa HitReact
        if (animator != null && hitReactLayerIndex >= 0 && hitReactLayerIndex < animator.layerCount)
        {
            bool playerActing =
                (playerParry != null && playerParry.IsInParryStance) ||
                (playerCombat != null && playerCombat.IsAttacking) ||
                (playerMovement != null && playerMovement.IsDashing);

            if (playerActing)
            {
                AnimatorStateInfo hrInfo = animator.GetCurrentAnimatorStateInfo(hitReactLayerIndex);
                if (hrInfo.shortNameHash == hitReactStateHash && !animator.IsInTransition(hitReactLayerIndex))
                    animator.CrossFadeInFixedTime(hitReactEmptyHash, 0.04f, hitReactLayerIndex, 0f);
            }
        }
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (IsDead)
            return;

        // 1. Ventana de Parry (Paso 7): anula el daño, aturde al atacante y habilita Contraataque
        if (playerParry != null && playerParry.TryParryAttack(damageInfo))
            return;

        // 2. Respeta los i-frames del Dash de PlayerMovement
        if (playerMovement != null && playerMovement.IsInvulnerable)
        {
            Debug.Log("[PlayerHealth] Ataque esquivado con i-frames del Dash!", this);
            return;
        }

        currentHealth = Mathf.Max(0f, currentHealth - damageInfo.amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        OnDamaged?.Invoke(damageInfo);
        TriggerHitFlash();
        PlayHitReactAnimation();

        Debug.Log(
            $"[PlayerHealth] Daño recibido de {damageInfo.attacker?.name ?? "Enemigo"}: " +
            $"-{damageInfo.amount:0} HP | Vida jugador: {currentHealth:0}/{maxHealth:0}",
            this
        );

        if (currentHealth <= 0f)
        {
            OnDied?.Invoke();

            if (resetOnZeroInGym)
            {
                Debug.Log("[PlayerHealth] Vida del jugador en 0. Reiniciando vida para pruebas en Gym_Combate.", this);
                currentHealth = maxHealth;
                OnHealthChanged?.Invoke(currentHealth, maxHealth);
            }
        }
    }

    /// <summary>
    /// Restaura salud al jugador (usado por PlayerHealing / Frascos). Devuelve true si curo al menos 1 punto.
    /// </summary>
    public bool Heal(float amount)
    {
        if (IsDead || amount <= 0f || currentHealth >= maxHealth - 0.01f)
            return false;

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        return true;
    }

    private void TriggerHitFlash()
    {
        if (renderers == null || renderers.Length == 0)
            renderers = GetComponentsInChildren<Renderer>();

        propertyBlock.SetColor(BaseColorId, hitFlashColor);
        propertyBlock.SetColor(ColorId, hitFlashColor);

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && renderers[i].gameObject.activeInHierarchy)
                renderers[i].SetPropertyBlock(propertyBlock);
        }

        flashTimer = flashDuration;
    }

    private void PlayHitReactAnimation()
    {
        if (animator == null || string.IsNullOrEmpty(hitReactStateName))
            return;

        if (hitReactLayerIndex >= 0 && hitReactLayerIndex < animator.layerCount && animator.HasState(hitReactLayerIndex, hitReactStateHash))
        {
            animator.CrossFadeInFixedTime(hitReactStateHash, hitReactBlendDuration, hitReactLayerIndex, 0f);
        }
    }

    private void ClearFlash()
    {
        if (renderers == null)
            return;

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
                renderers[i].SetPropertyBlock(null);
        }
    }
}
