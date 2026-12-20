using System;
using UnityEngine;

public class EnemyHealth : MonoBehaviour, IDamageable
{
    [Header("Datos (ScriptableObject Opcional)")]
    [SerializeField] private EnemyStatsSO statsProfile;

    [Header("Salud")]
    [SerializeField] private float maxHealth = 100f;

    [Header("Feedback Visual")]
    [SerializeField] private Color hitFlashColor = new Color(1f, 0.25f, 0.2f);
    [SerializeField] private Color counterHitFlashColor = new Color(1f, 0.85f, 0.15f);
    [SerializeField] private float flashDuration = 0.12f;
    [SerializeField] private float counterFlashDuration = 0.22f;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public bool IsDead { get; private set; }

    public event Action<float, float> OnHealthChanged;
    public event Action<DamageInfo> OnDamaged;
    public event Action OnDied;
    public static event Action<EnemyHealth> OnAnyEnemyDied;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private Renderer[] renderers;
    private MaterialPropertyBlock propertyBlock;
    private float currentHealth;
    private float flashTimer;

    private void Awake()
    {
        if (statsProfile != null)
            maxHealth = Mathf.Max(1f, statsProfile.maxHealth);

        currentHealth = maxHealth;
        renderers = GetComponentsInChildren<Renderer>();
        propertyBlock = new MaterialPropertyBlock();
    }

    public void ApplyStatsProfileOverride(EnemyStatsSO profile)
    {
        if (profile == null)
            return;

        statsProfile = profile;
        maxHealth = Mathf.Max(1f, profile.maxHealth);
        if (!IsDead)
        {
            currentHealth = maxHealth;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }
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
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (IsDead)
            return;

        currentHealth = Mathf.Max(0f, currentHealth - damageInfo.amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        OnDamaged?.Invoke(damageInfo);
        TriggerHitFlash(
            damageInfo.isCounterAttack ? counterHitFlashColor : hitFlashColor,
            damageInfo.isCounterAttack ? counterFlashDuration : flashDuration
        );

        string hitLabel = damageInfo.isCounterAttack
            ? "¡CONTRAATAQUE CRITICO!"
            : $"golpe #{damageInfo.comboStep}";

        Debug.Log(
            $"[EnemyHealth] {name} recibio {hitLabel}: " +
            $"-{damageInfo.amount:0} HP | Vida restante: {currentHealth:0}/{maxHealth:0}",
            this
        );

        if (currentHealth <= 0f)
        {
            IsDead = true;
            OnDied?.Invoke();
            OnAnyEnemyDied?.Invoke(this);
            Debug.Log($"[EnemyHealth] {name} ha sido derrotado!", this);
        }
    }

    private void TriggerHitFlash(Color color, float duration)
    {
        if (renderers == null || renderers.Length == 0)
            renderers = GetComponentsInChildren<Renderer>();

        propertyBlock.SetColor(BaseColorId, color);
        propertyBlock.SetColor(ColorId, color);

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && renderers[i].gameObject.activeInHierarchy)
                renderers[i].SetPropertyBlock(propertyBlock);
        }

        flashTimer = duration;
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
