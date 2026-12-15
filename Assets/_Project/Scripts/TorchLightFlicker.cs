using UnityEngine;

/// <summary>
/// Parpadeo organico con ruido Perlin para las luces de los braseros de la mazmorra.
/// </summary>
[RequireComponent(typeof(Light))]
public class TorchLightFlicker : MonoBehaviour
{
    [SerializeField] private float baseIntensity = 8.5f;
    [SerializeField] private float intensityVariation = 1.8f;
    [SerializeField] private float flickerSpeed = 6.5f;
    [SerializeField] private float positionJitter = 0.04f;

    private Light pointLight;
    private Vector3 baseLocalPos;
    private float noiseOffset;

    private void Awake()
    {
        pointLight = GetComponent<Light>();
        baseLocalPos = transform.localPosition;
        noiseOffset = Random.Range(0f, 100f);

        if (pointLight != null && baseIntensity <= 0f)
            baseIntensity = pointLight.intensity;
    }

    private void Update()
    {
        if (pointLight == null)
            return;

        float t = Time.time * flickerSpeed + noiseOffset;
        float n1 = Mathf.PerlinNoise(t, 0.37f) - 0.5f;
        float n2 = Mathf.PerlinNoise(t * 1.7f, 4.12f) - 0.5f;

        pointLight.intensity = Mathf.Max(0.5f, baseIntensity + n1 * 2f * intensityVariation);

        if (positionJitter > 0f)
        {
            transform.localPosition = baseLocalPos + new Vector3(
                n1 * positionJitter,
                n2 * positionJitter * 0.6f,
                (n1 - n2) * positionJitter * 0.5f
            );
        }
    }
}
