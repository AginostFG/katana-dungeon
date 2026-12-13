using UnityEngine;

public struct DamageInfo
{
    public float amount;
    public Vector3 hitPoint;
    public Vector3 hitDirection;
    public GameObject attacker;
    public int comboStep;

    public DamageInfo(float amount, Vector3 hitPoint, Vector3 hitDirection, GameObject attacker, int comboStep = 1)
    {
        this.amount = amount;
        this.hitPoint = hitPoint;
        this.hitDirection = hitDirection;
        this.attacker = attacker;
        this.comboStep = comboStep;
    }
}

public interface IDamageable
{
    void TakeDamage(DamageInfo damageInfo);
}
