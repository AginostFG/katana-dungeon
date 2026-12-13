using UnityEngine;

public class TrainingDummy : MonoBehaviour, IDamageable
{
    [Header("Estadisticas")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private bool resetHealthOnZero = true;

    [Header("Feedback Visual")]
    [SerializeField] private Renderer targetRenderer;
    [SerializeField] private Color hitFlashColor = Color.red;
    [SerializeField] private float flashDuration = 0.12f;
    [SerializeField] private float hitTiltAngle = 15f;
    [SerializeField] private float tiltRecoverySpeed = 10f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private float currentHealth;
    private float flashTimer;
    private Quaternion baseRotation;
    private MaterialPropertyBlock propertyBlock;

    private void Awake()
    {
        currentHealth = maxHealth;
        baseRotation = transform.localRotation;
        propertyBlock = new MaterialPropertyBlock();

        if (targetRenderer == null)
            targetRenderer = GetComponentInChildren<Renderer>();
    }

    private void Update()
    {
        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            if (flashTimer <= 0f && targetRenderer != null)
            {
                targetRenderer.SetPropertyBlock(null);
            }
        }

        transform.localRotation = Quaternion.Slerp(
            transform.localRotation,
            baseRotation,
            tiltRecoverySpeed * Time.deltaTime
        );
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        currentHealth = Mathf.Max(0f, currentHealth - damageInfo.amount);

        Debug.Log(
            $"[TrainingDummy] Golpe #{damageInfo.comboStep} de {damageInfo.attacker?.name ?? "Desconocido"}: " +
            $"-{damageInfo.amount:0} HP | Vida restante: {currentHealth:0}/{maxHealth:0}",
            this
        );

        TriggerHitFlash();
        TriggerHitTilt(damageInfo.hitDirection);

        if (currentHealth <= 0f && resetHealthOnZero)
        {
            Debug.Log("[TrainingDummy] Vida agotada. Reiniciando dummy para seguir practicando.", this);
            currentHealth = maxHealth;
        }
    }

    private void TriggerHitFlash()
    {
        if (targetRenderer == null)
            return;

        propertyBlock.SetColor(BaseColorId, hitFlashColor);
        propertyBlock.SetColor(ColorId, hitFlashColor);
        targetRenderer.SetPropertyBlock(propertyBlock);
        flashTimer = flashDuration;
    }

    private void TriggerHitTilt(Vector3 hitDirection)
    {
        Vector3 flatDir = hitDirection;
        flatDir.y = 0f;

        if (flatDir.sqrMagnitude < 0.0001f)
            flatDir = transform.forward;
        else
            flatDir.Normalize();

        Vector3 tiltAxis = Vector3.Cross(Vector3.up, flatDir);
        transform.localRotation = Quaternion.AngleAxis(hitTiltAngle, tiltAxis) * baseRotation;
    }
}
