using UnityEngine;

/// <summary>
/// Movimiento lento y cinematografico de camara para el diorama 3D del Menu Principal.
/// </summary>
public class MainMenuCameraOrbit : MonoBehaviour
{
    [SerializeField] private Vector3 focusPoint = new Vector3(0.45f, 1.38f, -0.6f);
    [SerializeField] private float distance = 4.8f;
    [SerializeField] private float baseHeight = 1.95f;
    [SerializeField] private float baseAngleDeg = 12f;
    [SerializeField] private float swayAngleDeg = 14f;
    [SerializeField] private float swaySpeed = 0.22f;
    [SerializeField] private float heightBob = 0.12f;

    private void LateUpdate()
    {
        float t = Time.unscaledTime * swaySpeed;
        float angleRad = (baseAngleDeg + Mathf.Sin(t) * swayAngleDeg) * Mathf.Deg2Rad;
        float y = baseHeight + Mathf.Cos(t * 0.7f) * heightBob;

        Vector3 offset = new Vector3(
            Mathf.Sin(angleRad) * distance,
            y - focusPoint.y,
            Mathf.Cos(angleRad) * distance
        );

        transform.position = focusPoint + offset;
        transform.LookAt(focusPoint);
    }
}
