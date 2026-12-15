using UnityEngine;

/// <summary>
/// Arquitectura dirigida por datos (ScriptableObject):
/// Centraliza todas las estadisticas de un arquetipo de enemigo en un asset .asset reutilizable,
/// permitiendo balancear HP, postura, daño y velocidad sin editar escenas ni duplicar scripts.
/// </summary>
[CreateAssetMenu(fileName = "EnemyStats_New", menuName = "KatanaDungeon/Enemy Stats", order = 1)]
public class EnemyStatsSO : ScriptableObject
{
    [Header("Identidad")]
    public string displayName = "GUERRERO ESQUELETO";
    public float modelScale = 1.0f;

    [Header("Salud y Movimiento")]
    public float maxHealth = 100f;
    public float moveSpeed = 3.6f;
    public float detectionRange = 12f;
    public float loseTargetRange = 22f;
    public float attackRange = 2.15f;

    [Header("Combate y Telegrafiado")]
    public float attackDamage = 18f;
    public float telegraphDuration = 0.55f;
    public float recoverDuration = 0.85f;

    [Header("Ataque Pesado Imparable (Solo Dash)")]
    public bool canUseUnparryableAttack = false;
    [Range(0f, 1f)] public float unparryableChance = 0.35f;
    public float unparryableTelegraphDuration = 0.82f;
    public float unparryableDamageMultiplier = 1.45f;

    [Header("Postura (Estilo Sekiro)")]
    public float maxPosture = 100f;
    [Tooltip("100 = 1 Parry rompe postura; 50 = 2 Parries para romper postura de Jefe.")]
    public float postureDamagePerParry = 100f;
    public float postureDamagePerHit = 12f;
    public float postureRegenDelay = 3.5f;
    public float postureRegenRate = 10f;
}
