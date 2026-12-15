using UnityEngine;

/// <summary>
/// Reproduce la musica oscura de mazmorra y el ambiente de braseros en bucle continuo,
/// respetando GameSettingsManager y atenuando suavemente la musica en pausa/fin de partida.
/// </summary>
public class DungeonAmbientAudio : MonoBehaviour
{
    [Header("Clips en Bucle")]
    [SerializeField] private AudioClip bgmClip;
    [SerializeField] private AudioClip brazierAmbienceClip;

    [Header("Mezcla Base")]
    [Range(0f, 1f)] [SerializeField] private float bgmBaseMix = 0.52f;
    [Range(0f, 1f)] [SerializeField] private float ambienceBaseMix = 0.34f;
    [Range(0f, 1f)] [SerializeField] private float pausedMusicDuck = 0.45f;
    [SerializeField] private float fadeSpeed = 3.5f;

    private AudioSource bgmSource;
    private AudioSource ambienceSource;
    private GameStateManager gameStateManager;
    private float currentDuck = 1f;
    private float targetDuck = 1f;

    private void Awake()
    {
        bgmSource = CreateLoopSource(bgmClip);
        ambienceSource = CreateLoopSource(brazierAmbienceClip);
        gameStateManager = FindAnyObjectByType<GameStateManager>();
    }

    private void OnEnable()
    {
        GameSettingsManager.OnSettingsChanged += ApplyVolumesImmediate;

        if (gameStateManager != null)
            gameStateManager.OnGameStateChanged += HandleGameStateChanged;
    }

    private void OnDisable()
    {
        GameSettingsManager.OnSettingsChanged -= ApplyVolumesImmediate;

        if (gameStateManager != null)
            gameStateManager.OnGameStateChanged -= HandleGameStateChanged;
    }

    private void Start()
    {
        ApplyVolumesImmediate();

        if (bgmSource != null && bgmClip != null)
            bgmSource.Play();

        if (ambienceSource != null && brazierAmbienceClip != null)
            ambienceSource.Play();
    }

    private void Update()
    {
        if (!Mathf.Approximately(currentDuck, targetDuck))
        {
            currentDuck = Mathf.MoveTowards(currentDuck, targetDuck, fadeSpeed * Time.unscaledDeltaTime);
            ApplyVolumesImmediate();
        }
    }

    private void HandleGameStateChanged(GameState state)
    {
        targetDuck = state == GameState.Playing ? 1f : pausedMusicDuck;
    }

    private void ApplyVolumesImmediate()
    {
        float musicSetting = GameSettingsManager.MusicVolume;

        if (bgmSource != null)
            bgmSource.volume = bgmBaseMix * musicSetting * currentDuck;

        if (ambienceSource != null)
            ambienceSource.volume = ambienceBaseMix * Mathf.Lerp(0.35f, 1f, musicSetting);
    }

    private AudioSource CreateLoopSource(AudioClip clip)
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.clip = clip;
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.ignoreListenerPause = true;
        return src;
    }
}
