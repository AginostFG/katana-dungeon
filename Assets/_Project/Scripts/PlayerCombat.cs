using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCombat : MonoBehaviour
{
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
        if (attackAction.WasPressedThisFrame() && animator != null)
        {
            animator.SetTrigger("Attack");
        }
    }
}