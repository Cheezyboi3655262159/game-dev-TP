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

    public void Bind(LevelMenuController controller, bool showNextLevel = false)
    {
        if (pauseButton != null) pauseButton.onClick.AddListener(controller.Pause);
        if (resumeButton != null) resumeButton.onClick.AddListener(controller.Resume);
        restartButton.onClick.AddListener(controller.Restart);
        mainMenuButton.onClick.AddListener(controller.LoadMainMenu);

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
        overlay.SetActive(visible);
        if (pauseButton != null) pauseButton.gameObject.SetActive(!visible);
    }
}
