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

    private LevelMenuView pauseView;
    private float previousSpeed;
    private bool paused;
    private bool finished;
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
            ShowResult(failurePrefab);
        else if (!paused && waveSpawner.HasFinishedWaves && EnemyStats.Active.Count == 0)
            ShowResult(winPrefab);
    }

    private void OnHealthChanged(int current, int maximum)
    {
        if (current <= 0 && !finished)
            ShowResult(failurePrefab);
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

    private void ShowResult(LevelMenuView prefab)
    {
        finished = true;
        Time.timeScale = 0f;
        ClearUiSelection();
        pauseView.gameObject.SetActive(false);
        LevelMenuView result = Instantiate(prefab, transform);
        result.Bind(this);
        result.ShowOverlay(true);
    }

    public void Restart() => LoadScene(gameObject.scene.path);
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
