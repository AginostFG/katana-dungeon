/// <summary>
/// Contrato comun de telemetria para el HUD de combate y el Lock-On (Principio de Inversion de Dependencias - SOLID).
/// Permite que tanto enemigos cuerpo a cuerpo (EnemyAI) como a distancia (SkeletonArcherAI)
/// muestren su nombre, telegrafiado y estado en la UI sin acoplarse a una clase concreta.
/// </summary>
public interface ICombatEnemyHUD
{
    string DisplayName { get; }
    bool IsTelegraphing { get; }
    bool IsCurrentAttackUnparryable { get; }
    bool IsParryStaggered { get; }
    float TelegraphNormalized { get; }
    float PostureNormalized { get; }
    float ParryStaggerNormalized { get; }
    bool UsesMultiParryPosture { get; }
    string TelegraphWarningText { get; }
    string IdleGuardLabelText { get; }
}
