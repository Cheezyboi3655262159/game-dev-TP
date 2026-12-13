using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.UI;

/// <summary>Spawns configurable enemy waves on a spline, with timed transitions and a setup phase.</summary>
public class EnemyWaveSpawner : MonoBehaviour
{
    [System.Serializable]
    public class EnemyGroup
    {
        [Tooltip("Enemy prefab to spawn. It should have EnemyStats and EnemyPathFollower components.")]
        public GameObject enemyPrefab;
        [Min(0)] public int count = 5;
        [Min(0f)] public float spawnInterval = 1f;
        [Tooltip("Additional delay after the previous group before this group begins.")]
        [Min(0f)] public float delayBeforeGroup;
    }

    [System.Serializable]
    public class Wave
    {
        [Tooltip("Fixed time before the next wave starts. The next wave begins when this reaches zero or Skip is pressed.")]
        [Min(1f)] public float duration = 60f;
        public List<EnemyGroup> enemies = new List<EnemyGroup>();
        [Tooltip("Optional boss that spawns as the wave begins.")]
        public GameObject bossAtStart;
        [Tooltip("Optional boss that spawns as the wave ends, including when the wave is skipped.")]
        public GameObject bossAtEnd;
    }

    [Header("Spawner")]
    [SerializeField] private SplineContainer path;
    [SerializeField] private bool startAutomatically = true;
    [SerializeField, Min(0f)] private float preparationTime = 30f;
    [SerializeField] private Transform spawnPoint;

    [Header("Waves")]
    [SerializeField] private List<Wave> waves = new List<Wave>();
    [SerializeField, Min(0f)] private float delayBetweenGroups = 0f;
    [SerializeField, Min(0f)] private float skipLockoutSeconds = 30f;
    [Tooltip("In Unity Play Mode, let Skip end preparation or advance to the next wave immediately.")]
    [SerializeField] private bool immediateSkipInEditor = true;

    [Header("Main UI Canvas")]
    [SerializeField] private Text waveCounterLabel;
    [SerializeField] private Button skipWaveButton;

    private Coroutine waveRoutine;
    private Coroutine spawnRoutine;
    private bool waveSpawningFinished;
    private int currentWaveIndex = -1;
    private float timerRemaining;
    private float currentCountdownDuration;
    private bool skipRequested;
    private bool isPreparing;
    private int lastDisplayedSecond = -1;
    private readonly Dictionary<GameObject, int> bossEncounters = new();

    public int CurrentWave => isPreparing ? 0 : currentWaveIndex < 0 ? 0 : Mathf.Min(currentWaveIndex + 1, TotalWaves);
    public int TotalWaves => waves != null ? waves.Count : 0;
    public float TimerRemaining => timerRemaining;
    public SplineContainer EnemyPath => path;
    public bool IsPreparing => isPreparing;
    public bool HasFinishedWaves { get; private set; }

    private void OnEnable()
    {
        if (skipWaveButton != null)
            skipWaveButton.onClick.AddListener(SkipToNextWave);
    }

    private void OnDisable()
    {
        if (skipWaveButton != null)
            skipWaveButton.onClick.RemoveListener(SkipToNextWave);

        if (waveRoutine != null) StopCoroutine(waveRoutine);
        if (spawnRoutine != null) StopCoroutine(spawnRoutine);
        waveRoutine = null;
        spawnRoutine = null;
    }

    private void Start()
    {
        if (path == null)
            path = GetComponent<SplineContainer>();

        RefreshWaveUI(true);
        if (startAutomatically)
            StartWaves();
    }

    private void Update()
    {
        if (waveRoutine != null)
            RefreshWaveUI(false);
    }

    /// <summary>Starts the setup countdown and configured waves. Can also be wired to a UI button.</summary>
    public void StartWaves()
    {
        if (waveRoutine == null && isActiveAndEnabled && !HasFinishedWaves)
        {
            bossEncounters.Clear();
            waveRoutine = StartCoroutine(RunWaves());
        }
    }

    /// <summary>Advances the countdown when the Skip button is available.</summary>
    public void SkipToNextWave()
    {
        if (CanSkipCurrentWave())
            skipRequested = true;
    }

    private bool CanSkipCurrentWave()
    {
        if (Time.timeScale == 0f || waveRoutine == null || skipRequested || timerRemaining <= 0f)
            return false;

        bool currentWaveHasBoss = currentWaveIndex >= 0 && currentWaveIndex < TotalWaves &&
            waves[currentWaveIndex]?.bossAtEnd != null;
        if (Application.isEditor && immediateSkipInEditor && (currentWaveIndex < TotalWaves - 1 || currentWaveHasBoss))
            return true;

        if (isPreparing || !waveSpawningFinished || currentWaveIndex < 0 || currentWaveIndex >= TotalWaves)
            return false;

        float elapsed = currentCountdownDuration - timerRemaining;
        return elapsed >= skipLockoutSeconds;
    }

