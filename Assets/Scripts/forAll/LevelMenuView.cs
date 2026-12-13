using UnityEngine;
using UnityEngine.UI;

public sealed class LevelMenuView : MonoBehaviour
{
    [SerializeField] private GameObject overlay;
    [SerializeField] private Button pauseButton;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button nextLevelButton;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button settingsBackButton;

    public void Bind(LevelMenuController controller, bool showNextLevel = false)
    {
        if (pauseButton != null) pauseButton.onClick.AddListener(controller.Pause);
        if (resumeButton != null) resumeButton.onClick.AddListener(controller.Resume);
        restartButton.onClick.AddListener(controller.Restart);
        mainMenuButton.onClick.AddListener(controller.LoadMainMenu);

        if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
        if (settingsBackButton != null) settingsBackButton.onClick.AddListener(CloseSettings);

        if (nextLevelButton == null)
            return;

        nextLevelButton.gameObject.SetActive(showNextLevel);
        if (!showNextLevel)
            return;

        nextLevelButton.onClick.AddListener(controller.LoadNextLevel);
        RectTransform next = (RectTransform)nextLevelButton.transform;
        RectTransform retry = (RectTransform)restartButton.transform;
        RectTransform menu = (RectTransform)mainMenuButton.transform;
        Vector2 spacing = menu.anchoredPosition - retry.anchoredPosition;
        next.anchoredPosition = retry.anchoredPosition;
        retry.anchoredPosition += spacing;
        menu.anchoredPosition += spacing;
    }

    public void ShowOverlay(bool visible)
    {
        SetSettingsVisible(false);
        overlay.SetActive(visible);
        if (pauseButton != null) pauseButton.gameObject.SetActive(!visible);
    }

    private void OpenSettings()
    {
        SetSettingsVisible(true);
        SelectControl(settingsPanel.GetComponentInChildren<Slider>());
    }

    private void CloseSettings()
    {
        SetSettingsVisible(false);
        SelectControl(settingsButton);
    }

    private void SetSettingsVisible(bool visible)
    {
        if (settingsPanel == null || pausePanel == null) return;

        pausePanel.SetActive(!visible);
        settingsPanel.SetActive(visible);
    }

    private static void SelectControl(Selectable control)
    {
        var eventSystem = UnityEngine.EventSystems.EventSystem.current;
        if (eventSystem != null && control != null)
            eventSystem.SetSelectedGameObject(control.gameObject);
    }

    public void ShowCutsceneThroughOverlay()
    {
        if (!overlay.TryGetComponent<Image>(out var backdrop)) return;

        // The cutscene supplies the dark background. The transparent graphic still blocks gameplay clicks.
        Color color = backdrop.color;
        color.a = 0f;
        backdrop.color = color;
    }
}
