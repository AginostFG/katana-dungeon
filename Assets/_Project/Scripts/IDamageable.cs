using UnityEngine;

public struct DamageInfo
{
    public float amount;
    public Vector3 hitPoint;
    public Vector3 hitDirection;
    public GameObject attacker;
    public int comboStep;
    public bool isCounterAttack;
    public bool isUnparryable;

    public DamageInfo(
        float amount,
        Vector3 hitPoint,
        Vector3 hitDirection,
        GameObject attacker,
        int comboStep = 1,
        bool isCounterAttack = false,
        bool isUnparryable = false)
    {
        this.amount = amount;
        this.hitPoint = hitPoint;
        this.hitDirection = hitDirection;
        this.attacker = attacker;
        this.comboStep = comboStep;
        this.isCounterAttack = isCounterAttack;
        this.isUnparryable = isUnparryable;
    }
}

public interface IDamageable
{
    void TakeDamage(DamageInfo damageInfo);
}