    private IEnumerator RunWaves()
    {
        isPreparing = true;
        yield return RunCountdown(preparationTime);
        isPreparing = false;

        for (currentWaveIndex = 0; currentWaveIndex < waves.Count; currentWaveIndex++)
        {
            Wave wave = waves[currentWaveIndex];
            if (wave != null)
            {
                if (wave.bossAtStart != null)
                    SpawnEnemy(wave.bossAtStart);

                waveSpawningFinished = false;
                spawnRoutine = StartCoroutine(SpawnWave(wave));
            }

            float duration = wave != null ? wave.duration : 1f;
            yield return RunCountdown(duration);
            bool skipped = skipRequested;
            skipRequested = false;

            if (spawnRoutine != null)
            {
                if (currentWaveIndex == waves.Count - 1 && !skipped)
                {
                    while (!waveSpawningFinished)
                        yield return null;
                }
                else
                {
                    StopCoroutine(spawnRoutine);
                }
                spawnRoutine = null;
            }

            if (wave?.bossAtEnd != null)
                SpawnEnemy(wave.bossAtEnd);
        }

        currentWaveIndex = waves.Count;
        HasFinishedWaves = true;
        timerRemaining = 0f;
        RefreshWaveUI(true);
        waveRoutine = null;
    }

    private IEnumerator RunCountdown(float seconds)
    {
        timerRemaining = Mathf.Max(0f, seconds);
        currentCountdownDuration = timerRemaining;
        skipRequested = false;
        lastDisplayedSecond = -1;
        RefreshWaveUI(true);

        while (timerRemaining > 0f && !skipRequested)
        {
            yield return null;
            timerRemaining = Mathf.Max(0f, timerRemaining - Time.deltaTime);
            RefreshWaveUI(false);
        }

        timerRemaining = 0f;
        RefreshWaveUI(true);
    }

    private IEnumerator SpawnWave(Wave wave)
    {
        for (int groupIndex = 0; groupIndex < wave.enemies.Count; groupIndex++)
        {
            EnemyGroup group = wave.enemies[groupIndex];
            if (group == null || group.enemyPrefab == null || group.count <= 0) continue;

            if (group.delayBeforeGroup > 0f)
                yield return new WaitForSeconds(group.delayBeforeGroup);

            for (int i = 0; i < group.count; i++)
            {
                SpawnEnemy(group.enemyPrefab);
                if (i < group.count - 1 && group.spawnInterval > 0f)
                    yield return new WaitForSeconds(group.spawnInterval);
            }

            if (groupIndex < wave.enemies.Count - 1 && delayBetweenGroups > 0f)
                yield return new WaitForSeconds(delayBetweenGroups);
        }

        waveSpawningFinished = true;
    }

    private void RefreshWaveUI(bool force)
    {
        int displayedSecond = Mathf.CeilToInt(timerRemaining);
        if (force || displayedSecond != lastDisplayedSecond)
        {
            lastDisplayedSecond = displayedSecond;
            if (waveCounterLabel != null)
            {
                if (isPreparing)
                    waveCounterLabel.text = $"WAVE 0  |  PREPARE  {displayedSecond}s";
                else if (currentWaveIndex >= waves.Count)
                    waveCounterLabel.text = $"ALL WAVES COMPLETE  |  {TotalWaves} WAVES";
                else if (currentWaveIndex >= 0)
                    waveCounterLabel.text = $"WAVE {currentWaveIndex + 1} / {TotalWaves}  |  NEXT IN  {displayedSecond}s";
                else
                    waveCounterLabel.text = $"WAVE 0  |  PREPARE  {Mathf.CeilToInt(preparationTime)}s";
            }
        }

        if (skipWaveButton != null)
            skipWaveButton.interactable = CanSkipCurrentWave();
    }

    internal bool SpawnEnemy(GameObject prefab)
    {
        if (path == null || path.Spline == null || path.Spline.Count < 2)
        {
            Debug.LogError("EnemyWaveSpawner needs a Spline Container with a path containing at least two knots.", this);
            return false;
        }

        Vector3 position = spawnPoint != null
            ? spawnPoint.position
            : path.transform.TransformPoint(SplineUtility.EvaluatePosition(path.Spline, 0f));
        GameObject enemy = Instantiate(prefab, position, prefab.transform.rotation);
        EnemyPathFollower follower = enemy.GetComponent<EnemyPathFollower>();
        if (follower == null)
        {
            Debug.LogError($"Enemy prefab '{prefab.name}' has no EnemyPathFollower component.", enemy);
            Destroy(enemy);
            return false;
        }

        if (enemy.TryGetComponent(out MafiaBoss mafia))
        {
            mafia.SetSpawner(this);
            follower.SetPath(path, mafia.DistanceFromEntrance);
        }
        else
        {
            follower.SetPath(path);
        }
        if (enemy.TryGetComponent(out EnemyMiniBoss boss))
        {
            bossEncounters.TryGetValue(prefab, out int previousEncounters);
            boss.SetEncounter(previousEncounters + 1);
            bossEncounters[prefab] = previousEncounters + 1;
        }
        return true;
    }
}
