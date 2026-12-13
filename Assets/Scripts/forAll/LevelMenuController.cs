using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public sealed class LevelMenuController : MonoBehaviour
{
    [SerializeField] private PlayerHealth baseHealth;
    [SerializeField] private EnemyWaveSpawner waveSpawner;
    [SerializeField] private LevelMenuView pausePrefab;
    [SerializeField] private LevelMenuView winPrefab;
    [SerializeField] private LevelMenuView failurePrefab;
    [SerializeField] private string mainMenuScene = "MainMenu";
    [Tooltip("Leave empty for the final level.")]
    [SerializeField] private string nextLevelScene;
    [SerializeField] private LevelVictoryOutro victoryOutro;

    private LevelMenuView pauseView;
    private float previousSpeed;
    private bool paused;
    private bool finished;
    private bool won;
    private bool loading;

    private void Awake()
    {
        pauseView = Instantiate(pausePrefab, transform);
        pauseView.Bind(this);
        pauseView.ShowOverlay(false);
    }

    private void OnEnable() => baseHealth.OnHealthChanged += OnHealthChanged;
    private void OnDisable() => baseHealth.OnHealthChanged -= OnHealthChanged;

    private void LateUpdate()
    {
        if (finished) return;

        if (baseHealth.IsDefeated)
            ShowResult(victory: false);
        else if (!paused && waveSpawner.HasFinishedWaves && EnemyStats.Active.Count == 0 &&
            !CurrencyPickup.HasPendingEnemyCoins(gameObject.scene))
            ShowResult(victory: true);
    }

    private void OnHealthChanged(int current, int maximum)
    {
        if (current <= 0 && !finished)
            ShowResult(victory: false);
    }

    public void Pause()
    {
        if (paused || finished || loading) return;
        previousSpeed = Time.timeScale;
        paused = true;
        Time.timeScale = 0f;
        ClearUiSelection();
        pauseView.ShowOverlay(true);
    }

    public void Resume()
    {
        if (!paused || finished || loading) return;
        paused = false;
        Time.timeScale = previousSpeed;
        ClearUiSelection();
        pauseView.ShowOverlay(false);
    }

    private void ShowResult(bool victory)
    {
        finished = true;
        Time.timeScale = 0f;
        ClearUiSelection();
        pauseView.gameObject.SetActive(false);

        if (victory && victoryOutro != null && victoryOutro.IsConfigured)
            StartCoroutine(ShowVictoryAfterOutro());
        else
            ShowResultOverlay(victory);
    }

    private IEnumerator ShowVictoryAfterOutro()
    {
        yield return victoryOutro.Play();
        ShowResultOverlay(victory: true, keepOutroVisible: true);
    }

    private void ShowResultOverlay(bool victory, bool keepOutroVisible = false)
    {
        won = victory;
        LevelMenuView result = Instantiate(victory ? winPrefab : failurePrefab, transform);
        result.Bind(this, victory && CanLoadNextLevel);
        if (keepOutroVisible)
            result.ShowCutsceneThroughOverlay();
        result.ShowOverlay(true);
    }

    private bool CanLoadNextLevel => !string.IsNullOrEmpty(nextLevelScene) &&
        Application.CanStreamedLevelBeLoaded(nextLevelScene);

    public void LoadNextLevel()
    {
        if (finished && won && CanLoadNextLevel)
            LoadScene(nextLevelScene);
    }

    public void Restart() => LoadScene(gameObject.scene.name);
    public void LoadMainMenu() => LoadScene(mainMenuScene);

    private void LoadScene(string scene)
    {
        if (loading) return;
        loading = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(scene);
    }

    private void OnDestroy()
    {
        if ((paused || finished) && !loading)
            Time.timeScale = 1f;
    }

    private static void ClearUiSelection()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }
}
