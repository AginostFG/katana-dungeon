using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCombat : MonoBehaviour
{
    private static readonly int AttackHash = Animator.StringToHash("Attack");

    private Animator animator;
    private InputAction attackAction;

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        attackAction = new InputAction("Attack", InputActionType.Button);
        attackAction.AddBinding("<Mouse>/leftButton");
    }

    private void OnEnable()
    {
        attackAction.Enable();
    }

    private void OnDisable()
    {
        attackAction.Disable();
    }

    private void OnDestroy()
    {
        attackAction.Dispose();
    }

    private void Update()
    {
        if (animator == null)
            return;

        if (IsAttacking())
        {
            animator.ResetTrigger(AttackHash);
            return;
        }

        if (attackAction.WasPressedThisFrame())
        {
            animator.SetTrigger(AttackHash);
        }
    }

    private bool IsAttacking()
    {
        AnimatorStateInfo currentState = animator.GetCurrentAnimatorStateInfo(0);
        if (currentState.IsTag("Attack"))
            return true;

        if (animator.IsInTransition(0))
        {
            AnimatorStateInfo nextState = animator.GetNextAnimatorStateInfo(0);
            if (nextState.IsTag("Attack"))
                return true;
        }

        return false;
    }
}