using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Transicion suave de pantalla (Fade In desde negro al entrar y Fade Out al cambiar de escena).
/// Funciona con Time.unscaledDeltaTime para operar correctamente incluso desde Pausa o Fin de Partida.
/// </summary>
public class ScreenFader : MonoBehaviour
{
    [SerializeField] private Image fadeImage;
    [SerializeField] private float defaultFadeInDuration = 0.45f;
    [SerializeField] private float defaultFadeOutDuration = 0.35f;

    private bool isTransitioning;

    private void Awake()
    {
        if (fadeImage == null)
            fadeImage = GetComponent<Image>();

        if (fadeImage != null)
        {
            fadeImage.raycastTarget = false;
            SetAlpha(1f);
        }
    }

    private void Start()
    {
        StartCoroutine(FadeRoutine(1f, 0f, defaultFadeInDuration));
    }

    public void FadeToScene(string sceneName, float duration = -1f)
    {
        if (isTransitioning || string.IsNullOrEmpty(sceneName))
            return;

        float d = duration > 0f ? duration : defaultFadeOutDuration;
        StartCoroutine(FadeAndLoadByNameRoutine(sceneName, d));
    }

    public void FadeToScene(int buildIndex, float duration = -1f)
    {
        if (isTransitioning)
            return;

        float d = duration > 0f ? duration : defaultFadeOutDuration;
        StartCoroutine(FadeAndLoadByIndexRoutine(buildIndex, d));
    }

    private IEnumerator FadeAndLoadByNameRoutine(string sceneName, float duration)
    {
        isTransitioning = true;
        yield return FadeRoutine(0f, 1f, duration);
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    private IEnumerator FadeAndLoadByIndexRoutine(int buildIndex, float duration)
    {
        isTransitioning = true;
        yield return FadeRoutine(0f, 1f, duration);
        Time.timeScale = 1f;
        SceneManager.LoadScene(buildIndex);
    }

    private IEnumerator FadeRoutine(float from, float to, float duration)
    {
        if (fadeImage == null)
            yield break;

        fadeImage.enabled = true;
        fadeImage.raycastTarget = to > 0.5f;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = duration > 0.001f ? Mathf.Clamp01(elapsed / duration) : 1f;
            SetAlpha(Mathf.Lerp(from, to, t));
            yield return null;
        }

        SetAlpha(to);
        if (to <= 0.001f)
        {
            fadeImage.raycastTarget = false;
            fadeImage.enabled = false;
        }
    }

    private void SetAlpha(float a)
    {
        if (fadeImage == null)
            return;

        Color c = fadeImage.color;
        c.a = a;
        fadeImage.color = c;
    }
}
