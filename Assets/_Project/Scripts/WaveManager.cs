using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[Serializable]
public class WaveSpawnEntry
{
    public GameObject enemyPrefab;
    public EnemyStatsSO statsOverride;
    public string instanceName = "Enemy_Skeleton";
    public Vector3 spawnPosition;
    public float spawnYaw = 180f;
}

[Serializable]
public class WaveDefinition
{
    public string waveTitle = "OLEADA 1";
    public string waveSubtitle = "GUARDIA DE LA CRIPTA";
    public bool openGateOnStart = true;
    public bool refillOneFlaskOnStart = false;
    public List<WaveSpawnEntry> enemies = new List<WaveSpawnEntry>();
}

/// <summary>
/// Controlador de progresion por oleadas en Arena_Mazmorra:
/// Instancia oleadas escalonadas desde el Portal Norte (levantando la reja con cadenas y cuerno),
/// recarga 1 frasco entre oleadas y notifica a GameStateManager al completar la ultima oleada.
/// </summary>
public class WaveManager : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private DungeonGateController northGate;
    [SerializeField] private Transform spawnedEnemiesParent;

    [Header("Tiempos de Ritmo")]
    [SerializeField] private float initialStartDelay = 0.25f;
    [SerializeField] private float interWaveDelay = 1.85f;
    [SerializeField] private float gateHoldOpenSeconds = 3.2f;

    [Header("Oleadas Configuradas")]
    [SerializeField] private List<WaveDefinition> waves = new List<WaveDefinition>();

    public int CurrentWaveNumber => currentWaveIndex + 1;
    public int TotalWaves => waves != null ? waves.Count : 0;
    public int AliveInCurrentWave => aliveInWave;
    public int TotalInCurrentWave => totalInWave;
    public bool HasActiveWaves => waves != null && waves.Count > 0;

    public event Action<int, int, string, string> OnWaveStarted;
    public event Action<int, int, int, int> OnWaveProgressChanged;

    public static event Action<int, string> OnAnyWaveStarted;

    private readonly List<EnemyHealth> activeWaveEnemies = new List<EnemyHealth>();
    private GameStateManager gameStateManager;
    private PlayerHealing playerHealing;

    private int currentWaveIndex = -1;
    private int aliveInWave;
    private int totalInWave;
    private float nextWaveTimer;
    private bool waitingForNextWave;
    private bool allWavesCleared;

    private void Awake()
    {
        gameStateManager = FindAnyObjectByType<GameStateManager>();
        playerHealing = FindAnyObjectByType<PlayerHealing>();
        if (northGate == null)
            northGate = FindAnyObjectByType<DungeonGateController>();
    }

    private void OnEnable()
    {
        EnemyHealth.OnAnyEnemyDied += HandleAnyEnemyDied;
    }

    private void OnDisable()
    {
        EnemyHealth.OnAnyEnemyDied -= HandleAnyEnemyDied;
    }

    private void Start()
    {
        if (!HasActiveWaves)
            return;

        waitingForNextWave = true;
        nextWaveTimer = initialStartDelay;
    }

    private void Update()
    {
        if (!GameStateManager.IsGameplayActive || allWavesCleared || !waitingForNextWave)
            return;

        nextWaveTimer -= Time.deltaTime;
        if (nextWaveTimer <= 0f)
        {
            waitingForNextWave = false;
            StartNextWave();
        }
    }

    private void StartNextWave()
    {
        currentWaveIndex++;
        if (currentWaveIndex >= waves.Count)
        {
            CompleteAllWaves();
            return;
        }

        WaveDefinition wave = waves[currentWaveIndex];
        activeWaveEnemies.Clear();

        if (wave.openGateOnStart && northGate != null)
            northGate.OpenForWaveRelease(gateHoldOpenSeconds);

        if (wave.refillOneFlaskOnStart && playerHealing != null)
            playerHealing.AddFlask(1);

        Transform parent = spawnedEnemiesParent != null ? spawnedEnemiesParent : transform;
        for (int i = 0; i < wave.enemies.Count; i++)
        {
            WaveSpawnEntry entry = wave.enemies[i];
            if (entry == null || entry.enemyPrefab == null)
                continue;

            Vector3 spawnPos = entry.spawnPosition;
            if (NavMesh.SamplePosition(spawnPos, out NavMeshHit navHit, 3.0f, NavMesh.AllAreas))
                spawnPos = navHit.position;

            GameObject go = Instantiate(entry.enemyPrefab, spawnPos, Quaternion.Euler(0f, entry.spawnYaw, 0f), parent);
            if (!string.IsNullOrEmpty(entry.instanceName))
                go.name = entry.instanceName;

            NavMeshAgent agent = go.GetComponent<NavMeshAgent>();
            if (agent != null && agent.enabled && agent.isOnNavMesh)
                agent.Warp(spawnPos);

            EnemyHealth eh = go.GetComponent<EnemyHealth>();
            if (eh != null)
            {
                if (entry.statsOverride != null)
                    eh.ApplyStatsProfileOverride(entry.statsOverride);
                activeWaveEnemies.Add(eh);
            }

            EnemyAI meleeAI = go.GetComponent<EnemyAI>();
            if (meleeAI != null)
            {
                if (entry.statsOverride != null)
                    meleeAI.ApplyStatsProfileOverride(entry.statsOverride);
                meleeAI.AlertToPlayer();
            }

            SkeletonArcherAI archerAI = go.GetComponent<SkeletonArcherAI>();
            if (archerAI != null)
            {
                if (entry.statsOverride != null)
                    archerAI.ApplyStatsProfileOverride(entry.statsOverride);
                archerAI.AlertToPlayer();
            }
        }

        totalInWave = activeWaveEnemies.Count;
        aliveInWave = totalInWave;

        OnWaveStarted?.Invoke(CurrentWaveNumber, TotalWaves, wave.waveTitle, wave.waveSubtitle);
        OnWaveProgressChanged?.Invoke(CurrentWaveNumber, TotalWaves, aliveInWave, totalInWave);
        OnAnyWaveStarted?.Invoke(CurrentWaveNumber, wave.waveTitle);

        if (gameStateManager != null)
            gameStateManager.NotifyWaveEnemyCounts(aliveInWave, totalInWave);

        Debug.Log($"[WaveManager] {wave.waveTitle} ({CurrentWaveNumber}/{TotalWaves}) iniciada — {totalInWave} enemigos!", this);
    }

    private void HandleAnyEnemyDied(EnemyHealth deadEnemy)
    {
        if (allWavesCleared || deadEnemy == null)
            return;

        if (!activeWaveEnemies.Contains(deadEnemy))
            return;

        aliveInWave = 0;
        for (int i = 0; i < activeWaveEnemies.Count; i++)
        {
            if (activeWaveEnemies[i] != null && !activeWaveEnemies[i].IsDead)
                aliveInWave++;
        }

        OnWaveProgressChanged?.Invoke(CurrentWaveNumber, TotalWaves, aliveInWave, totalInWave);
        if (gameStateManager != null)
            gameStateManager.NotifyWaveEnemyCounts(aliveInWave, totalInWave);

        if (aliveInWave <= 0)
        {
            if (currentWaveIndex + 1 >= waves.Count)
            {
                CompleteAllWaves();
            }
            else
            {
                waitingForNextWave = true;
                nextWaveTimer = interWaveDelay;
                Debug.Log($"[WaveManager] Oleada {CurrentWaveNumber} superada! Siguiente oleada en {interWaveDelay:0.0}s...", this);
            }
        }
    }

    private void CompleteAllWaves()
    {
        if (allWavesCleared)
            return;

        allWavesCleared = true;

        // Reja Norte se abre triunfalmente al conquistar toda la mazmorra!
        if (northGate != null)
            northGate.OpenGate();

        if (gameStateManager != null)
            gameStateManager.TriggerVictoryFromWaves();

        Debug.Log("[WaveManager] ¡TODAS LAS OLEADAS SUPERADAS! Portal Norte abierto!", this);
    }
}
