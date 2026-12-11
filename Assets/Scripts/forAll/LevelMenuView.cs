using UnityEngine;
using UnityEngine.UI;

public sealed class LevelMenuView : MonoBehaviour
{
    [SerializeField] private GameObject overlay;
    [SerializeField] private Button pauseButton;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button mainMenuButton;

    public void Bind(LevelMenuController controller)
    {
        if (pauseButton != null) pauseButton.onClick.AddListener(controller.Pause);
        if (resumeButton != null) resumeButton.onClick.AddListener(controller.Resume);
        restartButton.onClick.AddListener(controller.Restart);
        mainMenuButton.onClick.AddListener(controller.LoadMainMenu);
    }

    public void ShowOverlay(bool visible)
    {
        overlay.SetActive(visible);
        if (pauseButton != null) pauseButton.gameObject.SetActive(!visible);
    }
}
